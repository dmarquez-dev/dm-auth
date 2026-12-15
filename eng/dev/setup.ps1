# PowerShell script to set up the DM Auth development environment against a local SQL Server.
# Restores the .NET local tools pinned in .config/dotnet-tools.json (dotnet-ef), applies the
# EF Core migrations, ensures the JWT signing key user secret exists,
# and, when -Seed is passed, seeds the test user and test client.
#
# Uses Windows authentication against the named instance; no Azure sign-in is needed.
# Requires PowerShell 7.1+ because the signing key is PEM-encoded with
# System.Security.Cryptography.PemEncoding.Write, a .NET 5 API, and PowerShell 7.1 is the
# first release built on .NET 5.
#
# Usage (from the repository root):
#   .\eng\dev\setup.ps1 -Seed
#   .\eng\dev\setup.ps1
#   .\eng\dev\setup.ps1 -Server 'localhost\Other' -Database 'DMAuth' -Seed

#Requires -Version 7.1

param(
    [string]$Server = 'localhost\Dev',
    [string]$Database = 'DMAuth',
    [switch]$Seed
)

$SolutionRoot     = Resolve-Path "$PSScriptRoot\..\.."
$WebProjectPath   = Join-Path $SolutionRoot 'src/DMAuth.Web'
$SeedScriptPath   = Join-Path $PSScriptRoot 'seed-data.sql'
$SigningKeyName   = 'Jwt:RsaPrivateKeyPem'
$ConnectionString = "Server=$Server;Database=$Database;Trusted_Connection=True;TrustServerCertificate=True"

Write-Host "DM Auth -- development environment setup" -ForegroundColor Cyan
Write-Host "  Server:   $Server" -ForegroundColor DarkGray
Write-Host "  Database: $Database" -ForegroundColor DarkGray

# Step 1: Restore the .NET local tools pinned in .config/dotnet-tools.json.
# Until they are restored, dotnet ef under the repository root exits 1 with
# 'Run "dotnet tool restore"', even when a global dotnet-ef is installed.
Write-Host "`n[tool-restore] Restoring the .NET local tools..." -ForegroundColor Yellow
Push-Location $SolutionRoot
try {
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) {
        Write-Host "[FAIL] tool-restore step failed: dotnet tool restore exited $LASTEXITCODE (manifest .config/dotnet-tools.json)." -ForegroundColor Red
        exit 1
    }
    Write-Host "[OK]   tool-restore step: local tools restored" -ForegroundColor Green
}
finally {
    Pop-Location
}

# Step 2: Apply EF Core migrations (creates the database when it does not exist)
Write-Host "`n[migration] Applying EF Core migrations..." -ForegroundColor Yellow
Push-Location $SolutionRoot
try {
    dotnet ef database update `
        --project src/DMAuth.Infrastructure `
        --startup-project src/DMAuth.Web `
        --connection $ConnectionString
    if ($LASTEXITCODE -ne 0) {
        Write-Host "[FAIL] migration step failed: dotnet ef database update exited $LASTEXITCODE (server '$Server', database '$Database')." -ForegroundColor Red
        exit 1
    }
    Write-Host "[OK]   migration step: migrations applied" -ForegroundColor Green
}
finally {
    Pop-Location
}

# Step 3: Ensure the JWT signing key user secret exists.
# The list output holds secret values, so it is kept in a variable and never written out.
Write-Host "`n[signing-key] Checking the $SigningKeyName user secret..." -ForegroundColor Yellow
$secretList = dotnet user-secrets list --project $WebProjectPath
if ($LASTEXITCODE -ne 0) {
    Write-Host "[FAIL] signing-key step failed: dotnet user-secrets list exited $LASTEXITCODE." -ForegroundColor Red
    exit 1
}

$keyIsSet = @($secretList | Where-Object { $_ -match "^$([regex]::Escape($SigningKeyName)) = \S" }).Count -gt 0
$secretList = $null

if ($keyIsSet) {
    Write-Host "[OK]   signing-key step: $SigningKeyName is already set; left unchanged" -ForegroundColor Green
}
else {
    # The failure message carries only the exception type, never key material.
    try {
        $rsa = [System.Security.Cryptography.RSA]::Create(2048)
        try {
            $privateKeyPem = [string]::new(
                [System.Security.Cryptography.PemEncoding]::Write('RSA PRIVATE KEY', $rsa.ExportRSAPrivateKey()))
        }
        finally {
            $rsa.Dispose()
        }
    }
    catch {
        Write-Host "[FAIL] signing-key step failed: could not generate the RSA key ($($_.Exception.GetType().FullName))." -ForegroundColor Red
        exit 1
    }

    # The set command's output is discarded so the key value can never reach the console.
    $null = dotnet user-secrets set $SigningKeyName $privateKeyPem --project $WebProjectPath 2>&1
    $setExitCode = $LASTEXITCODE
    $privateKeyPem = $null
    if ($setExitCode -ne 0) {
        Write-Host "[FAIL] signing-key step failed: dotnet user-secrets set exited $setExitCode." -ForegroundColor Red
        exit 1
    }
    Write-Host "[OK]   signing-key step: generated a 2048-bit RSA key and stored it as $SigningKeyName" -ForegroundColor Green
}

# Step 4: Seed the database, only when -Seed is passed
if ($Seed) {
    Write-Host "`n[seed] Seeding the database..." -ForegroundColor Yellow
    try {
        if (-not (Get-Module -ListAvailable -Name SqlServer)) {
            Write-Host "Installing SqlServer PowerShell module for the current user (one-time)..." -ForegroundColor DarkGray
            Install-Module SqlServer -Scope CurrentUser -AllowClobber -Force -ErrorAction Stop
        }

        Invoke-Sqlcmd -ConnectionString $ConnectionString -InputFile $SeedScriptPath -ErrorAction Stop
        Write-Host "[OK]   seed step: test user and test client present" -ForegroundColor Green
    }
    catch {
        Write-Host "[FAIL] seed step failed: $_" -ForegroundColor Red
        exit 1
    }
}
else {
    Write-Host "`n[seed] Skipped (pass -Seed to add the test user and test client)." -ForegroundColor DarkGray
}

Write-Host "`nSetup complete." -ForegroundColor Green
Write-Host "Start the API with: dotnet run --project src/DMAuth.Web --launch-profile https" -ForegroundColor DarkGray
