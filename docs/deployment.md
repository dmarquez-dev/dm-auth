# Deploying DM Auth to Azure

This runbook builds DM Auth's production environment from the Bicep under [`infra/`](../infra/) and replaces the hand-built App Service environment in the old `rg-dmauth`. The hosting decision, its prices and its alternatives are recorded in [ADR-011](architecture-decisions.md).

Run every step in order. Unless a step says it runs on the VM, run it in PowerShell 7.1 or later on your own machine, from the repository root, signed in to Azure. Placeholders are written in angle brackets: `<spaHostName>` and `<apiHostName>` are the two host names you choose in step 3.2, and `<subscription-id>` is the subscription you deploy to. Never paste a password, private key or real IP address into a file in this repository: it is public.

## Contents

1. [What gets deployed](#1-what-gets-deployed)
2. [Prerequisites](#2-prerequisites)
3. [Prepare the parameter values](#3-prepare-the-parameter-values)
4. [Deploy the shared host](#4-deploy-the-shared-host)
5. [Before the teardown: what the move loses](#5-before-the-teardown-what-the-move-loses)
6. [Tear down the old rg-dmauth](#6-tear-down-the-old-rg-dmauth)
7. [Deploy DM Auth](#7-deploy-dm-auth)
8. [The API's settings](#8-the-apis-settings)
9. [Seed the JWT signing key](#9-seed-the-jwt-signing-key)
10. [DNS and certificates](#10-dns-and-certificates)
11. [Apply the database migrations](#11-apply-the-database-migrations)
12. [First API deployment](#12-first-api-deployment)
13. [First SPA deployment](#13-first-spa-deployment)
14. [Post-deploy checks](#14-post-deploy-checks)
15. [GitHub workflows and the OIDC identity](#15-github-workflows-and-the-oidc-identity)
16. [Re-running and day-to-day operation](#16-re-running-and-day-to-day-operation)

## 1. What gets deployed

Two subscription-scope templates, deployed in this order:

| Template | Parameter file | Creates |
|---|---|---|
| `infra/shared.bicep` | `infra/shared.bicepparam` | Resource group `rg-shared` (West US 2) with the Log Analytics workspace `log-shared`, network security group `nsg-shared` (TCP 80 and 443 from anywhere, TCP 3389 only from your admin prefix), virtual network `vnet-shared` with subnet `snet-hosting`, the static public IP `pip-shared` with a DNS label, the NIC `nic-vm-shared`, the Windows Server 2022 Datacenter: Azure Edition VM `vm-shared` (`Standard_B2s`, system-assigned identity), and the `bootstrap-host` Run Command on the VM |
| `infra/dmauth.bicep` | `infra/dmauth.bicepparam` | Resource group `rg-dmauth` with the Key Vault `kv-dmauth` (the RSA key `dataprotection` and the secrets `ConnectionStrings--DmAuth` and `ConnectionStrings--ApplicationInsights`), Application Insights `appi-dmauth` on `log-shared`, the GitHub OIDC identity `id-dmauth-api-github` with its federated credential `github-main`, two Key Vault role assignments for the VM's identity, and the `bootstrap-dmauth` Run Command on `vm-shared` (that Run Command lives in `rg-shared`) |

The two Run Commands configure the VM:

- `bootstrap-host` (`infra/scripts/bootstrap-host.ps1`) installs IIS, IIS URL Rewrite 2.1, the ASP.NET Core Hosting Bundle for .NET 10 and SQL Server 2025 Express as the named instance `.\SQLEXPRESS`, with Windows authentication only.
- `bootstrap-dmauth` (`infra/scripts/bootstrap-dmauth.ps1`) creates the app pools and IIS sites `DMAuthApi` (`C:\inetpub\dmauth\api`) and `DMAuthSpa` (`C:\inetpub\dmauth\spa`) with port-80 host-name bindings, sets the API's settings (step 8), redirects HTTP to HTTPS, writes the SPA's `web.config` from `infra/iis/dmauth-spa.web.config`, and creates the database `DMAuth` with a Windows login for the API's app pool.

The order of the whole move: prepare the parameters, deploy the shared host while the old environment still runs, delete the old `rg-dmauth` and purge its vault, deploy DM Auth, seed the signing key, add DNS and certificates, apply the migrations, deploy the API and the SPA, and check the result. DM Auth is offline from the teardown (step 6) until the checks in step 14 pass.

## 2. Prerequisites

On your machine:

- **Azure CLI** 2.53.0 or later, which deploys a `.bicepparam` file without `--template-file` ([Microsoft Learn: Deploy Bicep files with the Azure CLI](https://learn.microsoft.com/azure/azure-resource-manager/bicep/deploy-cli#parameters)). Check with `az version`, then sign in and select the subscription:

  ```powershell
  az login
  az account set --subscription <subscription-id>
  ```

- **Bicep CLI**, installed through the Azure CLI:

  ```powershell
  az bicep install
  az bicep version
  ```

- **A role on the subscription that can create role assignments**: Owner, or Contributor together with User Access Administrator. `infra/dmauth.bicep` assigns two roles to the VM's identity, step 9 assigns you a role on the vault, and step 6.2 purges a deleted vault.
- **PowerShell 7.1 or later**: step 9 PEM-encodes the signing key with `PemEncoding.Write`, as `eng/dev/setup.ps1` does.
- **.NET 10 SDK** and the **`dotnet-ef`** tool (`dotnet tool install -g dotnet-ef`), for steps 11 and 12.
- **Node.js 18 or later** with npm, for step 13.
- **A domain you control**, where you can create DNS A records for two host names (Gate 2 decision E4: two host names under your own domain).
- **An RDP client**, and your public IPv4 address for step 3.3.

## 3. Prepare the parameter values

Every template parameter without a default is supplied by one of the files or environment variables below. All other parameters keep the defaults in the templates.

### 3.1 `infra/shared.bicepparam`

| Parameter | Where it comes from | What to do |
|---|---|---|
| `adminUsername` | Literal `dmhostadmin` in `infra/shared.bicepparam` | The VM's local administrator, the account you sign in with over RDP. Change the literal if you want another name. |
| `publicIpDnsLabel` | Literal `dm-shared` in `infra/shared.bicepparam` | The DNS label of `pip-shared`; the VM answers at `<label>.westus2.cloudapp.azure.com` (the `publicIpFqdn` output). The label must be free in West US 2: if `Resolve-DnsName dm-shared.westus2.cloudapp.azure.com` answers with an address, someone else holds it, so change the literal before deploying. |
| `adminPassword` | Environment variable `SHARED_VM_ADMIN_PASSWORD`, read by `readEnvironmentVariable` | Set in step 3.3; never written to a file. |
| `adminSourceAddressPrefix` | Environment variable `SHARED_ADMIN_SOURCE_PREFIX`, read by `readEnvironmentVariable` | Set in step 3.3: the only source `nsg-shared` accepts RDP (TCP 3389) from. |

### 3.2 `infra/dmauth.bicepparam`

| Parameter | Where it comes from | What to do |
|---|---|---|
| `spaHostName` | Literal in `infra/dmauth.bicepparam`, the placeholder `auth.example.com` | Replace it with the SPA's real host name under your domain, for example `auth.<your-domain>`. |
| `apiHostName` | Literal in `infra/dmauth.bicepparam`, the placeholder `api.auth.example.com` | Replace it with the API's real host name under your domain, for example `api.auth.<your-domain>`. |

Replace both placeholders **before the first DM Auth deployment** (step 7): the bootstrap binds the IIS sites to these names, the API's issuer and audience become `https://<apiHostName>`, and CORS and `Client__BaseUrl` become `https://<spaHostName>`. The file holds no secret; commit the real host names through a pull request so the repository matches what is deployed. `jwtAudience` defaults to `https://<apiHostName>` and needs no value.

### 3.3 The operator's secret inputs

`infra/shared.bicepparam` reads the VM password and the RDP source prefix from environment variables when the Azure CLI compiles it, so set them in the same PowerShell session that runs step 4. Without them, compiling the parameter file fails with BCP427.

```powershell
$vmAdminPassword = Read-Host -AsSecureString -Prompt 'VM administrator password'
$env:SHARED_VM_ADMIN_PASSWORD = [System.Net.NetworkCredential]::new('', $vmAdminPassword).Password
$vmAdminPassword = $null
$env:SHARED_ADMIN_SOURCE_PREFIX = '<your-public-ipv4>/32'
```

`Read-Host -AsSecureString` reads the password without displaying it. Choose a password that meets Azure's requirements for Windows VM administrator passwords, keep it in a password manager (you need it for RDP), and use the same password every time you re-run the shared deployment. Step 4 clears the variable once the deployment finishes.

## 4. Deploy the shared host

Preview the changes, then deploy. The old environment in `rg-dmauth` keeps running during this step.

```powershell
az deployment sub what-if --name dm-shared --location westus2 --parameters infra/shared.bicepparam
```

On the first run the what-if lists the creation of `rg-shared` and its resources; on a re-run it should list only the changes you intend. Then:

```powershell
az deployment sub create --name dm-shared --location westus2 --parameters infra/shared.bicepparam
```

The deployment waits for `bootstrap-host` to finish (its timeout is 5400 seconds in `infra/modules/shared-vm.bicep`); a `[FAIL]` line from the script fails the deployment. When it returns, clear the password from the session:

```powershell
Remove-Item Env:SHARED_VM_ADMIN_PASSWORD
```

Read the outputs; you need `publicIpAddress` in step 10 and `publicIpFqdn` for RDP:

```powershell
az deployment sub show --name dm-shared --query properties.outputs
```

### 4.1 Check the host bootstrap

```powershell
az vm run-command show --resource-group rg-shared --vm-name vm-shared --name bootstrap-host --expand instanceView --query "instanceView.{state:executionState, exitCode:exitCode, output:output, error:error}"
```

A good run has exit code `0` and the lines `[OK] IIS`, `[OK] URL Rewrite`, `[OK] Hosting Bundle (<version>)` and `[OK] SQL Server Express (.\SQLEXPRESS)`. The `output` field holds only the last 4 KB of the script's output ([Microsoft Learn: managed Run Commands](https://learn.microsoft.com/azure/virtual-machines/windows/run-command-managed#using-run-commands)); the full transcript is on the VM at `C:\ProgramData\DMBootstrap\bootstrap-host.log`, next to the installer logs `urlrewrite-install.log` and `hosting-bundle-install.log`. Sign in over RDP with `mstsc /v:<publicIpFqdn>` as `adminUsername`, and read these files in an elevated PowerShell (Run as administrator): `bootstrap-host` grants access to `C:\ProgramData\DMBootstrap` and everything under it only to SYSTEM and Administrators, so a session that is not elevated can be denied access. Do not open the folder in Explorer and choose **Continue** when it says you do not have permission: Continue permanently grants your own account Full Control of the folder ([Microsoft Learn: KB 950934](https://learn.microsoft.com/troubleshoot/windows-server/windows-security/dont-have-permission-access-folder)), and the next `bootstrap-host` run then fails because the folder is no longer restricted (see below).

**If the output contains `REBOOT-REQUIRED`**, an installer asked for a restart. Restart the VM, then re-run the shared deployment: set `SHARED_VM_ADMIN_PASSWORD` again as in step 3.3 (same password), run the `create` command above again, and clear the variable afterwards. Steps that already completed report `already installed` and are skipped.

```powershell
az vm restart --resource-group rg-shared --name vm-shared
```

**If the first deployment fails at `[FAIL] SQL Server Express`**:

- A restart that IIS or the Hosting Bundle asked for (installer exit code 3010) can still be pending, and SQL Server setup may refuse to run until it happens. Restart the VM and re-run the shared deployment as above; the earlier steps are skipped.
- The switches the script passes to the web installer (`SQL2025-SSEI-Expr.exe /ACTION=Download /MEDIAPATH=... /MEDIATYPE=Core /QUIET`) are not confirmed by a Microsoft source. On the VM, in an elevated PowerShell, read `C:\ProgramData\DMBootstrap\bootstrap-host.log` and run `C:\ProgramData\DMBootstrap\downloads\SQL2025-SSEI-Expr.exe /?` to see the switches the installer accepts. A change to the script goes through a pull request, after which you re-run the shared deployment.

**If the deployment fails at `[FAIL] Startup: C:\ProgramData\DMBootstrap is not restricted to SYSTEM and Administrators`**, the script found the folder (or its `downloads` folder) already there with permissions it does not trust. The full line reads `[FAIL] Startup: <folder> is not restricted to SYSTEM and Administrators (<reasons>); remove the directory and re-run the script, which recreates it restricted`, where the reasons are one or more of `it is owned by <account>`, `it has no owner`, `it inherits permissions from its parent` and `it grants <rights> to <account>`. The run stops before it starts its transcript, so the line is only in the `output` above. The folder was created by something other than `bootstrap-host` (by hand, or by `bootstrap-dmauth` on a VM where `bootstrap-host` had not created it yet), so it inherits `C:\ProgramData`'s permissions; or its permissions were widened afterwards, for example through Explorer's Continue prompt. The script does not repair the folder, because an account that could write to it may have left files in it. On the VM, in an elevated PowerShell, delete the folder the line names, with everything in it, through .NET's `Directory.Delete`, which deletes a junction or symbolic link left inside the folder without recursing through it ([Microsoft Learn: Directory.Delete](https://learn.microsoft.com/dotnet/api/system.io.directory.delete)), for example:

```powershell
[System.IO.Directory]::Delete('C:\ProgramData\DMBootstrap', $true)
```

Then re-run the shared deployment as above, before any DM Auth deployment; `bootstrap-host` recreates the folder restricted.

## 5. Before the teardown: what the move loses

Read this before step 6. The fresh environment reuses the name `rg-dmauth`, so the old group must be deleted first, and nothing is carried over (discussion D8 and D10):

- **DM Auth is offline** from the deletion in step 6 until the checks in step 14 pass. `app-dmauth-api` and `dm-auth-web` stop answering at the deletion; the new sites answer at `https://<apiHostName>` and `https://<spaHostName>` only after steps 7 to 13.
- **No data is carried from the old database.** `db-dmauth` is deleted with its group and nothing is exported. Every user must re-register, and every OAuth client must be registered again (it gets a new client id and secret); each client application must then be pointed at the new issuer `https://<apiHostName>`.
- **Every existing access token, refresh token and session cookie stops working.** The new `kv-dmauth` holds a new JWT signing key (`Jwt--RsaPrivateKeyPem`, step 9) and a new Data Protection key (`dataprotection`), so tokens signed with the old key fail validation and cookies protected with the old key ring cannot be read. Refresh tokens lived in the old database and are gone with it.
- **Deleting `rg-dmauth` removes** `log-dmauth`, `appi-dmauth`, `sql-dmauth` with `db-dmauth`, `asp-dmauth-api`, `app-dmauth-api`, `kv-dmauth` (it becomes soft-deleted and is purged in step 6.2), `dm-auth-web` and `id-dmauth-api-github`. Check what the group holds today before deleting it:

  ```powershell
  az resource list --resource-group rg-dmauth --output table
  ```

- **The deployment workflows fail** from the deletion on (step 15).

Continue only when all of this is acceptable.

## 6. Tear down the old rg-dmauth

### 6.1 Delete the group

The command asks for confirmation; answer `y` only after step 5.

```powershell
az group delete --name rg-dmauth
```

### 6.2 Purge the old vault

Deleting the group soft-deletes `kv-dmauth` (soft delete on, 90-day retention, no purge protection, per `az keyvault show` on 2026-12-10). A soft-deleted vault keeps its name reserved for the whole retention period, so `infra/dmauth.bicep` cannot create `kv-dmauth` again until it is purged ([Microsoft Learn: Key Vault soft-delete overview](https://learn.microsoft.com/azure/key-vault/general/soft-delete-overview#soft-delete-behavior)).

**The purge is irreversible.** It permanently destroys the old vault's keys and secrets, including the old JWT signing key, the old Data Protection key and the old connection strings; nothing can recover them afterwards. That is consistent with the empty start in step 5.

Confirm the deleted vault is listed, purge it, and confirm the list is empty:

```powershell
az keyvault list-deleted --resource-type vault --query "[?name=='kv-dmauth'].name"
az keyvault purge --name kv-dmauth --location westus2
az keyvault list-deleted --resource-type vault --query "[?name=='kv-dmauth'].name"
```

## 7. Deploy DM Auth

Make sure the host names in `infra/dmauth.bicepparam` are the real ones (step 3.2). Preview, then deploy:

```powershell
az deployment sub what-if --name dm-auth --location westus2 --parameters infra/dmauth.bicepparam
```

```powershell
az deployment sub create --name dm-auth --location westus2 --parameters infra/dmauth.bicepparam
```

The outputs are `resourceGroupName`, `keyVaultName`, `keyVaultUri`, `dataProtectionKeyId` and `githubIdentityClientId`:

```powershell
az deployment sub show --name dm-auth --query properties.outputs
```

### 7.1 Check the DM Auth bootstrap

```powershell
az vm run-command show --resource-group rg-shared --vm-name vm-shared --name bootstrap-dmauth --expand instanceView --query "instanceView.{state:executionState, exitCode:exitCode, output:output, error:error}"
```

A good run has exit code `0` and an `[OK]` line for each of `log`, `prerequisites`, `parameters`, `app pools`, `API environment variables`, `sites`, `API HTTP to HTTPS redirect`, `SPA web.config`, `database` and `bootstrap-dmauth`. The full transcript is on the VM at `C:\ProgramData\DMBootstrap\bootstrap-dmauth.log`; read it in an elevated PowerShell, as in step 4.1. `[FAIL] prerequisites: ...` means the host bootstrap did not finish: go back to step 4.1.

## 8. The API's settings

The API reads its secrets from `kv-dmauth` through the VM's system-assigned identity, which `infra/dmauth.bicep` grants `Key Vault Secrets User` on the vault and `Key Vault Crypto Service Encryption User` on the `dataprotection` key. Its non-secret settings are environment variables that live on the `DMAuthApi` app pool, in the pool's `environmentVariables` collection in `applicationHost.config`. They are set by `bootstrap-dmauth` on every DM Auth deployment, so an API deployment that replaces the site's `web.config` never removes them:

| Variable | Value |
|---|---|
| `ConnectionStrings__KeyVault` | The `keyVaultUri` output |
| `KeyVault__DataProtectionKeyId` | The `dataProtectionKeyId` output, `https://kv-dmauth.vault.azure.net/keys/dataprotection` |
| `Jwt__Issuer` | `https://<apiHostName>` |
| `Jwt__Audience` | `jwtAudience`, by default `https://<apiHostName>` |
| `Cors__AllowedOrigins__0` | `https://<spaHostName>` |
| `Client__BaseUrl` | `https://<spaHostName>` |

`OAuth:ClientIdPrefix` is not set on the pool: `src/DMAuth.Web/appsettings.json` supplies `dmauth_`. The vault supplies `Jwt:RsaPrivateKeyPem` (step 9), `ConnectionStrings:DmAuth` (`Server=.\SQLEXPRESS;Database=DMAuth;Trusted_Connection=True;TrustServerCertificate=True`, Windows authentication as `IIS APPPOOL\DMAuthApi`) and `ConnectionStrings:ApplicationInsights`.

To read the variables on the VM:

```powershell
& "$env:windir\System32\inetsrv\appcmd.exe" list apppool DMAuthApi /config
```

**`bootstrap-dmauth` removes every environment variable on the `DMAuthApi` pool other than these six, on every run** (`infra/scripts/bootstrap-dmauth.ps1`, step `API environment variables`). A variable you add by hand, for example `ASPNETCORE_ENVIRONMENT`, is removed by the next DM Auth deployment. A setting that must stay belongs in the script, through a pull request.

## 9. Seed the JWT signing key

`infra/dmauth.bicep` creates the secrets `ConnectionStrings--DmAuth` and `ConnectionStrings--ApplicationInsights`. The only secret you seed is `Jwt--RsaPrivateKeyPem`, the API's JWT signing key.

### 9.1 Grant yourself access to the vault

The vault uses Azure RBAC, so you need `Key Vault Secrets Officer` on it to write a secret:

```powershell
$vaultId = az keyvault show --name kv-dmauth --query id --output tsv
$operatorId = az ad signed-in-user show --query id --output tsv
az role assignment create --assignee-object-id $operatorId --assignee-principal-type User --role "Key Vault Secrets Officer" --scope $vaultId
```

A new role assignment can take a few minutes to take effect; if the next step answers `Forbidden`, wait and run it again.

### 9.2 Generate the key and store it

The key is generated as `eng/dev/setup.ps1` generates it: a 2048-bit RSA key, PEM-encoded as `RSA PRIVATE KEY` with `PemEncoding.Write` over `ExportRSAPrivateKey()`, never written to the console. It reaches the vault from a temporary file that is deleted afterwards, and `--output none` keeps the CLI from printing the stored secret:

```powershell
$keyFile = Join-Path ([System.IO.Path]::GetTempPath()) ([System.IO.Path]::GetRandomFileName())
$rsa = [System.Security.Cryptography.RSA]::Create(2048)
try {
    $privateKeyPem = [string]::new([System.Security.Cryptography.PemEncoding]::Write('RSA PRIVATE KEY', $rsa.ExportRSAPrivateKey()))
}
finally {
    $rsa.Dispose()
}
[System.IO.File]::WriteAllText($keyFile, $privateKeyPem)
$privateKeyPem = $null
try {
    az keyvault secret set --vault-name kv-dmauth --name Jwt--RsaPrivateKeyPem --file $keyFile --encoding utf-8 --output none
}
finally {
    Remove-Item -LiteralPath $keyFile -Force
}
```

Check that the secret exists without reading its value:

```powershell
az keyvault secret list --vault-name kv-dmauth --query "[].name"
```

The list shows `ConnectionStrings--ApplicationInsights`, `ConnectionStrings--DmAuth` and `Jwt--RsaPrivateKeyPem`. You can remove your own `Key Vault Secrets Officer` assignment afterwards with `az role assignment delete`, using the same assignee, role and scope.

## 10. DNS and certificates

### 10.1 DNS

At your DNS provider, create two A records, one per host name, each pointing at the `publicIpAddress` output of step 4:

| Type | Name | Value |
|---|---|---|
| A | `<spaHostName>` | `<publicIpAddress>` |
| A | `<apiHostName>` | `<publicIpAddress>` |

Both records must resolve before the certificate step: `Resolve-DnsName <spaHostName>` and `Resolve-DnsName <apiHostName>` must each answer with the VM's public IP address. Let's Encrypt reaches the sites by these names.

### 10.2 Certificates with win-acme

Both sites are served over HTTPS on port 443 by SNI on the one public IP, with Let's Encrypt certificates obtained by [win-acme](https://www.win-acme.com/) (Gate 2 decision E4). Run this on the VM over RDP, in an elevated PowerShell.

1. Download the latest x64 release of win-acme from [win-acme's releases](https://github.com/win-acme/win-acme/releases) and extract it to `C:\Tools\win-acme`.
2. Find the IIS site ids: `& "$env:windir\System32\inetsrv\appcmd.exe" list site` prints lines such as `SITE "DMAuthSpa" (id:<n>,bindings:http/*:80:<spaHostName>,state:Started)`.
3. Request and install a certificate for each site:

   ```powershell
   C:\Tools\win-acme\wacs.exe --source iis --siteid <DMAuthSpa id> --host <spaHostName> --installation iis --accepttos --emailaddress <your-email>
   C:\Tools\win-acme\wacs.exe --source iis --siteid <DMAuthApi id> --host <apiHostName> --installation iis --accepttos --emailaddress <your-email>
   ```

   The arguments are those of win-acme's [command-line reference](https://www.win-acme.com/reference/cli); check them against `wacs.exe --help` for the version you downloaded.

What happens:

- Let's Encrypt validates each host name with the HTTP-01 challenge: it requests `http://<host>/.well-known/acme-challenge/<token>` on port 80, which `nsg-shared` allows. Both sites' HTTP to HTTPS redirect exempts paths under `/.well-known/acme-challenge/` (in `DMAuthSpa`'s `web.config` and in the `<location path="DMAuthApi">` section of `applicationHost.config`), so a challenge is never redirected.
- The IIS installation step binds the certificate on port 443 with the host name and SNI: `https/*:443:<spaHostName>` on `DMAuthSpa` and `https/*:443:<apiHostName>` on `DMAuthApi`. Run `appcmd.exe list site` again to see both bindings.
- win-acme creates a scheduled task that renews the certificates before they expire and updates the bindings. Renewal also uses port 80, so keep it open.
- `bootstrap-dmauth` never creates or removes an `https` binding, so a later DM Auth deployment leaves these bindings in place.

## 11. Apply the database migrations

The bootstrap creates the empty database `DMAuth`; the schema comes from the EF Core migrations. The API's login `IIS APPPOOL\DMAuthApi` is only in `db_datareader` and `db_datawriter`, so it cannot create tables, and the API does not migrate at startup.

On your machine, generate an idempotent script (the `artifacts/` folder is ignored by git):

```powershell
New-Item -ItemType Directory -Force -Path artifacts | Out-Null
dotnet ef migrations script --idempotent --project src/DMAuth.Infrastructure --startup-project src/DMAuth.Web --output artifacts/dmauth-migrations.sql
```

Copy `artifacts/dmauth-migrations.sql` to the VM over RDP (clipboard or drive redirection), for example to `C:\Deploy\dmauth-migrations.sql`. On the VM, open Windows PowerShell **as Administrator**: SQL Server Express was installed with `BUILTIN\Administrators` as a sysadmin, and that group only counts in an elevated session. Apply the script through Windows authentication against `.\SQLEXPRESS`, database `DMAuth`:

```powershell
Install-Module SqlServer -Scope CurrentUser -Force -AllowClobber
Invoke-Sqlcmd -ServerInstance '.\SQLEXPRESS' -Database 'DMAuth' -InputFile 'C:\Deploy\dmauth-migrations.sql' -TrustServerCertificate
```

`Invoke-Sqlcmd` without `-Username` signs in with Windows authentication. If PowerShellGet asks to install the NuGet provider first, answer yes. Port 1433 stays closed: the script runs on the VM against the local instance, and `nsg-shared` has no rule for it. Because the script is idempotent, running it again applies only the migrations not yet recorded in `__EFMigrationsHistory`. Apply it before the API's first start: the Data Protection key ring is stored in this database.

## 12. First API deployment

The CI/CD session replaces this manual step with a workflow. Until then, on your machine:

```powershell
dotnet publish src/DMAuth.Web/DMAuth.Web.csproj -c Release -o artifacts/api
Compress-Archive -Path artifacts/api/* -DestinationPath artifacts/dmauth-api.zip -Force
```

Copy `artifacts/dmauth-api.zip` to `C:\Deploy` on the VM. On the VM, in an elevated PowerShell, take the site offline by stopping its app pool, copy the files to `C:\inetpub\dmauth\api`, and start the pool again:

```powershell
& "$env:windir\System32\inetsrv\appcmd.exe" stop apppool /apppool.name:DMAuthApi
Expand-Archive -Path C:\Deploy\dmauth-api.zip -DestinationPath C:\Deploy\api -Force
robocopy C:\Deploy\api C:\inetpub\dmauth\api /E
& "$env:windir\System32\inetsrv\appcmd.exe" start apppool /apppool.name:DMAuthApi
```

robocopy exit codes below 8 mean success. Instead of stopping the pool you can place an `app_offline.htm` in `C:\inetpub\dmauth\api` for the duration of the copy and delete it afterwards. The published `web.config` replaces the site's; the API's settings (step 8) and its HTTP to HTTPS redirect live in `applicationHost.config`, so neither is lost.

## 13. First SPA deployment

The CI/CD session replaces this step too. The SPA calls the API at the origin baked in at build time from `VITE_API_BASE_URL` (`src/DMAuth.Client/src/api/client.ts`), so set it to the API's HTTPS origin before building, on your machine:

```powershell
$env:VITE_API_BASE_URL = 'https://<apiHostName>'
npm ci --legacy-peer-deps --prefix src/DMAuth.Client
npm --prefix src/DMAuth.Client run build
Remove-Item Env:VITE_API_BASE_URL
Compress-Archive -Path src/DMAuth.Client/dist/* -DestinationPath artifacts/dmauth-spa.zip -Force
```

Copy `artifacts/dmauth-spa.zip` to `C:\Deploy` on the VM. On the VM, copy the build into `C:\inetpub\dmauth\spa` without deleting anything already there:

```powershell
Expand-Archive -Path C:\Deploy\dmauth-spa.zip -DestinationPath C:\Deploy\spa -Force
robocopy C:\Deploy\spa C:\inetpub\dmauth\spa /E /XF web.config
```

Do not mirror the folder (`/MIR`) or empty it first: `C:\inetpub\dmauth\spa\web.config` is written by the bootstrap and carries the security headers, the SPA fallback and the HTTP to HTTPS redirect, and the build produces no `web.config` of its own. `/XF web.config` keeps any copy in the build from overwriting it. Files left over from an earlier build are harmless.

## 14. Post-deploy checks

### 14.1 Discovery

```powershell
Invoke-RestMethod -Uri 'https://<apiHostName>/.well-known/openid-configuration' | Select-Object issuer, authorization_endpoint, token_endpoint, jwks_uri
```

The `issuer` must be exactly `https://<apiHostName>`, the value of `Jwt__Issuer`. The endpoints must all be under `https://<apiHostName>`.

### 14.2 Security headers

```powershell
curl.exe -I https://<spaHostName>/
```

The response must carry these headers, from `infra/iis/dmauth-spa.web.config`:

- `Content-Security-Policy`, whose `connect-src` is `'self' https://<apiHostName>`
- `X-Frame-Options: DENY`
- `X-Content-Type-Options: nosniff`
- `Referrer-Policy: strict-origin-when-cross-origin`

Two more checks on the same site: `curl.exe -I http://<spaHostName>/` answers `301` with `Location: https://<spaHostName>/`, and `curl.exe -I https://<spaHostName>/login` answers `200` through the SPA fallback.

### 14.3 Register and sign in

Open `https://<spaHostName>/register`, register a user, then sign in at `https://<spaHostName>/login` and reach the dashboard. This exercises the database, the signing key and the Data Protection key together.

If it fails:

- **The API returns HTTP 500.30** ("ASP.NET Core app failed to start") when it cannot start: the VM's identity lacks `Key Vault Secrets User` on the vault, `Jwt--RsaPrivateKeyPem` is missing (step 9), or `ConnectionStrings__KeyVault` is wrong. The API's own log entries go to the console and to Application Insights `appi-dmauth`, and an unreadable vault can keep them from `appi-dmauth`, whose connection string is itself the vault secret `ConnectionStrings--ApplicationInsights`. The startup exception is recorded instead by IIS's ASP.NET Core Module: on the VM, Event Viewer, Windows Logs, Application, source `IIS AspNetCore Module V2`. Check `C:\ProgramData\DMBootstrap\bootstrap-dmauth.log` (on the VM, in an elevated PowerShell) and step 7.1 for a failed bootstrap, and `az role assignment list --scope $vaultId --output table` for the role.
- **The API starts, but sign-in returns HTTP 500**: the VM's identity lacks `Key Vault Crypto Service Encryption User` on the `dataprotection` key, so the API cannot wrap or unwrap its Data Protection keys. This does not stop the API starting: ASP.NET Core logs the key-ring failure at startup and carries on, so discovery (14.1) still answers. The API logs it to Application Insights `appi-dmauth`, not to the Windows event log. To see it, recycle the pool on the VM with `& "$env:windir\System32\inetsrv\appcmd.exe" recycle apppool /apppool.name:DMAuthApi`, request the discovery URL once so the API starts again, then in the Azure portal open `appi-dmauth`, Logs, and run `exceptions | where timestamp > ago(30m) | order by timestamp desc` (entries can take a few minutes to arrive). The startup entry reads "An error occurred while reading the key ring." and its exception is a Key Vault `403 Forbidden` for the `dataprotection` key; each failed sign-in adds an "Unhandled exception on ..." entry with the same 403. Re-run step 7 to restore the role assignment.
- **Errors naming missing tables**: the migrations were not applied (step 11).

When all three checks pass, register the OAuth clients again (step 5) and point their applications at `https://<apiHostName>`.

## 15. GitHub workflows and the OIDC identity

- After the teardown in step 6, the existing `.github/workflows/main_app-dmauth-api.yml` (which deploys to App Service `app-dmauth-api`) and the Static Web Apps workflow `.github/workflows/azure-static-web-apps-purple-island-0b65ca11e.yml` (which deploys to `dm-auth-web`) fail on every run, because their targets no longer exist. They keep failing until the CI/CD session retires them and adds workflows that deploy to IIS.
- `infra/dmauth.bicep` creates a new `id-dmauth-api-github` with the federated credential `github-main` for `repo:dmarquez-dev/dm-auth:ref:refs/heads/main`, and gives it no role. The new identity has a new client id, the `githubIdentityClientId` output of step 7. Pointing GitHub's OIDC secrets at it, and granting it the roles a deployment needs, belong to the CI/CD session; this runbook changes neither.

## 16. Re-running and day-to-day operation

- **Re-running the shared deployment** is safe: `bootstrap-host` skips every step whose outcome already holds. Set both environment variables first (step 3.3), with the same password, and clear the password afterwards.
- **Re-running the DM Auth deployment** rewrites the SPA's `web.config`, resets the six API variables, and removes any other variable on the `DMAuthApi` pool (step 8). It creates no duplicate pool, site, binding, login or user.
- **Changing a host name**: edit `infra/dmauth.bicepparam`, add the DNS record, and re-run the DM Auth deployment. The bootstrap adds the new port-80 binding and keeps the old one: it never removes a binding, which is also why win-acme's 443 bindings survive a redeploy. Remove stale bindings by hand on the VM, for example:

  ```powershell
  & "$env:windir\System32\inetsrv\appcmd.exe" set site /site.name:DMAuthApi "/-bindings.[protocol='http',bindingInformation='*:80:<old-apiHostName>']"
  ```

  Then run win-acme for the new name (step 10.2), remove the old `https` binding the same way, and, for a new API host name, rebuild and redeploy the SPA with the new `VITE_API_BASE_URL` (step 13). A new API host name is a new issuer: existing tokens stop validating and client applications must be updated.
- **Patching**: Windows updates install automatically (`patchMode: 'AutomaticByOS'` in `infra/modules/shared-vm.bicep`). SQL Server updates, the Hosting Bundle and win-acme are yours to keep current.
- **Backups**: nothing backs up the `DMAuth` database for you. Schedule `BACKUP DATABASE [DMAuth]` on the VM (for example with Task Scheduler and `Invoke-Sqlcmd`) and copy the backups off the VM.
