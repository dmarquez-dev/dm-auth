<#
.SYNOPSIS
    Bootstraps the shared hosting VM (contract C1.5): IIS, IIS URL Rewrite 2.1, the ASP.NET Core
    Hosting Bundle and SQL Server 2025 Express, installed in that order.

.DESCRIPTION
    Delivered by the bootstrap-host managed Run Command and run under Windows PowerShell 5.1 as
    LocalSystem. Every step first checks whether its outcome already holds and skips the install
    when it does, so re-running the script on a finished VM installs nothing and exits 0.

    Protocol:
      - Each completed step writes one line "[OK] <step>".
      - Any failure writes one line "[FAIL] <step>: <reason>" and exits 1, which fails the
        deployment through treatFailureAsDeploymentFailure.
      - An installer exit code 3010 counts as success; the script then writes the line
        REBOOT-REQUIRED once and still exits 0.
      - A transcript is written to C:\ProgramData\DMBootstrap\bootstrap-host.log.

    This file must stay ASCII only: the Run Command and Windows PowerShell 5.1 misread non-ASCII
    characters in a BOM-less script.

.PARAMETER DotNetChannel
    The .NET release channel whose ASP.NET Core Hosting Bundle is installed, e.g. 10.0.

.PARAMETER SqlInstanceName
    The SQL Server Express named instance to install.
