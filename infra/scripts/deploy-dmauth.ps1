<#
.SYNOPSIS
	Deploys a DM Auth package, the API or the SPA, from blob storage to its IIS site on the shared VM
	(contract C1.9).

.DESCRIPTION
	Delivered inline by the deploy-dmauth-api or deploy-dmauth-spa managed Run Command, which the
	Deploy API and Deploy SPA workflows create, and run under Windows PowerShell 5.1 as LocalSystem.

	Steps, in order: parameters, startup, download, verify, extract, then api site or spa site,
	then deploy-dmauth.
	  - parameters checks the three parameters and touches nothing on the machine.
	  - startup requires C:\ProgramData\DMBootstrap, which bootstrap-host.ps1 creates restricted to
	    SYSTEM and Administrators, and never creates it: a folder created anywhere else would inherit
	    the permissions of C:\ProgramData. It recreates the staging folder deploy\api or deploy\spa
	    inside it, which inherits the restricted permissions.
	  - download takes a token for https://storage.azure.com/ from the instance metadata service, as
	    the VM's system-assigned identity, and fetches PackageUrl with it. No stored credential and no
	    shared access signature is used or accepted, and the token is never written anywhere.
	  - verify compares the package's SHA-256 with PackageSha256 before anything is extracted.
	  - api site stops app pool DMAuthApi, mirrors the package into C:\inetpub\dmauth\api and starts
	    the pool again. Once the pool has been stopped, any later failure first tries to start it.
	  - spa site copies the package into C:\inetpub\dmauth\spa without deleting anything there,
	    never copies a file named web.config, copies index.html last, and checks that the site's
	    web.config, which bootstrap-dmauth.ps1 writes, is unchanged.
	The script writes no IIS configuration: stopping and starting the pool are runtime operations.

	Protocol: each completed step writes "[OK] <step>"; a failure writes "[FAIL] <step>: <reason>"
	and exits 1; a successful run ends with "[OK] deploy-dmauth" and exits 0. Nothing else reaches
	the output: robocopy writes to robocopy.log in the staging folder.
	This file is ASCII only: Windows PowerShell 5.1 misreads non-ASCII text in a BOM-less script.

.PARAMETER Target
	Api or Spa, compared ordinally and case-sensitively.

.PARAMETER PackageUrl
	Absolute https URL of the package blob, on a host ending in .blob.core.windows.net, with no
	query string.

.PARAMETER PackageSha256
	SHA-256 of the package as 64 hexadecimal characters.
#>
[CmdletBinding()]
param(
	[Parameter(Mandatory = $true)]
	[string]$Target,

	[Parameter(Mandatory = $true)]
	[string]$PackageUrl,

	[Parameter(Mandatory = $true)]
	[string]$PackageSha256
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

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
	# Reads the three parameters only. Values are not echoed: a rejected PackageUrl may carry a
	# query string that must not reach the output.
	Invoke-Step -Step 'parameters' -Action {
		if (-not ([string]::Equals($Target, 'Api', [System.StringComparison]::Ordinal) -or [string]::Equals($Target, 'Spa', [System.StringComparison]::Ordinal))) {
			throw 'Target must be Api or Spa'
		}
		$packageUri = $null
		$validUrl = [System.Uri]::TryCreate($PackageUrl, [System.UriKind]::Absolute, [ref]$packageUri) -and
			[string]::Equals($packageUri.Scheme, 'https', [System.StringComparison]::Ordinal) -and
			$packageUri.Host.Length -gt $BlobHostSuffix.Length -and
			$packageUri.Host.EndsWith($BlobHostSuffix, [System.StringComparison]::OrdinalIgnoreCase) -and
			[string]::IsNullOrEmpty($packageUri.Query) -and
			[string]::IsNullOrEmpty($packageUri.UserInfo)
		if (-not $validUrl) {
			throw "PackageUrl must be an absolute https URI whose host ends in $BlobHostSuffix, with no query string or user information"
		}
		if (-not [regex]::IsMatch($PackageSha256, '\A[0-9A-Fa-f]{64}\z')) {
			throw "PackageSha256 must be exactly 64 hexadecimal characters (got $($PackageSha256.Length) characters)"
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
				throw "the blob request failed: $($_.Exception.Message)"
			}
		}
		finally {
			$accessToken = $null
		}
		if (-not (Test-Path -LiteralPath $packagePath -PathType Leaf)) {
			throw 'the blob request wrote no file'
		}
		$length = (Get-Item -LiteralPath $packagePath).Length
		if ($length -eq 0) {
			throw 'the downloaded package is empty'
		}
		return "$length bytes"
	}

	Invoke-Step -Step 'verify' -Action {
		$actualHash = (Get-FileHash -LiteralPath $packagePath -Algorithm SHA256).Hash
		if (-not [string]::Equals($actualHash, $PackageSha256, [System.StringComparison]::OrdinalIgnoreCase)) {
			throw "SHA-256 of the package is $($actualHash.ToLowerInvariant()), expected $($PackageSha256.ToLowerInvariant())"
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

	if ([string]::Equals($Target, 'Api', [System.StringComparison]::Ordinal)) {
		Invoke-Step -Step 'api site' -Action {
			Add-Type -Path $WebAdministrationPath
			# Set before the stop is requested: a stop that fails part way may still have stopped it.
			$script:ApiPoolStopped = $true
			Stop-ApiPool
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
