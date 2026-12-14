<#
.SYNOPSIS
	Configures the DM Auth IIS sites, app pools, API settings, SPA web.config and database on the
	shared VM (contract C2.5).

.DESCRIPTION
	Delivered by the bootstrap-dmauth managed Run Command (infra/modules/dmauth-bootstrap.bicep) and
	run under Windows PowerShell 5.1 as LocalSystem on a VM where bootstrap-host.ps1 has installed
	IIS, IIS URL Rewrite, the ASP.NET Core Hosting Bundle and SQL Server Express (contract C1.5).
	No parameter carries a secret.

	Idempotent: a re-run creates no duplicate pool, site, binding, login, user or role membership.
	It rewrites the SPA web.config and resets the six API environment variables to the values passed.
	It never creates or removes an https binding: the runbook's win-acme step owns those.

	Protocol: each completed step writes "[OK] <step>"; a failure writes "[FAIL] <step>: <reason>"
	and exits 1. The transcript is C:\ProgramData\DMBootstrap\bootstrap-dmauth.log; when that
	directory does not exist the script fails at step "log" before changing anything, and leaves it
	to bootstrap-host to create.
	This file is ASCII only: Windows PowerShell 5.1 misreads non-ASCII text in a BOM-less script.

.PARAMETER ApiHostName
	Host name of the API site, e.g. api.auth.example.com.

.PARAMETER SpaHostName
	Host name of the SPA site, e.g. auth.example.com.

.PARAMETER KeyVaultUri
	URI of the DM Auth Key Vault (the keyVaultUri output of infra/dmauth.bicep).

.PARAMETER DataProtectionKeyId
	Versionless identifier of the Data Protection key (the dataProtectionKeyId output).

.PARAMETER JwtAudience
	Audience the API issues and validates JWTs for.

.PARAMETER SpaWebConfigBase64
	Base64 of infra/iis/dmauth-spa.web.config, the SPA web.config template.
#>
[CmdletBinding()]
param(
	[Parameter(Mandatory = $true)]
	[string]$ApiHostName,

	[Parameter(Mandatory = $true)]
	[string]$SpaHostName,

	[Parameter(Mandatory = $true)]
	[string]$KeyVaultUri,

	[Parameter(Mandatory = $true)]
	[string]$DataProtectionKeyId,

	[Parameter(Mandatory = $true)]
	[string]$JwtAudience,

	[Parameter(Mandatory = $true)]
	[string]$SpaWebConfigBase64
)

$ErrorActionPreference = 'Stop'

$LogDirectory = 'C:\ProgramData\DMBootstrap'
$LogPath = Join-Path $LogDirectory 'bootstrap-dmauth.log'
$InetsrvPath = Join-Path $env:SystemRoot 'System32\inetsrv'
$WebAdministrationPath = Join-Path $InetsrvPath 'Microsoft.Web.Administration.dll'
$RewriteModulePath = Join-Path $InetsrvPath 'rewrite.dll'
$SqlServiceName = 'MSSQL$SQLEXPRESS'
$SqlConnectionString = 'Server=.\SQLEXPRESS;Database=master;Integrated Security=SSPI;TrustServerCertificate=True;Connect Timeout=60'
$DatabaseName = 'DMAuth'
$ApiPoolName = 'DMAuthApi'
$SpaPoolName = 'DMAuthSpa'
$ApiSiteName = 'DMAuthApi'
$SpaSiteName = 'DMAuthSpa'
$ApiSitePath = 'C:\inetpub\dmauth\api'
$SpaSitePath = 'C:\inetpub\dmauth\spa'
$RedirectRuleName = 'DMAuth HTTP to HTTPS'
$ApiOriginToken = '__API_ORIGIN__'
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$script:TranscriptStarted = $false

function Write-StepOk {
	param([string]$Step)

	Write-Host "[OK] $Step"
}