#>
[CmdletBinding()]
param(
    [string] $DotNetChannel = '10.0',
    [string] $SqlInstanceName = 'SQLEXPRESS'
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12

$script:BootstrapRoot = 'C:\ProgramData\DMBootstrap'
$script:LogPath = 'C:\ProgramData\DMBootstrap\bootstrap-host.log'
$script:DownloadRoot = Join-Path $script:BootstrapRoot 'downloads'
$script:CurrentStep = 'Startup'
$script:RebootRequired = $false

$UrlRewriteMsiUrl = 'https://download.microsoft.com/download/1/2/8/128E2E22-C1B9-44A4-BE2A-5859ED1D4592/rewrite_amd64_en-US.msi'
$DotNetReleaseMetadataUrl = "https://builds.dotnet.microsoft.com/dotnet/release-metadata/$DotNetChannel/releases.json"
$SqlExpressInstallerUrl = 'https://download.microsoft.com/download/ffd82b4c-9955-47c0-8efe-6290f7795cf6/SQL2025-SSEI-Expr.exe'

function Write-StepOk {
    param([string] $Detail)

    if ($Detail) {
        Write-Host "[OK] $($script:CurrentStep) ($Detail)"
    }
    else {
        Write-Host "[OK] $($script:CurrentStep)"
    }
}

function Invoke-Download {
    # Downloads a URL to a file and fails the current step when the download fails or is empty.
    param(
        [string] $Url,
        [string] $Path
    )

    if (Test-Path -LiteralPath $Path) {
        Remove-Item -LiteralPath $Path -Force
    }

    try {
        Invoke-WebRequest -Uri $Url -OutFile $Path -UseBasicParsing
    }
    catch {
        throw "download failed from $Url : $($_.Exception.Message)"
    }

    if (-not (Test-Path -LiteralPath $Path) -or (Get-Item -LiteralPath $Path).Length -eq 0) {
        throw "download from $Url produced no file"
    }
}

function Assert-MicrosoftSignature {
    # Refuses a file unless its Authenticode signature is Valid and issued to Microsoft Corporation.
    param([string] $Path)

    $signature = Get-AuthenticodeSignature -FilePath $Path
    if ($signature.Status -ne 'Valid') {
        throw "signature check failed for $Path : status $($signature.Status)"
    }

    $subject = $signature.SignerCertificate.Subject
    if ($subject -notmatch '(^|,\s*)O=Microsoft Corporation(,|$)') {
        throw "signature check failed for $Path : signer '$subject' is not Microsoft Corporation"
    }
}

function Invoke-Installer {
    # Runs an installer, waits for it, and treats exit code 0 or 3010 as success; 3010 marks that a
    # reboot is required.
    param(
        [string] $FilePath,
        [string] $Arguments
    )

    $process = Start-Process -FilePath $FilePath -ArgumentList $Arguments -Wait -PassThru -NoNewWindow
    $installerExitCode = $process.ExitCode
    if ($null -eq $installerExitCode) {
        throw "installer $FilePath reported no exit code"
    }

    if ($installerExitCode -eq 3010) {
        $script:RebootRequired = $true
        return
    }

    if ($installerExitCode -ne 0) {
        throw "installer $FilePath exited with code $installerExitCode"
    }
}

function Install-Iis {
    $script:CurrentStep = 'IIS'

    $webServer = Get-WindowsFeature -Name 'Web-Server'
    $managementConsole = Get-WindowsFeature -Name 'Web-Mgmt-Console'
    if ($webServer.Installed -and $managementConsole.Installed) {
        Write-StepOk 'already installed'
        return
    }

    $result = Install-WindowsFeature -Name 'Web-Server' -IncludeManagementTools
    if (-not $result.Success) {
        throw "Install-WindowsFeature Web-Server returned exit code $($result.ExitCode)"
    }

    if ([string] $result.RestartNeeded -eq 'Yes') {
        $script:RebootRequired = $true
    }

    Write-StepOk
}

function Install-UrlRewrite {
    $script:CurrentStep = 'URL Rewrite'

    $rewriteDll = Join-Path $env:SystemRoot 'System32\inetsrv\rewrite.dll'
    if (Test-Path -LiteralPath $rewriteDll) {
        Write-StepOk 'already installed'
        return
    }

    $msiPath = Join-Path $script:DownloadRoot 'rewrite_amd64_en-US.msi'
    Invoke-Download -Url $UrlRewriteMsiUrl -Path $msiPath
    Assert-MicrosoftSignature -Path $msiPath

    $msiLog = Join-Path $script:BootstrapRoot 'urlrewrite-install.log'
    Invoke-Installer -FilePath (Join-Path $env:SystemRoot 'System32\msiexec.exe') -Arguments "/i `"$msiPath`" /qn /norestart /l*v `"$msiLog`""

    if (-not (Test-Path -LiteralPath $rewriteDll)) {
        throw "$rewriteDll is absent after install"
    }

    Write-StepOk
}

function Install-HostingBundle {
    $script:CurrentStep = 'Hosting Bundle'

    try {
        $metadata = Invoke-RestMethod -Uri $DotNetReleaseMetadataUrl -UseBasicParsing
    }
    catch {
        throw "download failed from $DotNetReleaseMetadataUrl : $($_.Exception.Message)"
    }

    $latestRelease = [string] $metadata.'latest-release'
    if (-not $latestRelease) {
        throw "$DotNetReleaseMetadataUrl has no latest-release"
    }

    $sharedFramework = Join-Path $env:ProgramFiles "dotnet\shared\Microsoft.AspNetCore.App\$latestRelease"
    if (Test-Path -LiteralPath $sharedFramework) {
        Write-StepOk "$latestRelease already installed"
        return
    }

    $release = @($metadata.releases | Where-Object { $_.'release-version' -eq $latestRelease }) | Select-Object -First 1
    if (-not $release) {
        throw "$DotNetReleaseMetadataUrl lists no release $latestRelease"
    }

    $file = @($release.'aspnetcore-runtime'.files | Where-Object { $_.name -eq 'dotnet-hosting-win.exe' }) | Select-Object -First 1
    if (-not $file -or -not $file.url -or -not $file.hash) {
        throw "release $latestRelease lists no dotnet-hosting-win.exe with a url and hash"
    }

    $installerPath = Join-Path $script:DownloadRoot 'dotnet-hosting-win.exe'
    Invoke-Download -Url $file.url -Path $installerPath

    $actualHash = (Get-FileHash -LiteralPath $installerPath -Algorithm SHA512).Hash
    if ($actualHash -ine $file.hash) {
        throw "SHA-512 of $installerPath does not match the hash in releases.json for $latestRelease"
    }

    Assert-MicrosoftSignature -Path $installerPath

    $bundleLog = Join-Path $script:BootstrapRoot 'hosting-bundle-install.log'
    Invoke-Installer -FilePath $installerPath -Arguments "/install /quiet /norestart /log `"$bundleLog`""

    # Restart IIS so the ASP.NET Core Module V2 the bundle registered is loaded.
    Stop-Service -Name 'WAS' -Force
    Start-Service -Name 'W3SVC'

    Write-StepOk $latestRelease
}

function Install-SqlExpress {
    # The whole SQL Server 2025 Express installation: the web installer downloads the Express media,
    # the media is extracted, and its setup installs the Database Engine only, Windows
    # authentication only, with BUILTIN\Administrators and NT AUTHORITY\SYSTEM as sysadmins.
    $script:CurrentStep = 'SQL Server Express'

    $serviceName = 'MSSQL$' + $SqlInstanceName
    if (Get-Service -Name $serviceName -ErrorAction SilentlyContinue) {
        Write-StepOk "$serviceName already installed"
        return
    }

    $webInstallerPath = Join-Path $script:DownloadRoot 'SQL2025-SSEI-Expr.exe'
    $mediaPath = Join-Path $script:BootstrapRoot 'sql-media'
    $setupRoot = Join-Path $script:BootstrapRoot 'sql-setup'
    foreach ($directory in @($mediaPath, $setupRoot)) {
        if (Test-Path -LiteralPath $directory) {
            Remove-Item -LiteralPath $directory -Recurse -Force
        }
        New-Item -ItemType Directory -Path $directory -Force | Out-Null
    }

    Invoke-Download -Url $SqlExpressInstallerUrl -Path $webInstallerPath
    Assert-MicrosoftSignature -Path $webInstallerPath
    Invoke-Installer -FilePath $webInstallerPath -Arguments "/ACTION=Download /MEDIAPATH=`"$mediaPath`" /MEDIATYPE=Core /QUIET"

    $media = @(Get-ChildItem -LiteralPath $mediaPath -Filter 'SQLEXPR*.exe' -Recurse -File) | Select-Object -First 1
    if (-not $media) {
        throw "the web installer downloaded no SQLEXPR*.exe media into $mediaPath"
    }

    Assert-MicrosoftSignature -Path $media.FullName
    Invoke-Installer -FilePath $media.FullName -Arguments "/Q /X:`"$setupRoot`""

    $setupPath = Join-Path $setupRoot 'setup.exe'
    if (-not (Test-Path -LiteralPath $setupPath)) {
        throw "the media extracted no setup.exe into $setupRoot"
    }

    Assert-MicrosoftSignature -Path $setupPath
    $setupArguments = @(
        '/Q',
        '/ACTION=Install',
        '/IACCEPTSQLSERVERLICENSETERMS',
        '/SUPPRESSPRIVACYSTATEMENTNOTICE',
        '/UPDATEENABLED=False',
        '/FEATURES=SQLENGINE',
        "/INSTANCENAME=$SqlInstanceName",
        '/SQLSYSADMINACCOUNTS="BUILTIN\Administrators" "NT AUTHORITY\SYSTEM"'
    ) -join ' '
    Invoke-Installer -FilePath $setupPath -Arguments $setupArguments

    $service = Get-Service -Name $serviceName -ErrorAction SilentlyContinue
    if (-not $service) {
        throw "service $serviceName is absent after install"
    }

    if ($service.Status -ne 'Running') {
        Start-Service -Name $serviceName
    }

    Assert-SqlExpress2025

    Write-StepOk ".\$SqlInstanceName"
}

function Assert-SqlExpress2025 {
    # Connects as LocalSystem with Windows authentication and fails unless the instance is
    # SQL Server 2025 (major version 17) Express.
    $connection = New-Object System.Data.SqlClient.SqlConnection "Server=.\$SqlInstanceName;Database=master;Integrated Security=SSPI;Connect Timeout=60"
    try {
        $connection.Open()
        $command = $connection.CreateCommand()
        $command.CommandText = "SELECT CONVERT(nvarchar(32), SERVERPROPERTY('ProductMajorVersion')), CONVERT(nvarchar(128), SERVERPROPERTY('Edition'))"
        $reader = $command.ExecuteReader()
        try {
            if (-not $reader.Read()) {
                throw 'SERVERPROPERTY query returned no row'
            }
            $majorVersion = [string] $reader.GetValue(0)
            $edition = [string] $reader.GetValue(1)
        }
        finally {
            $reader.Close()
        }
    }
    finally {
        $connection.Close()
    }

    if ($majorVersion -ne '17' -or $edition -notmatch 'Express') {
        throw "post-install check expected ProductMajorVersion 17 and an Express edition, found '$majorVersion' and '$edition'"
    }
}

# Main.
$exitCode = 0
$transcriptStarted = $false
try {
    foreach ($directory in @($script:BootstrapRoot, $script:DownloadRoot)) {
        if (-not (Test-Path -LiteralPath $directory)) {
            New-Item -ItemType Directory -Path $directory -Force | Out-Null
        }
    }

    Start-Transcript -Path $script:LogPath -Append | Out-Null
    $transcriptStarted = $true

    Install-Iis
    Install-UrlRewrite
    Install-HostingBundle
    Install-SqlExpress

    if ($script:RebootRequired) {
        Write-Host 'REBOOT-REQUIRED'
    }
}
catch {
    $reason = ($_.Exception.Message -replace '[\r\n]+', ' ').Trim()
    Write-Host "[FAIL] $($script:CurrentStep): $reason"
    $exitCode = 1
}

if ($transcriptStarted) {
    Stop-Transcript | Out-Null
}
exit $exitCode
