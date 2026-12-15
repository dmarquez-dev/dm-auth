<#
.SYNOPSIS
    Bootstraps the shared hosting VM (contract C1.5): IIS, IIS URL Rewrite 2.1, the ASP.NET Core
    Hosting Bundle and SQL Server 2025 Express, installed in that order. Between IIS and URL
    Rewrite it hardens the host: IIS's Default Web Site is stopped and kept from starting, IIS's
    sites stop sending the Server header, and the built-in Administrator runs under UAC Admin
    Approval Mode.

.DESCRIPTION
    Delivered by the bootstrap-host managed Run Command and run under Windows PowerShell 5.1 as
    LocalSystem. Every step first checks whether its outcome already holds and skips the install
    or change when it does, so re-running the script on a finished VM changes nothing and exits 0.

    Protocol:
      - Each completed step writes one line "[OK] <step>", in this order: IIS, Default Web Site,
        Server header, Admin Approval Mode, URL Rewrite, Hosting Bundle, SQL Server Express.
      - Any failure writes one line "[FAIL] <step>: <reason>" and exits 1, which fails the
        deployment through treatFailureAsDeploymentFailure.
      - An installer exit code 3010 counts as success; the script then writes the line
        REBOOT-REQUIRED once and still exits 0.
      - Nothing else reaches the Run Command output, whose tail holds only 4 KB: each installer's
        standard output and standard error go to <installer>.stdout.log and <installer>.stderr.log
        under C:\ProgramData\DMBootstrap.
      - A transcript is written to C:\ProgramData\DMBootstrap\bootstrap-host.log.

    Installers are downloaded, extracted and run only under C:\ProgramData\DMBootstrap, whose
    directories the script creates with a DACL granting only NT AUTHORITY\SYSTEM and
    BUILTIN\Administrators, not inherited from C:\ProgramData. An existing directory there that
    inherits its parent's permissions, or that another principal owns or may write to, fails the
    run rather than being trusted.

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
# NT AUTHORITY\SYSTEM and BUILTIN\Administrators: the only principals that may own or write to the
# directories the script downloads into, extracts into and runs installers from.
$script:TrustedSids = @('S-1-5-18', 'S-1-5-32-544')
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

function Get-AccountName {
    # Names a SID for a failure message, or returns the SID itself when it does not resolve.
    param([System.Security.Principal.SecurityIdentifier] $Sid)

    try {
        return $Sid.Translate([System.Security.Principal.NTAccount]).Value
    }
    catch {
        # Ignorable: the name only decorates a failure that is raised anyway; the SID identifies it.
        return $Sid.Value
    }
}

function New-RestrictedDirectorySecurity {
    # A DACL that does not inherit from the parent and grants full control, inherited by every file
    # and subdirectory, to NT AUTHORITY\SYSTEM and BUILTIN\Administrators only.
    $security = New-Object -TypeName System.Security.AccessControl.DirectorySecurity
    $security.SetAccessRuleProtection($true, $false)
    foreach ($sid in $script:TrustedSids) {
        $rule = New-Object -TypeName System.Security.AccessControl.FileSystemAccessRule -ArgumentList @(
            (New-Object -TypeName System.Security.Principal.SecurityIdentifier -ArgumentList $sid),
            [System.Security.AccessControl.FileSystemRights]::FullControl,
            ([System.Security.AccessControl.InheritanceFlags]::ContainerInherit -bor [System.Security.AccessControl.InheritanceFlags]::ObjectInherit),
            [System.Security.AccessControl.PropagationFlags]::None,
            [System.Security.AccessControl.AccessControlType]::Allow
        )
        $security.AddAccessRule($rule)
    }
    return $security
}