function Stop-WithFailure {
	param(
		[string]$Step,
		[string]$Reason
	)

	$singleLineReason = ($Reason -replace '[\r\n]+', ' ').Trim()
	Write-Host "[FAIL] ${Step}: $singleLineReason"
	if ($script:TranscriptStarted) {
		try {
			Stop-Transcript | Out-Null
		}
		catch {
			# The failure is already written; a transcript that cannot close must not mask it.
			Write-Host "transcript could not be stopped: $($_.Exception.Message)"
		}
	}
	exit 1
}

function Invoke-Step {
	param(
		[string]$Step,
		[scriptblock]$Action
	)

	try {
		& $Action | Out-Null
	}
	catch {
		Stop-WithFailure -Step $Step -Reason $_.Exception.Message
	}
	Write-StepOk -Step $Step
}

function New-ServerManager {
	return New-Object Microsoft.Web.Administration.ServerManager
}

# Serializes the attributes of a rewrite rule that this script sets, so an existing rule can be
# compared with the desired one through the same configuration API on both sides.
function Get-RewriteRuleSignature {
	param($Rule)

	$parts = New-Object System.Collections.Generic.List[string]
	$parts.Add([string]$Rule['name'])
	$parts.Add([string]$Rule['stopProcessing'])
	$parts.Add([string]$Rule.GetChildElement('match')['url'])
	$conditions = $Rule.GetChildElement('conditions')
	$parts.Add([string]$conditions['logicalGrouping'])
	foreach ($condition in $conditions.GetCollection()) {
		foreach ($attributeName in @('input', 'pattern', 'negate', 'ignoreCase')) {
			$parts.Add([string]$condition[$attributeName])
		}
	}
	$action = $Rule.GetChildElement('action')
	foreach ($attributeName in @('type', 'url', 'redirectType', 'appendQueryString')) {
		$parts.Add([string]$action[$attributeName])
	}
	return ($parts -join '|')
}

# Builds, without adding it, the API site's http to https rule: a permanent redirect to the same
# host and path over https, except paths under /.well-known/acme-challenge/.
function New-RedirectRule {
	param($Rules)

	$rule = $Rules.CreateElement('rule')
	$rule['name'] = $RedirectRuleName
	$rule['stopProcessing'] = $true
	$rule.GetChildElement('match')['url'] = '(.*)'
	$conditions = $rule.GetChildElement('conditions')
	$conditions['logicalGrouping'] = 'MatchAll'
	$conditionCollection = $conditions.GetCollection()
	$httpsCondition = $conditionCollection.CreateElement('add')
	$httpsCondition['input'] = '{HTTPS}'
	$httpsCondition['pattern'] = 'off'
	$httpsCondition['ignoreCase'] = $true
	[void]$conditionCollection.Add($httpsCondition)
	$acmeCondition = $conditionCollection.CreateElement('add')
	$acmeCondition['input'] = '{REQUEST_URI}'
	$acmeCondition['pattern'] = '^/\.well-known/acme-challenge/'
	$acmeCondition['negate'] = $true
	[void]$conditionCollection.Add($acmeCondition)
	$action = $rule.GetChildElement('action')
	$action['type'] = 'Redirect'
	$action['url'] = 'https://{HTTP_HOST}{REQUEST_URI}'
	$action['redirectType'] = 'Permanent'
	$action['appendQueryString'] = $false
	return $rule
}

function Invoke-SqlBatch {
	param(
		[System.Data.SqlClient.SqlConnection]$Connection,
		[string]$Sql
	)

	$command = $Connection.CreateCommand()
	try {
		$command.CommandText = $Sql
		$command.CommandTimeout = 120
		[void]$command.ExecuteNonQuery()
	}
	finally {
		$command.Dispose()
	}
}

# Any terminating error that escapes a step's own handling still ends in one [FAIL] line and exit 1.
trap {
	Stop-WithFailure -Step 'bootstrap-dmauth' -Reason $_.Exception.Message
}

