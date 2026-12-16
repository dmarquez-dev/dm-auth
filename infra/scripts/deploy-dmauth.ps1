<#
.SYNOPSIS
	Deploys a DM Auth package, the API or the SPA, from blob storage to its IIS site on the shared VM
	(contract C1.9).

.DESCRIPTION
	Delivered inline by the deploy-dmauth-api or deploy-dmauth-spa managed Run Command, which the
	deploy jobs of the CI/CD workflow create, and run under Windows PowerShell 5.1 as LocalSystem.

	Steps, in order: parameters, startup, download, verify, extract, package, then migrations and
	api site for the API or spa site for the SPA, then deploy-dmauth.
	  - parameters checks the five parameters and touches nothing on the machine. MigrationsUrl and
	    MigrationsSha256 are required for the API and must be empty for the SPA.
	  - startup requires C:\ProgramData\DMBootstrap, which bootstrap-host.ps1 creates restricted to
	    SYSTEM and Administrators, and never creates it: a folder created anywhere else would inherit
	    the permissions of C:\ProgramData. It recreates the staging folder deploy\api or deploy\spa
	    inside it, which inherits the restricted permissions.
	  - download takes a token for https://storage.azure.com/ from the instance metadata service, as
	    the VM's system-assigned identity, and fetches PackageUrl with it, and for the API also
	    MigrationsUrl into migrations.sql. No stored credential and no shared access signature is
	    used or accepted, and the token is never written anywhere.
	  - verify compares the package's SHA-256 with PackageSha256, and for the API the migrations
	    script's SHA-256 with MigrationsSha256, before anything is extracted.
	  - package checks the extracted files before the pool or any site folder is touched: the API
	    needs DMAuth.Web.dll and web.config at the package root, the SPA needs index.html.
	  - migrations (API only) runs after app pool DMAuthApi has stopped and before the site is
	    mirrored: it applies the idempotent migrations script to database DMAuth on .\SQLEXPRESS
	    with Windows authentication, one batch per GO line, on one connection with SET XACT_ABORT
	    ON, within 300 seconds. A failing migration rolls back whole; the pool is then started
	    again on the old code, because the site folder has not been touched.
	  - api site stops app pool DMAuthApi before migrations, then mirrors the package into
	    C:\inetpub\dmauth\api and starts the pool again. Once the pool has been stopped, any later
	    failure first tries to start it.
	  - spa site copies the package into C:\inetpub\dmauth\spa without deleting anything there,
	    never copies a file named web.config, copies index.html last, and checks that the site's
	    web.config, which bootstrap-dmauth.ps1 writes, is unchanged.
	The script writes no IIS configuration: stopping and starting the pool are runtime operations.

	Protocol: each completed step writes "[OK] <step>"; a failure writes "[FAIL] <step>: <reason>"
	and exits 1; a successful run ends with "[OK] deploy-dmauth" and exits 0. Nothing else reaches
	the output: warnings are silenced, and robocopy writes to robocopy.log in the staging folder.
	This file is ASCII only: Windows PowerShell 5.1 misreads non-ASCII text in a BOM-less script.

.PARAMETER Target
	Api or Spa, compared ordinally and case-sensitively.

.PARAMETER PackageUrl
	Absolute https URL of the package blob, on a host ending in .blob.core.windows.net, with no
	query string.

.PARAMETER PackageSha256
	SHA-256 of the package as 64 hexadecimal characters.

.PARAMETER MigrationsUrl
	Target Api: required, the absolute https URL of the migrations script blob, under the same
	rules as PackageUrl. Target Spa: must be empty or absent.

.PARAMETER MigrationsSha256
	Target Api: required, SHA-256 of the migrations script as 64 hexadecimal characters. Target
	Spa: must be empty or absent.