function Get-RestrictedDirectoryViolation {
    # Lists every way a directory's security descriptor lets a principal other than SYSTEM and
    # BUILTIN\Administrators create, write, delete or re-permission anything in it: an owner outside
    # the two (an owner can always rewrite the DACL), a DACL that inherits from its parent, and any
    # allow entry for another principal carrying a right beyond read and execute (generic rights
    # included). An empty result means the directory is restricted.
    param([System.Security.AccessControl.DirectorySecurity] $Security)

    $violations = New-Object System.Collections.Generic.List[string]

    # SIDs are matched with Array.IndexOf, an ordinal String.Equals, not the culture-aware -contains.
    $owner = $Security.GetOwner([System.Security.Principal.SecurityIdentifier])
    if (-not $owner) {
        $violations.Add('it has no owner')
    }
    elseif ([System.Array]::IndexOf($script:TrustedSids, $owner.Value) -lt 0) {
        $violations.Add("it is owned by $(Get-AccountName $owner)")
    }

    if (-not $Security.AreAccessRulesProtected) {
        $violations.Add('it inherits permissions from its parent')
    }

    # Read and execute: ReadData, ReadExtendedAttributes, ExecuteFile, ReadAttributes, ReadPermissions
    # and Synchronize (0x1200A9), plus GENERIC_EXECUTE (0x20000000) and GENERIC_READ (0x80000000).
    $readOnlyMask = [int64] 0x1200A9 -bor [int64] 536870912 -bor [int64] 2147483648
    foreach ($rule in $Security.GetAccessRules($true, $true, [System.Security.Principal.SecurityIdentifier])) {
        if ($rule.AccessControlType -ne [System.Security.AccessControl.AccessControlType]::Allow) {
            continue
        }

        if ([System.Array]::IndexOf($script:TrustedSids, $rule.IdentityReference.Value) -ge 0) {
            continue
        }

        $rights = ([int64] [int] $rule.FileSystemRights) -band [int64] 4294967295
        if (($rights -band (-bnot $readOnlyMask)) -ne 0) {
            $violations.Add("it grants $($rule.FileSystemRights) to $(Get-AccountName $rule.IdentityReference)")
        }
    }

    return $violations.ToArray()
}