# Prerequisites are read before anything on the VM changes, the transcript included.
$missingPrerequisites = New-Object System.Collections.Generic.List[string]
$iisPresent = ($null -ne (Get-Service -Name 'W3SVC' -ErrorAction SilentlyContinue)) -and (Test-Path -LiteralPath $WebAdministrationPath)
if (-not $iisPresent) {
	$missingPrerequisites.Add("IIS (W3SVC service and $WebAdministrationPath)")
}
$aspNetCoreModulePresent = $false
$aspNetCoreModuleDetail = 'AspNetCoreModuleV2 is not in system.webServer/globalModules'
if ($iisPresent) {
	try {
		Add-Type -Path $WebAdministrationPath
		$probeManager = New-ServerManager
		try {
			$globalModules = $probeManager.GetApplicationHostConfiguration().GetSection('system.webServer/globalModules').GetCollection()
			foreach ($globalModule in $globalModules) {
				if ($globalModule['name'] -eq 'AspNetCoreModuleV2') {
					$aspNetCoreModulePresent = $true
				}
			}
		}
		finally {
			$probeManager.Dispose()
		}
	}
	catch {
		# Not swallowed: an unreadable IIS configuration is reported below as the module missing.
		$aspNetCoreModuleDetail = "globalModules could not be read: $($_.Exception.Message)"
	}
}
else {
	$aspNetCoreModuleDetail = 'IIS is absent'
}
if (-not $aspNetCoreModulePresent) {
	$missingPrerequisites.Add("ASP.NET Core Module V2 ($aspNetCoreModuleDetail)")
}
if (-not (Test-Path -LiteralPath $RewriteModulePath)) {
	$missingPrerequisites.Add("IIS URL Rewrite ($RewriteModulePath)")
}
if ($null -eq (Get-Service -Name $SqlServiceName -ErrorAction SilentlyContinue)) {
	$missingPrerequisites.Add("SQL Server Express (service $SqlServiceName)")
}

# The log directory is never created here: bootstrap-host creates it restricted to SYSTEM and
# Administrators, and one created here would inherit C:\ProgramData's permissions.
if (-not (Test-Path -LiteralPath $LogDirectory)) {
	Stop-WithFailure -Step 'log' -Reason "$LogDirectory does not exist; run the shared deployment (bootstrap-host) first"
}
try {
	Start-Transcript -Path $LogPath -Append | Out-Null
	$script:TranscriptStarted = $true
}
catch {
	Stop-WithFailure -Step 'log' -Reason $_.Exception.Message
}
Write-StepOk -Step 'log'

if ($missingPrerequisites.Count -gt 0) {
	Stop-WithFailure -Step 'prerequisites' -Reason ('missing ' + ($missingPrerequisites -join '; '))
}
Write-StepOk -Step 'prerequisites'

Invoke-Step -Step 'parameters' -Action {
	$hostNamePattern = '^(?=.{1,253}$)[A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?(\.[A-Za-z0-9]([A-Za-z0-9-]{0,61}[A-Za-z0-9])?)*$'
	foreach ($hostName in @($ApiHostName, $SpaHostName)) {
		if ($hostName -notmatch $hostNamePattern) {
			throw "'$hostName' is not a valid host name"
		}
	}
	foreach ($uriText in @($KeyVaultUri, $DataProtectionKeyId)) {
		$parsedUri = $null
		if (-not [System.Uri]::TryCreate($uriText, [System.UriKind]::Absolute, [ref]$parsedUri) -or $parsedUri.Scheme -ne 'https') {
			throw "'$uriText' is not an absolute https URI"
		}
	}
	if ([string]::IsNullOrWhiteSpace($JwtAudience)) {
		throw 'JwtAudience is empty'
	}
	if ([string]::IsNullOrWhiteSpace($SpaWebConfigBase64)) {
		throw 'SpaWebConfigBase64 is empty'
	}
}