#>
[CmdletBinding()]
param(
	[Parameter(Mandatory = $true)]
	[string]$Target,

	[Parameter(Mandatory = $true)]
	[string]$PackageUrl,

	[Parameter(Mandatory = $true)]
	[string]$PackageSha256,

	[Parameter(Mandatory = $false)]
	[string]$MigrationsUrl,

	[Parameter(Mandatory = $false)]
	[string]$MigrationsSha256
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$WarningPreference = 'SilentlyContinue'

$BootstrapRoot = 'C:\ProgramData\DMBootstrap'
$ImdsTokenUrl = 'http://169.254.169.254/metadata/identity/oauth2/token?api-version=2018-02-01&resource=https://storage.azure.com/'
$BlobApiVersion = '2020-04-08'
$BlobHostSuffix = '.blob.core.windows.net'
$ApiPoolName = 'DMAuthApi'
$ApiSitePath = 'C:\inetpub\dmauth\api'
$SpaSitePath = 'C:\inetpub\dmauth\spa'
$SpaWebConfigPath = Join-Path $SpaSitePath 'web.config'
$WebAdministrationPath = Join-Path $env:SystemRoot 'System32\inetsrv\Microsoft.Web.Administration.dll'
$RobocopyPath = Join-Path $env:SystemRoot 'System32\robocopy.exe'
$PoolWaitSeconds = 150

$script:CurrentStep = 'parameters'
$script:ApiPoolStopped = $false
$script:ApiPoolStarted = $false
$script:StagingPath = $null

function Write-StepOk {
	param([string]$Detail)

	if ($Detail) {
		Write-Host "[OK] $($script:CurrentStep) ($Detail)"
	}
	else {
		Write-Host "[OK] $($script:CurrentStep)"
	}
}

# True when Url is an absolute https URI on a host ending in .blob.core.windows.net, with no query
# string and no user information.
function Test-BlobUrl {
	param([string]$Url)

	$uri = $null
	return [System.Uri]::TryCreate($Url, [System.UriKind]::Absolute, [ref]$uri) -and
		[string]::Equals($uri.Scheme, 'https', [System.StringComparison]::Ordinal) -and
		$uri.Host.Length -gt $BlobHostSuffix.Length -and
		$uri.Host.EndsWith($BlobHostSuffix, [System.StringComparison]::OrdinalIgnoreCase) -and
		[string]::IsNullOrEmpty($uri.Query) -and
		[string]::IsNullOrEmpty($uri.UserInfo)
}

# Runs one step: names it for any failure raised inside it, discards whatever it would write to the
# output stream, and writes its [OK] line when it returns. A failure propagates to the caller.
function Invoke-Step {
	param(
		[string]$Step,
		[scriptblock]$Action
	)

	$script:CurrentStep = $Step
	$detail = [string](& $Action | Select-Object -Last 1)
	Write-StepOk -Detail $detail
}

function New-ServerManager {
	return New-Object Microsoft.Web.Administration.ServerManager
}

# Reads the runtime state of the API pool and the number of its worker processes. A new
# ServerManager per read, so no state is served from an earlier read.
function Get-ApiPoolStatus {
	$manager = New-ServerManager
	try {
		$pool = $manager.ApplicationPools[$ApiPoolName]
		if ($null -eq $pool) {
			throw "app pool $ApiPoolName does not exist"
		}
		return [pscustomobject]@{
			State           = [string]$pool.State
			WorkerProcesses = @($pool.WorkerProcesses).Count
		}
	}
	finally {
		$manager.Dispose()
	}
}

function Invoke-ApiPoolOperation {
	param([string]$Operation)

	$manager = New-ServerManager
	try {
		$pool = $manager.ApplicationPools[$ApiPoolName]
		if ($null -eq $pool) {
			throw "app pool $ApiPoolName does not exist"
		}
		if ([string]::Equals($Operation, 'Stop', [System.StringComparison]::Ordinal)) {
			[void]$pool.Stop()
		}
		else {
			[void]$pool.Start()
		}
	}
	finally {
		$manager.Dispose()
	}
}

# Stops the API pool and waits until it reports Stopped with no worker process left, so no file
# under the site is held open when it is mirrored.
function Stop-ApiPool {
	$status = Get-ApiPoolStatus
	if (-not [string]::Equals($status.State, 'Stopped', [System.StringComparison]::Ordinal) -and -not [string]::Equals($status.State, 'Stopping', [System.StringComparison]::Ordinal)) {
		Invoke-ApiPoolOperation -Operation 'Stop'
	}
	$deadline = [System.DateTime]::UtcNow.AddSeconds($PoolWaitSeconds)
	while ($true) {
		$status = Get-ApiPoolStatus
		if ([string]::Equals($status.State, 'Stopped', [System.StringComparison]::Ordinal) -and $status.WorkerProcesses -eq 0) {
			return
		}
		if ([System.DateTime]::UtcNow -ge $deadline) {
			throw "app pool $ApiPoolName did not stop within $PoolWaitSeconds seconds (state $($status.State), $($status.WorkerProcesses) worker processes)"
		}
		Start-Sleep -Seconds 1
	}
}

function Start-ApiPool {
	$status = Get-ApiPoolStatus
	if (-not [string]::Equals($status.State, 'Started', [System.StringComparison]::Ordinal) -and -not [string]::Equals($status.State, 'Starting', [System.StringComparison]::Ordinal)) {
		Invoke-ApiPoolOperation -Operation 'Start'
	}
	$deadline = [System.DateTime]::UtcNow.AddSeconds($PoolWaitSeconds)
	while ($true) {
		$status = Get-ApiPoolStatus
		if ([string]::Equals($status.State, 'Started', [System.StringComparison]::Ordinal)) {
			$script:ApiPoolStarted = $true
			return
		}
		if ([System.DateTime]::UtcNow -ge $deadline) {
			throw "app pool $ApiPoolName did not start within $PoolWaitSeconds seconds (state $($status.State))"
		}
		Start-Sleep -Seconds 1
	}
}

# Runs robocopy with its output in robocopy.log in the staging folder, and fails on exit code 8 or
# above (robocopy's codes below 8 report success with or without files copied or extra files seen).
function Invoke-Robocopy {
	param(
		[string]$Source,
		[string]$Destination,
		[string[]]$Options
	)

	$logPath = Join-Path $script:StagingPath 'robocopy.log'
	$arguments = @($Source, $Destination) + $Options + @('/R:5', '/W:2', '/NP', "/LOG+:$logPath")
	& $RobocopyPath @arguments | Out-Null
	$exitCode = $LASTEXITCODE
	if ($exitCode -ge 8) {
		throw "robocopy from $Source to $Destination exited with code $exitCode (see $logPath)"
	}
}

# Applies an idempotent migrations script batch by batch and returns the number of batches it
# executed. A line that is GO once trimmed (any case) ends a batch and is not sent; empty batches
# are skipped. Every batch runs on one connection after SET XACT_ABORT ON, so a runtime error
# inside a migration's transaction rolls that migration back whole, and the whole script shares
# one budget of TimeoutSeconds: each batch gets the remaining seconds, rounded up, as its timeout.
# It reads nothing but its parameters, so it can be extracted and run on its own.
function Invoke-MigrationScript {
	param(
		[string]$Path,
		[string]$ConnectionString,
		[int]$TimeoutSeconds
	)

	$ErrorActionPreference = 'Stop'
	$deadline = [System.DateTime]::UtcNow.AddSeconds($TimeoutSeconds)
	$getInnermostMessage = {
		param([System.Exception]$Exception)

		while ($null -ne $Exception.InnerException) {
			$Exception = $Exception.InnerException
		}
		$message = [string]$Exception.Message
		if ($message.Length -gt 1000) {
			$message = $message.Substring(0, 1000)
		}
		return $message
	}

	# ReadAllText drops a UTF-8 byte-order mark, so it is not part of the first batch.
	$text = [System.IO.File]::ReadAllText($Path, [System.Text.Encoding]::UTF8)
	$batches = New-Object System.Collections.Generic.List[string]
	$currentBatch = New-Object System.Text.StringBuilder
	foreach ($line in [regex]::Split($text, '\r?\n')) {
		if ([string]::Equals($line.Trim(), 'GO', [System.StringComparison]::OrdinalIgnoreCase)) {
			$batchText = $currentBatch.ToString()
			if (-not [string]::IsNullOrWhiteSpace($batchText)) {
				$batches.Add($batchText)
			}
			[void]$currentBatch.Clear()
		}
		else {
			[void]$currentBatch.AppendLine($line)
		}
	}
	$batchText = $currentBatch.ToString()
	if (-not [string]::IsNullOrWhiteSpace($batchText)) {
		$batches.Add($batchText)
	}
	$batchCount = $batches.Count
	if ($batchCount -eq 0) {
		throw 'the migrations script holds no batch'
	}

	# Pooling=False in the connection string: disposing the connection ends the session, so the
	# server rolls back any transaction a failed batch left open.
	$connection = New-Object System.Data.SqlClient.SqlConnection -ArgumentList $ConnectionString
	$command = $connection.CreateCommand()
	try {
		try {
			$connection.Open()
			$command.CommandText = 'SET XACT_ABORT ON;'
			$command.CommandTimeout = [System.Math]::Max(1, [int][System.Math]::Ceiling(($deadline - [System.DateTime]::UtcNow).TotalSeconds))
			[void]$command.ExecuteNonQuery()
		}
		catch {
			throw "the connection to the database failed: $(& $getInnermostMessage $_.Exception)"
		}

		for ($index = 0; $index -lt $batchCount; $index++) {
			$batchNumber = $index + 1
			$remainingSeconds = [int][System.Math]::Ceiling(($deadline - [System.DateTime]::UtcNow).TotalSeconds)
			if ($remainingSeconds -lt 1) {
				throw "batch $batchNumber of $batchCount not started: the $($TimeoutSeconds)-second budget is spent"
			}
			$command.CommandText = $batches[$index]
			$command.CommandTimeout = $remainingSeconds
			try {
				[void]$command.ExecuteNonQuery()
			}
			catch {
				throw "batch $batchNumber of $batchCount failed: $(& $getInnermostMessage $_.Exception)"
			}
		}
		return $batchCount
	}
	finally {
		$command.Dispose()
		$connection.Dispose()
	}
}

# Writes the one [FAIL] line and exits 1. If the API pool was stopped and has not been started
# again, starting it is attempted first, so a failed deploy does not leave the API down.
function Stop-WithFailure {
	param(
		[string]$Step,
		[string]$Reason
	)

	if ($script:ApiPoolStopped -and -not $script:ApiPoolStarted) {
		try {
			Start-ApiPool
			$Reason = "$Reason; app pool $ApiPoolName was started again"
		}
		catch {
			$Reason = "$Reason; starting app pool $ApiPoolName again also failed: $($_.Exception.Message)"
		}
	}
	$singleLineReason = ($Reason -replace '[\r\n]+', ' ').Trim()
	Write-Host "[FAIL] ${Step}: $singleLineReason"
	exit 1
}

# Any terminating error that escapes the enclosing catch below still ends in one [FAIL] line and
# exit 1.
trap {
	Stop-WithFailure -Step $script:CurrentStep -Reason $_.Exception.Message
}

try {
	# Reads the five parameters only. Values are not echoed: a rejected URL may carry a query string
	# that must not reach the output.
	Invoke-Step -Step 'parameters' -Action {
		if (-not ([string]::Equals($Target, 'Api', [System.StringComparison]::Ordinal) -or [string]::Equals($Target, 'Spa', [System.StringComparison]::Ordinal))) {
			throw 'Target must be Api or Spa'
		}
		if (-not (Test-BlobUrl -Url $PackageUrl)) {
			throw "PackageUrl must be an absolute https URI whose host ends in $BlobHostSuffix, with no query string or user information"
		}
		if (-not [regex]::IsMatch($PackageSha256, '\A[0-9A-Fa-f]{64}\z')) {
			throw "PackageSha256 must be exactly 64 hexadecimal characters (got $($PackageSha256.Length) characters)"
		}
		if ([string]::Equals($Target, 'Api', [System.StringComparison]::Ordinal)) {
			if ([string]::IsNullOrEmpty($MigrationsUrl) -or [string]::IsNullOrEmpty($MigrationsSha256)) {
				throw 'MigrationsUrl and MigrationsSha256 are required when Target is Api'
			}
			if (-not (Test-BlobUrl -Url $MigrationsUrl)) {
				throw "MigrationsUrl must be an absolute https URI whose host ends in $BlobHostSuffix, with no query string or user information"
			}
			if (-not [regex]::IsMatch($MigrationsSha256, '\A[0-9A-Fa-f]{64}\z')) {
				throw "MigrationsSha256 must be exactly 64 hexadecimal characters (got $($MigrationsSha256.Length) characters)"
			}
		}
		elseif (-not ([string]::IsNullOrEmpty($MigrationsUrl) -and [string]::IsNullOrEmpty($MigrationsSha256))) {
			throw 'MigrationsUrl and MigrationsSha256 must be empty when Target is Spa'
		}
	}

	Invoke-Step -Step 'startup' -Action {
		if (-not (Test-Path -LiteralPath $BootstrapRoot -PathType Container)) {
			throw "$BootstrapRoot does not exist; run the bootstrap-host Run Command, which creates it restricted, before deploying"
		}
		$targetFolder = $Target.ToLowerInvariant()
		$script:StagingPath = Join-Path (Join-Path $BootstrapRoot 'deploy') $targetFolder
		if (Test-Path -LiteralPath $script:StagingPath) {
			Remove-Item -LiteralPath $script:StagingPath -Recurse -Force
			if (Test-Path -LiteralPath $script:StagingPath) {
				throw "the staging folder $($script:StagingPath) could not be removed"
			}
		}
		New-Item -ItemType Directory -Path $script:StagingPath -Force | Out-Null
	}

	$packagePath = Join-Path $script:StagingPath 'package.zip'
	$extractPath = Join-Path $script:StagingPath 'package'
	$migrationsPath = Join-Path $script:StagingPath 'migrations.sql'
	$isApi = [string]::Equals($Target, 'Api', [System.StringComparison]::Ordinal)

	Invoke-Step -Step 'download' -Action {
		[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
		$accessToken = $null
		try {
			try {
				$tokenResponse = Invoke-RestMethod -Uri $ImdsTokenUrl -Headers @{ Metadata = 'true' } -Method Get -UseBasicParsing -TimeoutSec 60
			}
			catch {
				throw "the managed identity token request to the instance metadata service failed: $($_.Exception.Message)"
			}
			$accessToken = [string]$tokenResponse.access_token
			$tokenResponse = $null
			if ([string]::IsNullOrEmpty($accessToken)) {
				throw 'the instance metadata service returned no access token'
			}
			try {
				Invoke-WebRequest -Uri $PackageUrl -Headers @{ Authorization = "Bearer $accessToken"; 'x-ms-version' = $BlobApiVersion } -Method Get -OutFile $packagePath -UseBasicParsing -TimeoutSec 900
			}
			catch {
				throw "the blob request for the package failed: $($_.Exception.Message)"
			}
			if ($isApi) {
				try {
					Invoke-WebRequest -Uri $MigrationsUrl -Headers @{ Authorization = "Bearer $accessToken"; 'x-ms-version' = $BlobApiVersion } -Method Get -OutFile $migrationsPath -UseBasicParsing -TimeoutSec 900
				}
				catch {
					throw "the blob request for the migrations script failed: $($_.Exception.Message)"
				}
			}
		}
		finally {
			$accessToken = $null
		}
		if (-not (Test-Path -LiteralPath $packagePath -PathType Leaf)) {
			throw 'the blob request for the package wrote no file'
		}
		$length = (Get-Item -LiteralPath $packagePath).Length
		if ($length -eq 0) {
			throw 'the downloaded package is empty'
		}
		if (-not $isApi) {
			return "$length bytes"
		}
		if (-not (Test-Path -LiteralPath $migrationsPath -PathType Leaf)) {
			throw 'the blob request for the migrations script wrote no file'
		}
		$migrationsLength = (Get-Item -LiteralPath $migrationsPath).Length
		if ($migrationsLength -eq 0) {
			throw 'the downloaded migrations script is empty'
		}
		return "$length bytes, migrations script $migrationsLength bytes"
	}

	Invoke-Step -Step 'verify' -Action {
		$actualHash = (Get-FileHash -LiteralPath $packagePath -Algorithm SHA256).Hash
		if (-not [string]::Equals($actualHash, $PackageSha256, [System.StringComparison]::OrdinalIgnoreCase)) {
			throw "SHA-256 of the package is $($actualHash.ToLowerInvariant()), expected $($PackageSha256.ToLowerInvariant())"
		}
		if ($isApi) {
			$migrationsHash = (Get-FileHash -LiteralPath $migrationsPath -Algorithm SHA256).Hash
			if (-not [string]::Equals($migrationsHash, $MigrationsSha256, [System.StringComparison]::OrdinalIgnoreCase)) {
				throw "SHA-256 of the migrations script is $($migrationsHash.ToLowerInvariant()), which differs from MigrationsSha256"
			}
		}
	}

	Invoke-Step -Step 'extract' -Action {
		Add-Type -AssemblyName System.IO.Compression.FileSystem
		try {
			[System.IO.Compression.ZipFile]::ExtractToDirectory($packagePath, $extractPath)
		}
		catch {
			throw "the package could not be extracted: $($_.Exception.Message)"
		}
	}

	# Checks the extracted files only: nothing under C:\inetpub\dmauth and no app pool is touched
	# before this step has passed, so an empty or wrong package leaves the sites as they were.
	Invoke-Step -Step 'package' -Action {
		if ($isApi) {
			$requiredFiles = @('DMAuth.Web.dll', 'web.config')
		}
		else {
			$requiredFiles = @('index.html')
		}
		$missingFiles = @($requiredFiles | Where-Object { -not (Test-Path -LiteralPath (Join-Path $extractPath $_) -PathType Leaf) })
		if ($missingFiles.Count -gt 0) {
			throw "the package has no $($missingFiles -join ' and ') at its root"
		}
	}

	if ($isApi) {
		# The pool stop belongs to api site, so a failure to stop is reported as api site; the
		# migrations then run against a stopped API, before the site is mirrored.
		$script:CurrentStep = 'api site'
		Add-Type -Path $WebAdministrationPath | Out-Null
		# Set before the stop is requested: a stop that fails part way may still have stopped it.
		$script:ApiPoolStopped = $true
		Stop-ApiPool | Out-Null

		# A failure here goes through Stop-WithFailure, which starts the pool again on the old
		# code: the site folder has not been touched yet.
		Invoke-Step -Step 'migrations' -Action {
			$executedBatches = Invoke-MigrationScript -Path $migrationsPath -ConnectionString 'Server=.\SQLEXPRESS;Database=DMAuth;Integrated Security=SSPI;TrustServerCertificate=True;Connect Timeout=60;Pooling=False' -TimeoutSeconds 300
			return "$executedBatches batches"
		}

		Invoke-Step -Step 'api site' -Action {
			Invoke-Robocopy -Source $extractPath -Destination $ApiSitePath -Options @('/MIR', '/IS', '/IT')
			Start-ApiPool
		}
	}
	else {
		# Nothing under the SPA site is deleted: neither copy mirrors or purges, and every file named
		# web.config, at any depth, is excluded from both copies.
		Invoke-Step -Step 'spa site' -Action {
			if (-not (Test-Path -LiteralPath $SpaWebConfigPath -PathType Leaf)) {
				throw "$SpaWebConfigPath does not exist; run the bootstrap-dmauth Run Command, which writes it, before deploying the SPA"
			}
			$webConfigHashBefore = (Get-FileHash -LiteralPath $SpaWebConfigPath -Algorithm SHA256).Hash

			# Every file except web.config and the root index.html, then the root index.html alone, so
			# the new index.html is served only once every asset it references is in place.
			$rootIndexPath = Join-Path $extractPath 'index.html'
			Invoke-Robocopy -Source $extractPath -Destination $SpaSitePath -Options @('/E', '/IS', '/IT', '/XF', 'web.config', $rootIndexPath)
			if (Test-Path -LiteralPath $rootIndexPath -PathType Leaf) {
				Invoke-Robocopy -Source $extractPath -Destination $SpaSitePath -Options @('index.html', '/IS', '/IT', '/XF', 'web.config')
			}

			if (-not (Test-Path -LiteralPath $SpaWebConfigPath -PathType Leaf)) {
				throw "$SpaWebConfigPath is absent after the copy"
			}
			$webConfigHashAfter = (Get-FileHash -LiteralPath $SpaWebConfigPath -Algorithm SHA256).Hash
			if (-not [string]::Equals($webConfigHashBefore, $webConfigHashAfter, [System.StringComparison]::Ordinal)) {
				throw "$SpaWebConfigPath changed during the copy"
			}
		}
	}

	$script:CurrentStep = 'deploy-dmauth'
	Write-StepOk
}
catch {
	Stop-WithFailure -Step $script:CurrentStep -Reason $_.Exception.Message
}
exit 0