function Initialize-RestrictedDirectory {
    # Creates a directory when absent, with the DACL of New-RestrictedDirectorySecurity applied in
    # the same call, so it never exists with the permissions it would inherit from C:\ProgramData,
    # whose default ACL lets BUILTIN\Users create files and folders. Then checks the directory,
    # whether it was just created or already existed: it must be a real directory, not a junction
    # or symbolic link, and have no restricted-directory violation. A directory that fails is not
    # repaired but fails the step: a principal that could write to it may have left files in it or
    # still hold an open handle to one, and resetting the ACL revokes neither.
    param([string] $Path)

    if (-not (Test-Path -LiteralPath $Path)) {
        [void] [System.IO.Directory]::CreateDirectory($Path, (New-RestrictedDirectorySecurity))
    }

    $item = Get-Item -LiteralPath $Path -Force
    if (-not $item.PSIsContainer) {
        throw "$Path is not a directory"
    }

    if ($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint) {
        throw "$Path is a junction or symbolic link, not a directory restricted to SYSTEM and Administrators"
    }

    $violations = @(Get-RestrictedDirectoryViolation -Security (Get-Acl -LiteralPath $Path))
    if ($violations.Count -gt 0) {
        throw "$Path is not restricted to SYSTEM and Administrators ($($violations -join '; ')); remove the directory and re-run the script, which recreates it restricted"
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

function Read-DerElement {
    # Reads the DER tag and definite length at $Offset of $Bytes, without passing $End, and returns
    # the tag with the start and end offsets of the element's contents.
    param(
        [byte[]] $Bytes,
        [int] $Offset,
        [int] $End
    )

    if ($Offset + 2 -gt $End) {
        throw 'the certificate subject is not valid DER: truncated element'
    }

    $tag = [int] $Bytes[$Offset]
    if (($tag -band 0x1F) -eq 0x1F) {
        throw 'the certificate subject is not valid DER: multi-byte tag'
    }

    $length = [int] $Bytes[$Offset + 1]
    $contentStart = $Offset + 2
    if ($length -ge 0x80) {
        $lengthByteCount = $length -band 0x7F
        if ($lengthByteCount -eq 0 -or $lengthByteCount -gt 3 -or $contentStart + $lengthByteCount -gt $End) {
            throw 'the certificate subject is not valid DER: unsupported length'
        }

        $length = 0
        for ($index = 0; $index -lt $lengthByteCount; $index++) {
            $length = ($length * 256) + [int] $Bytes[$contentStart + $index]
        }
        $contentStart += $lengthByteCount
    }

    $contentEnd = $contentStart + $length
    if ($contentEnd -gt $End) {
        throw 'the certificate subject is not valid DER: element overruns its parent'
    }

    return [pscustomobject] @{ Tag = $tag; ContentStart = $contentStart; ContentEnd = $contentEnd }
}

function Get-SubjectOrganization {
    # Returns the value of every Organization attribute (O, OID 2.5.4.10) of a certificate's subject,
    # read from the DER encoding of the subject (the Name type of RFC 5280 4.1.2.4: a SEQUENCE of RDN
    # SETs of AttributeTypeAndValue SEQUENCEs) rather than from its text form, so text inside the
    # value of another attribute, such as a quoted CN, is never read as an Organization.
    param([System.Security.Cryptography.X509Certificates.X509Certificate2] $Certificate)

    $bytes = $Certificate.SubjectName.RawData
    $organizations = New-Object System.Collections.Generic.List[string]

    $name = Read-DerElement -Bytes $bytes -Offset 0 -End $bytes.Length
    if ($name.Tag -ne 0x30 -or $name.ContentEnd -ne $bytes.Length) {
        throw 'the certificate subject is not a DER Name'
    }

    $rdnOffset = $name.ContentStart
    while ($rdnOffset -lt $name.ContentEnd) {
        $rdn = Read-DerElement -Bytes $bytes -Offset $rdnOffset -End $name.ContentEnd
        if ($rdn.Tag -ne 0x31) {
            throw 'the certificate subject is not a DER Name: an RDN is not a SET'
        }

        $attributeOffset = $rdn.ContentStart
        while ($attributeOffset -lt $rdn.ContentEnd) {
            $attribute = Read-DerElement -Bytes $bytes -Offset $attributeOffset -End $rdn.ContentEnd
            if ($attribute.Tag -ne 0x30) {
                throw 'the certificate subject is not a DER Name: an attribute is not a SEQUENCE'
            }

            $type = Read-DerElement -Bytes $bytes -Offset $attribute.ContentStart -End $attribute.ContentEnd
            if ($type.Tag -ne 0x06) {
                throw 'the certificate subject is not a DER Name: an attribute type is not an OID'
            }

            $value = Read-DerElement -Bytes $bytes -Offset $type.ContentEnd -End $attribute.ContentEnd
            if ($value.ContentEnd -ne $attribute.ContentEnd) {
                throw 'the certificate subject is not a DER Name: an attribute has trailing data'
            }

            # 55-04-0A is the DER content of OID 2.5.4.10, id-at-organizationName.
            $oid = [System.BitConverter]::ToString($bytes, $type.ContentStart, $type.ContentEnd - $type.ContentStart)
            if ([string]::Equals($oid, '55-04-0A', [System.StringComparison]::Ordinal)) {
                # The DirectoryString choices of X520OrganizationName (RFC 5280 appendix A.1).
                switch ($value.Tag) {
                    0x0C { $encoding = [System.Text.Encoding]::UTF8 }
                    0x13 { $encoding = [System.Text.Encoding]::ASCII }
                    0x14 { $encoding = [System.Text.Encoding]::GetEncoding(28591) }
                    0x1C { $encoding = New-Object -TypeName System.Text.UTF32Encoding -ArgumentList @($true, $false) }
                    0x1E { $encoding = [System.Text.Encoding]::BigEndianUnicode }
                    default { throw ('the certificate subject has an Organization of unsupported string type 0x{0:X2}' -f $value.Tag) }
                }
                $organizations.Add($encoding.GetString($bytes, $value.ContentStart, $value.ContentEnd - $value.ContentStart))
            }

            $attributeOffset = $attribute.ContentEnd
        }

        $rdnOffset = $rdn.ContentEnd
    }

    return $organizations.ToArray()
}

function Assert-MicrosoftSignature {
    # Refuses a file unless its Authenticode signature is Valid and the signer certificate's subject
    # has exactly one Organization attribute, equal to Microsoft Corporation under an ordinal,
    # case-sensitive comparison. Not -cne: PowerShell's string operators are culture-aware and treat
    # a value with an added NUL, soft hyphen, zero-width joiner or byte order mark as equal.
    param([string] $Path)

    $signature = Get-AuthenticodeSignature -FilePath $Path
    if ($signature.Status -ne 'Valid') {
        throw "signature check failed for $Path : status $($signature.Status)"
    }

    $signer = $signature.SignerCertificate
    if (-not $signer) {
        throw "signature check failed for $Path : no signer certificate"
    }

    $organizations = @(Get-SubjectOrganization -Certificate $signer)
    if ($organizations.Count -ne 1 -or -not [string]::Equals($organizations[0], 'Microsoft Corporation', [System.StringComparison]::Ordinal)) {
        throw "signature check failed for $Path : signer '$($signer.Subject)' does not have the single Organization attribute 'Microsoft Corporation'"
    }
}

function Invoke-Installer {
    # Runs an installer, waits for it, and treats exit code 0 or 3010 as success; 3010 marks that a
    # reboot is required. The installer's standard output and standard error go to
    # <installer>.stdout.log and <installer>.stderr.log in the bootstrap root, never to the Run
    # Command output, whose 4 KB tail must keep the script's own protocol lines.
    param(
        [string] $FilePath,
        [string] $Arguments
    )

    $logBase = Join-Path $script:BootstrapRoot ([System.IO.Path]::GetFileNameWithoutExtension($FilePath))
    $process = Start-Process -FilePath $FilePath -ArgumentList $Arguments -Wait -PassThru -NoNewWindow -RedirectStandardOutput "$logBase.stdout.log" -RedirectStandardError "$logBase.stderr.log"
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

    # Its restart warning would reach the Run Command output; RestartNeeded below reports the same
    # fact as the protocol line REBOOT-REQUIRED.
    $result = Install-WindowsFeature -Name 'Web-Server' -IncludeManagementTools -WarningAction SilentlyContinue
    if (-not $result.Success) {
        throw "Install-WindowsFeature Web-Server returned exit code $($result.ExitCode)"
    }

    if ([string] $result.RestartNeeded -eq 'Yes') {
        $script:RebootRequired = $true
    }

    Write-StepOk
}

function New-ServerManager {
    # Microsoft.Web.Administration ships with IIS, so it is loaded only after the IIS step.
    Add-Type -Path (Join-Path $env:SystemRoot 'System32\inetsrv\Microsoft.Web.Administration.dll')
    return New-Object -TypeName Microsoft.Web.Administration.ServerManager
}

function Disable-DefaultWebSite {
    # IIS's Default Web Site answers a request for the bare IP address with IIS's default page, so
    # it is stopped and kept from starting with IIS (serverAutoStart false in applicationHost.config).
    # It is not deleted: stopping it is reversible.
    $script:CurrentStep = 'Default Web Site'

    $manager = New-ServerManager
    try {
        $site = $manager.Sites['Default Web Site']
        if ($null -eq $site) {
            Write-StepOk 'absent'
            return
        }

        if ($site.State -ne [Microsoft.Web.Administration.ObjectState]::Stopped) {
            [void] $site.Stop()
        }

        if ($site.ServerAutoStart) {
            $site.ServerAutoStart = $false
            $manager.CommitChanges()
        }
    }
    finally {
        $manager.Dispose()
    }

    Write-StepOk
}

function Disable-ServerHeader {
    # removeServerHeader on the server-level requestFiltering section (no location path) of
    # applicationHost.config, so every site on the VM stops sending Server: Microsoft-IIS/10.0.
    $script:CurrentStep = 'Server header'

    $manager = New-ServerManager
    try {
        $requestFiltering = $manager.GetApplicationHostConfiguration().GetSection('system.webServer/security/requestFiltering')
        if ($requestFiltering['removeServerHeader'] -ne $true) {
            $requestFiltering['removeServerHeader'] = $true
            $manager.CommitChanges()
        }
    }
    finally {
        $manager.Dispose()
    }

    Write-StepOk
}

function Enable-AdminApprovalMode {
    # UAC Admin Approval Mode for the built-in Administrator (Azure Windows security baseline
    # CCE-36494-3, FilterAdministratorToken = 1). Azure creates the VM's administrator by renaming
    # the built-in Administrator, which UAC does not filter by default, so without it every process
    # of the operator's session holds a full administrator token. It applies from the account's
    # next sign-in.
    $script:CurrentStep = 'Admin Approval Mode'

    $policyPath = 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System'
    $valueName = 'FilterAdministratorToken'

    if (Test-AdminApprovalMode -PolicyPath $policyPath -ValueName $valueName) {
        Write-StepOk
        return
    }

    # -Force replaces an existing value of another type or data with a REG_DWORD of 1.
    New-ItemProperty -LiteralPath $policyPath -Name $valueName -PropertyType DWord -Value 1 -Force | Out-Null

    if (-not (Test-AdminApprovalMode -PolicyPath $policyPath -ValueName $valueName)) {
        throw "$policyPath\$valueName is not a REG_DWORD of 1 after it was set"
    }

    Write-StepOk
}

function Test-AdminApprovalMode {
    # True when the policy key holds the value as a REG_DWORD equal to 1.
    param(
        [string] $PolicyPath,
        [string] $ValueName
    )

    $policyKey = Get-Item -LiteralPath $PolicyPath
    try {
        $value = $policyKey.GetValue($ValueName)
        if ($null -eq $value) {
            return $false
        }

        return ($policyKey.GetValueKind($ValueName) -eq [Microsoft.Win32.RegistryValueKind]::DWord -and [int] $value -eq 1)
    }
    finally {
        $policyKey.Close()
    }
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
    if (-not [string]::Equals($actualHash, [string] $file.hash, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "SHA-512 of $installerPath does not match the hash in releases.json for $latestRelease"
    }

    Assert-MicrosoftSignature -Path $installerPath

    $bundleLog = Join-Path $script:BootstrapRoot 'hosting-bundle-install.log'
    Invoke-Installer -FilePath $installerPath -Arguments "/install /quiet /norestart /log `"$bundleLog`""

    # Restart IIS so the ASP.NET Core Module V2 the bundle registered is loaded. The services'
    # "Waiting for service" progress warnings would reach the Run Command output; a service that
    # fails to stop or start still throws.
    Stop-Service -Name 'WAS' -Force -WarningAction SilentlyContinue
    Start-Service -Name 'W3SVC' -WarningAction SilentlyContinue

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
        Initialize-RestrictedDirectory -Path $directory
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
        # Its "Waiting for service" progress warnings would reach the Run Command output.
        Start-Service -Name $serviceName -WarningAction SilentlyContinue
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
    # The bootstrap root first, so the downloads directory is created inside an already restricted
    # tree; every download, extraction and installer run below happens under these directories.
    foreach ($directory in @($script:BootstrapRoot, $script:DownloadRoot)) {
        Initialize-RestrictedDirectory -Path $directory
    }

    Start-Transcript -Path $script:LogPath -Append | Out-Null
    $transcriptStarted = $true

    Install-Iis
    Disable-DefaultWebSite
    Disable-ServerHeader
    Enable-AdminApprovalMode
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