# Item 1: app pools with No Managed Code, ApplicationPoolIdentity and the user profile loaded.
Invoke-Step -Step 'app pools' -Action {
	$manager = New-ServerManager
	try {
		foreach ($poolName in @($ApiPoolName, $SpaPoolName)) {
			$pool = $manager.ApplicationPools[$poolName]
			if ($null -eq $pool) {
				$pool = $manager.ApplicationPools.Add($poolName)
				Write-Host "created app pool $poolName"
			}
			if ($pool.ManagedRuntimeVersion -ne '') {
				$pool.ManagedRuntimeVersion = ''
			}
			if ($pool.ProcessModel.IdentityType -ne [Microsoft.Web.Administration.ProcessModelIdentityType]::ApplicationPoolIdentity) {
				$pool.ProcessModel.IdentityType = [Microsoft.Web.Administration.ProcessModelIdentityType]::ApplicationPoolIdentity
			}
			if (-not $pool.ProcessModel.LoadUserProfile) {
				$pool.ProcessModel.LoadUserProfile = $true
			}
		}
		$manager.CommitChanges()
	}
	finally {
		$manager.Dispose()
	}
}

# Item 2: the API settings live on the app pool in applicationHost.config, so an API deployment
# that replaces the site's web.config never removes them. OAuth:ClientIdPrefix is not set here:
# src/DMAuth.Web/appsettings.json supplies it.
Invoke-Step -Step 'API environment variables' -Action {
	$settings = [ordered]@{
		'ConnectionStrings__KeyVault'   = $KeyVaultUri
		'KeyVault__DataProtectionKeyId' = $DataProtectionKeyId
		'Jwt__Issuer'                   = "https://$ApiHostName"
		'Jwt__Audience'                 = $JwtAudience
		'Cors__AllowedOrigins__0'       = "https://$SpaHostName"
		'Client__BaseUrl'               = "https://$SpaHostName"
	}
	$manager = New-ServerManager
	try {
		$pool = $manager.ApplicationPools[$ApiPoolName]
		$variables = $pool.GetCollection('environmentVariables')

		# The collection holds exactly the six names: anything else is removed.
		$unexpected = @()
		foreach ($variable in $variables) {
			if (-not $settings.Contains([string]$variable['name'])) {
				$unexpected += $variable
			}
		}
		foreach ($variable in $unexpected) {
			Write-Host "removed environment variable $($variable['name'])"
			$variables.Remove($variable)
		}

		foreach ($name in $settings.Keys) {
			$value = [string]$settings[$name]
			$existing = @()
			foreach ($variable in $variables) {
				if ([string]$variable['name'] -eq $name) {
					$existing += $variable
				}
			}
			if ($existing.Count -eq 0) {
				$element = $variables.CreateElement('add')
				$element['name'] = $name
				$element['value'] = $value
				[void]$variables.Add($element)
			}
			else {
				if ([string]$existing[0]['value'] -cne $value) {
					$existing[0]['value'] = $value
				}
				for ($index = 1; $index -lt $existing.Count; $index++) {
					$variables.Remove($existing[$index])
				}
			}
		}
		$manager.CommitChanges()
	}
	finally {
		$manager.Dispose()
	}
}

# Item 3: sites with an http port-80 host-name binding. Directories, sites and bindings are
# created only when absent; no https binding is created and no binding is removed.
Invoke-Step -Step 'sites' -Action {
	$definitions = @(
		@{ Name = $ApiSiteName; Path = $ApiSitePath; Pool = $ApiPoolName; HostName = $ApiHostName },
		@{ Name = $SpaSiteName; Path = $SpaSitePath; Pool = $SpaPoolName; HostName = $SpaHostName }
	)
	foreach ($definition in $definitions) {
		if (-not (Test-Path -LiteralPath $definition.Path)) {
			New-Item -ItemType Directory -Path $definition.Path -Force | Out-Null
		}
	}
	$manager = New-ServerManager
	try {
		foreach ($definition in $definitions) {
			$bindingInformation = '*:80:' + $definition.HostName
			$site = $manager.Sites[$definition.Name]
			if ($null -eq $site) {
				$site = $manager.Sites.Add($definition.Name, 'http', $bindingInformation, $definition.Path)
				$site.Applications['/'].ApplicationPoolName = $definition.Pool
				Write-Host "created site $($definition.Name)"
				continue
			}
			$rootApplication = $site.Applications['/']
			if ($rootApplication.ApplicationPoolName -ne $definition.Pool) {
				$rootApplication.ApplicationPoolName = $definition.Pool
			}
			$rootDirectory = $rootApplication.VirtualDirectories['/']
			if ($rootDirectory.PhysicalPath -ne $definition.Path) {
				$rootDirectory.PhysicalPath = $definition.Path
			}
			$hasHttpBinding = $false
			foreach ($binding in $site.Bindings) {
				if ($binding.Protocol -eq 'http' -and $binding.BindingInformation -eq $bindingInformation) {
					$hasHttpBinding = $true
				}
			}
			if (-not $hasHttpBinding) {
				[void]$site.Bindings.Add($bindingInformation, 'http')
				Write-Host "added binding http $bindingInformation to $($definition.Name)"
			}
		}
		$manager.CommitChanges()
	}
	finally {
		$manager.Dispose()
	}
}

# Item 4, API site: the redirect lives in <location path="DMAuthApi"> of applicationHost.config,
# because an API deployment replaces C:\inetpub\dmauth\api\web.config. The rule is written only
# when absent or different, first in the location's rule list.
Invoke-Step -Step 'API HTTP to HTTPS redirect' -Action {
	$manager = New-ServerManager
	try {
		$rules = $manager.GetApplicationHostConfiguration().GetSection('system.webServer/rewrite/rules', $ApiSiteName).GetCollection()
		$desiredRule = New-RedirectRule -Rules $rules
		$existingRule = $null
		$existingIndex = 0
		$position = 0
		foreach ($rule in $rules) {
			if ($null -eq $existingRule -and [string]$rule['name'] -eq $RedirectRuleName) {
				$existingRule = $rule
				$existingIndex = $position
			}
			$position++
		}
		if ($null -ne $existingRule -and (Get-RewriteRuleSignature -Rule $existingRule) -ceq (Get-RewriteRuleSignature -Rule $desiredRule)) {
			Write-Host "rule '$RedirectRuleName' already in place"
			return
		}
		if ($null -ne $existingRule) {
			$rules.Remove($existingRule)
		}
		[void]$rules.AddAt($existingIndex, $desiredRule)
		$manager.CommitChanges()
	}
	finally {
		$manager.Dispose()
	}
}

# Item 5: the SPA web.config is the decoded template with the API origin filled in, rewritten on
# every run.
Invoke-Step -Step 'SPA web.config' -Action {
	$template = $Utf8NoBom.GetString([System.Convert]::FromBase64String($SpaWebConfigBase64))
	if ($template.Length -gt 0 -and $template[0] -eq [char]0xFEFF) {
		$template = $template.Substring(1)
	}
	if (-not $template.Contains($ApiOriginToken)) {
		throw "the template does not contain $ApiOriginToken"
	}
	$content = $template.Replace($ApiOriginToken, "https://$ApiHostName")
	$parsed = New-Object System.Xml.XmlDocument
	$parsed.LoadXml($content)
	[System.IO.File]::WriteAllText((Join-Path $SpaSitePath 'web.config'), $content, $Utf8NoBom)
}

# Item 6: database, Windows login and database user, through Windows authentication as
# LocalSystem (a sysadmin per C1.5). System.Data.SqlClient ships with .NET Framework, so this does
# not depend on sqlcmd, which C1.5 does not guarantee. Every statement is guarded by an existence
# check; no table is created and no port or firewall rule is touched.
Invoke-Step -Step 'database' -Action {
	$service = Get-Service -Name $SqlServiceName
	if ($service.Status -ne 'Running') {
		Start-Service -Name $SqlServiceName
		$service.WaitForStatus('Running', [System.TimeSpan]::FromSeconds(120))
	}

	$connection = New-Object System.Data.SqlClient.SqlConnection -ArgumentList $SqlConnectionString
	try {
		$connection.Open()

		Invoke-SqlBatch -Connection $connection -Sql @'
IF DB_ID(N'DMAuth') IS NULL
	CREATE DATABASE [DMAuth];
'@

		# The app pool exists (step "app pools"), so its virtual account resolves; the retry covers
		# the short delay before Windows resolves a newly created pool's account.
		$createLoginSql = @'
IF NOT EXISTS (SELECT 1 FROM sys.server_principals WHERE name = N'IIS APPPOOL\DMAuthApi')
	CREATE LOGIN [IIS APPPOOL\DMAuthApi] FROM WINDOWS;
'@
		$attempt = 1
		while ($true) {
			try {
				Invoke-SqlBatch -Connection $connection -Sql $createLoginSql
				break
			}
			catch {
				if ($attempt -ge 12) {
					throw
				}
				Write-Host "login IIS APPPOOL\DMAuthApi not created yet (attempt $attempt): $($_.Exception.Message)"
				Start-Sleep -Seconds 5
				$attempt++
			}
		}

		$connection.ChangeDatabase($DatabaseName)

		Invoke-SqlBatch -Connection $connection -Sql @'
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = N'IIS APPPOOL\DMAuthApi')
	CREATE USER [IIS APPPOOL\DMAuthApi] FOR LOGIN [IIS APPPOOL\DMAuthApi];
'@

		Invoke-SqlBatch -Connection $connection -Sql @'
IF NOT EXISTS (
	SELECT 1
	FROM sys.database_role_members AS role_members
	JOIN sys.database_principals AS roles ON roles.principal_id = role_members.role_principal_id
	JOIN sys.database_principals AS members ON members.principal_id = role_members.member_principal_id
	WHERE roles.name = N'db_datareader' AND members.name = N'IIS APPPOOL\DMAuthApi')
	ALTER ROLE [db_datareader] ADD MEMBER [IIS APPPOOL\DMAuthApi];

IF NOT EXISTS (
	SELECT 1
	FROM sys.database_role_members AS role_members
	JOIN sys.database_principals AS roles ON roles.principal_id = role_members.role_principal_id
	JOIN sys.database_principals AS members ON members.principal_id = role_members.member_principal_id
	WHERE roles.name = N'db_datawriter' AND members.name = N'IIS APPPOOL\DMAuthApi')
	ALTER ROLE [db_datawriter] ADD MEMBER [IIS APPPOOL\DMAuthApi];
'@

		# The user is a member of db_datareader and db_datawriter and of no other role.
		Invoke-SqlBatch -Connection $connection -Sql @'
DECLARE @roleName sysname;
DECLARE @statement nvarchar(max);
DECLARE extra_roles CURSOR LOCAL FAST_FORWARD FOR
	SELECT roles.name
	FROM sys.database_role_members AS role_members
	JOIN sys.database_principals AS roles ON roles.principal_id = role_members.role_principal_id
	JOIN sys.database_principals AS members ON members.principal_id = role_members.member_principal_id
	WHERE members.name = N'IIS APPPOOL\DMAuthApi'
		AND roles.name NOT IN (N'db_datareader', N'db_datawriter');
OPEN extra_roles;
FETCH NEXT FROM extra_roles INTO @roleName;
WHILE @@FETCH_STATUS = 0
BEGIN
	SET @statement = N'ALTER ROLE ' + QUOTENAME(@roleName) + N' DROP MEMBER ' + QUOTENAME(N'IIS APPPOOL\DMAuthApi') + N';';
	EXEC sys.sp_executesql @statement;
	FETCH NEXT FROM extra_roles INTO @roleName;
END;
CLOSE extra_roles;
DEALLOCATE extra_roles;
'@
	}
	finally {
		$connection.Dispose()
	}
}

Write-StepOk -Step 'bootstrap-dmauth'
try {
	Stop-Transcript | Out-Null
}
catch {
	# Every step has succeeded; a transcript that cannot close does not undo the configuration.
	Write-Host "transcript could not be stopped: $($_.Exception.Message)"
}
exit 0
