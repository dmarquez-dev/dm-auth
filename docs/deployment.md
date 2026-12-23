# Deploying DM Auth to Azure

This runbook builds DM Auth's production environment from the Bicep under [`infra/`](../infra/) and replaces the hand-built App Service environment in the old `rg-dmauth`. The hosting decision, its prices and its alternatives are recorded in [ADR-011](architecture-decisions.md), and the deploy mechanism of the GitHub Actions workflow `CI/CD` in [ADR-012](architecture-decisions.md).

Run every step in order. Unless a step says it runs on the VM, run it in `pwsh` (PowerShell 7.1 or later, step 2) on your own machine, from the repository root, signed in to Azure. Placeholders are written in angle brackets: `<spaHostName>` and `<apiHostName>` are the two host names committed in `infra/dmauth.bicepparam` (step 3.2), `auth.dmauth.dev` and `api.auth.dmauth.dev`, and `<subscription-id>` is the subscription you deploy to. Never paste a password, private key or real IP address into a file in this repository: it is public.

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
12. [Deploy the API with the CI/CD workflow](#12-deploy-the-api-with-the-cicd-workflow)
13. [Deploy the SPA with the CI/CD workflow](#13-deploy-the-spa-with-the-cicd-workflow)
14. [Post-deploy checks](#14-post-deploy-checks)
15. [GitHub setup for the CI/CD workflow](#15-github-setup-for-the-cicd-workflow)
16. [Re-running and day-to-day operation](#16-re-running-and-day-to-day-operation)

## 1. What gets deployed

Three subscription-scope templates, deployed in this order:

| Template | Parameter file | Creates |
|---|---|---|
| `infra/shared-vault.bicep` | None: every parameter has a default | Resource group `rg-shared` (West US 2) with the Key Vault `kv-dm-shared` (Azure RBAC, `enabledForTemplateDeployment`, soft delete with 90-day retention), which holds the VM administrator password as the secret `vm-admin-password`. The template creates no secret and no role assignment: you seed the secret and grant yourself access (step 3.3) |
| `infra/shared.bicep` | `infra/shared.bicepparam` | In `rg-shared`: the Log Analytics workspace `log-shared`, network security group `nsg-shared` (TCP 80 and 443 from anywhere, TCP 3389 only from your admin prefix), virtual network `vnet-shared` with subnet `snet-hosting`, the static public IP `pip-shared` with a DNS label, the NIC `nic-vm-shared`, the Windows Server 2022 Datacenter: Azure Edition VM `vm-shared` (`Standard_B2s`, system-assigned identity), and the `bootstrap-host` Run Command on the VM |
| `infra/dmauth.bicep` | `infra/dmauth.bicepparam` | Resource group `rg-dmauth` with the Key Vault `kv-dmauth` (the RSA key `dataprotection` and the secrets `ConnectionStrings--DmAuth` and `ConnectionStrings--ApplicationInsights`), Application Insights `appi-dmauth` on `log-shared`, the GitHub OIDC identity `id-dmauth-api-github` with its federated credential `github-main` for the subject `repo:dmarquez-dev/dm-auth:environment:production`, the private staging storage account `stdmauthdeploy` with the container `deploy-packages`, two Key Vault role assignments and a blob read grant for the VM's identity, a blob write grant for the GitHub identity, the custom role `DM Auth VM Run Command Operator` and its assignment to the GitHub identity on `vm-shared` (the role and that assignment live in `rg-shared`), and the `bootstrap-dmauth` Run Command on `vm-shared` (that Run Command lives in `rg-shared`) |

The Run Commands configure the VM and deploy to it:

- `bootstrap-host` (`infra/scripts/bootstrap-host.ps1`) installs IIS; stops IIS's `Default Web Site` and keeps it from starting; removes the `Server` header from every IIS response; enables UAC Admin Approval Mode for the built-in Administrator; then installs IIS URL Rewrite 2.1, the ASP.NET Core Hosting Bundle for .NET 10 and SQL Server 2025 Express as the named instance `.\SQLEXPRESS`, with Windows authentication only.
- `bootstrap-dmauth` (`infra/scripts/bootstrap-dmauth.ps1`) creates the app pools and IIS sites `DMAuthApi` (`C:\inetpub\dmauth\api`) and `DMAuthSpa` (`C:\inetpub\dmauth\spa`) with port-80 host-name bindings, sets the API's settings (step 8), redirects HTTP to HTTPS, writes the SPA's `web.config` from `infra/iis/dmauth-spa.web.config`, and creates the database `DMAuth` with a Windows login for the API's app pool.
- `deploy-dmauth-api` and `deploy-dmauth-spa` (`infra/scripts/deploy-dmauth.ps1`) are not in the Bicep: the deploy jobs `Deploy the API to vm-shared` and `Deploy the SPA to vm-shared` of the `CI/CD` workflow create and update them on `vm-shared` on every deploy (steps 12 and 13).

The order of the whole move: prepare the parameters and the shared vault, deploy the shared host while the old environment still runs, delete the old `rg-dmauth` and purge its vault, deploy DM Auth, seed the signing key, add DNS and certificates, apply the migrations, set up GitHub (step 15), deploy the API and the SPA through the `CI/CD` workflow, and check the result. DM Auth is offline from the teardown (step 6) until the checks in step 14 pass.

## 2. Prerequisites

**Run every local step in `pwsh`**, PowerShell 7.1 or later: start it with `pwsh`, not Windows PowerShell (`powershell`) and not `cmd`. Check with `$PSVersionTable.PSVersion`. Step 9 PEM-encodes the signing key with `PemEncoding.Write` ([Microsoft Learn: PemEncoding Class](https://learn.microsoft.com/dotnet/api/system.security.cryptography.pemencoding)), as `eng/dev/setup.ps1` does; Windows PowerShell 5.1 runs on .NET Framework and cannot find that type, and PowerShell 7.1 is the first release built on .NET 5.0 ([Microsoft Learn: Differences between Windows PowerShell 5.1 and PowerShell 7.x](https://learn.microsoft.com/powershell/scripting/whats-new/differences-from-windows-powershell#net-framework-vs-net-core)). Step 9's block refuses to run in an older PowerShell.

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

- **A role on the subscription that can create role assignments**: Owner, or Contributor together with User Access Administrator. `infra/dmauth.bicep` creates a custom role and assigns roles to the VM's identity and to the GitHub identity, steps 3.3 and 9 assign you roles on the vaults, step 6.2 purges a deleted vault, and the shared deployment reads the VM password from `kv-dm-shared` through `Microsoft.KeyVault/vaults/deploy/action`, which Owner and Contributor include (step 3.3).
- **.NET 10 SDK** and the **`dotnet-ef`** tool, for step 11. You do not install `dotnet-ef` globally: the repository pins it, version 10.0.15, in the local tool manifest `.config/dotnet-tools.json`, and `dotnet tool restore` run from the repository root restores it (step 11). Once that manifest exists, `dotnet ef` fails with `Run "dotnet tool restore" to make the "dotnet-ef" command available.` until the tool is restored, even when a global `dotnet-ef` is installed.
- **GitHub CLI** (`gh`), signed in (`gh auth login`) as an account with admin access to the repository, for step 15. The API and the SPA are built by the `CI/CD` workflow, not on your machine.
- **A domain you control**, where you can create DNS A records for two host names (Gate 2 decision E4: two host names under your own domain).
- **An RDP client**, and your public IPv4 address for step 3.3.

## 3. Prepare the parameter values

Every template parameter without a default is supplied by one of the files, the vault or the environment variables below. All other parameters keep the defaults in the templates.

### 3.1 `infra/shared.bicepparam`

| Parameter | Where it comes from | What to do |
|---|---|---|
| `adminUsername` | Literal `dmhostadmin` in `infra/shared.bicepparam` | The VM's local administrator, the account you sign in with over RDP. Change the literal if you want another name. |
| `publicIpDnsLabel` | Literal `dm-shared` in `infra/shared.bicepparam` | The DNS label of `pip-shared`; the VM answers at `<label>.westus2.cloudapp.azure.com` (the `publicIpFqdn` output). The label must be free in West US 2: if `Resolve-DnsName dm-shared.westus2.cloudapp.azure.com` answers with an address, someone else holds it, so change the literal before deploying. |
| `adminPassword` | The secret `vm-admin-password` in `kv-dm-shared` (resource group `rg-shared`), read by `az.getSecret`, in the subscription the environment variable `SHARED_SUBSCRIPTION_ID` names | Seed the secret once (step 3.3; for a VM deployed before the vault existed, step 4.2). `az.getSecret` compiles to a Key Vault reference that Resource Manager resolves during the deployment, so the password is never in a file, on a command line or in an environment variable ([Microsoft Learn: Use Azure Key Vault to pass a secret as a parameter during Bicep deployment](https://learn.microsoft.com/azure/azure-resource-manager/bicep/key-vault-parameter#retrieve-secrets-in-a-parameters-file)). |
| `adminSourceAddressPrefix` | Environment variable `SHARED_ADMIN_SOURCE_PREFIX`, read by `readEnvironmentVariable` | Set in step 3.3: the only source `nsg-shared` accepts RDP (TCP 3389) from. |

`SHARED_SUBSCRIPTION_ID` and `SHARED_ADMIN_SOURCE_PREFIX` must both be set when the Azure CLI compiles `infra/shared.bicepparam`, that is in the PowerShell session that runs step 4. Without them, compiling the parameter file fails with BCP427.

### 3.2 `infra/dmauth.bicepparam`

| Parameter | Where it comes from | What to do |
|---|---|---|
| `spaHostName` | Literal `auth.dmauth.dev`, committed in `infra/dmauth.bicepparam` | Nothing: the SPA's production host name is in the file. |
| `apiHostName` | Literal `api.auth.dmauth.dev`, committed in `infra/dmauth.bicepparam` | Nothing: the API's production host name is in the file. Keep it on one line of the form `param apiHostName = '<host>'`: the job `Package the SPA` of the `CI/CD` workflow reads that line (step 13). |

Both host names are committed in `infra/dmauth.bicepparam`, so step 7 deploys the file as it is. The bootstrap binds the IIS sites to these names, the API's issuer and audience become `https://<apiHostName>`, and CORS and `Client__BaseUrl` become `https://<spaHostName>`. The file holds no secret; a change to a host name goes through a pull request (step 16). `jwtAudience` defaults to `https://<apiHostName>` and needs no value.

### 3.3 The shared vault and the operator's inputs

`kv-dm-shared` must exist and hold `vm-admin-password` before the first shared deployment, because the reference in `infra/shared.bicepparam` is resolved when that deployment runs. On a subscription where `vm-shared` does not exist yet, create the vault and seed a new password now, in this order. For a VM that was deployed before the vault existed, follow step 4.2 instead.

1. Deploy the vault. This needs management rights on `rg-shared`, which your role from step 2 gives:

   ```powershell
   az deployment sub create --name dm-shared-vault --location westus2 --template-file infra/shared-vault.bicep
   ```

2. Grant yourself `Key Vault Secrets Officer` on the vault, the data-plane role that can write a secret ([Microsoft Learn: Use Azure Key Vault to pass a secret as a parameter during Bicep deployment](https://learn.microsoft.com/azure/azure-resource-manager/bicep/key-vault-parameter#understand-the-permission-boundaries)):

   ```powershell
   $sharedVaultId = az keyvault show --name kv-dm-shared --query id --output tsv
   $operatorId = az ad signed-in-user show --query id --output tsv
   az role assignment create --assignee-object-id $operatorId --assignee-principal-type User --role "Key Vault Secrets Officer" --scope $sharedVaultId
   ```

   A new role assignment can take up to 10 minutes to take effect ([Microsoft Learn: Troubleshoot Azure RBAC](https://learn.microsoft.com/azure/role-based-access-control/troubleshooting#azure-role-assignments)); if the next step answers `Forbidden`, wait and run it again.

3. Seed `vm-admin-password` with a new password. The block reads it without displaying it and hands it to the vault through a temporary file that it deletes afterwards, never on a command line; `--output none` keeps the CLI from printing the stored secret:

   ```powershell
   & {
       $ErrorActionPreference = 'Stop'
       $securePassword = Read-Host -AsSecureString -Prompt 'VM administrator password'
       $plainPassword = [System.Net.NetworkCredential]::new('', $securePassword).Password
       if ([string]::IsNullOrEmpty($plainPassword)) {
           throw 'No password was entered; nothing was stored.'
       }

       $passwordFile = Join-Path ([System.IO.Path]::GetTempPath()) ([System.IO.Path]::GetRandomFileName())
       try {
           [System.IO.File]::WriteAllText($passwordFile, $plainPassword)
           $plainPassword = $null
           az keyvault secret set --vault-name kv-dm-shared --name vm-admin-password --file $passwordFile --encoding utf-8 --output none
           if ($LASTEXITCODE -ne 0) {
               throw "az keyvault secret set exited with code $LASTEXITCODE."
           }
       }
       finally {
           if (Test-Path -LiteralPath $passwordFile) {
               Remove-Item -LiteralPath $passwordFile -Force
           }
       }
   }
   ```

   Choose a password that meets Azure's requirements for Windows VM administrator passwords and keep it in a password manager: you need it for RDP. Check that the secret exists without reading its value with `az keyvault secret list --vault-name kv-dm-shared --query "[].name"`.

4. Set the two environment variables `infra/shared.bicepparam` reads, in the session that runs step 4. Read your public IPv4 address first:

   ```powershell
   $env:SHARED_SUBSCRIPTION_ID = az account show --query id --output tsv
   curl.exe -4 https://ifconfig.me
   $env:SHARED_ADMIN_SOURCE_PREFIX = '<your-public-ipv4>/32'
   ```

   `-4` makes `curl.exe` connect over IPv4. On a dual-stack connection `https://ifconfig.me` can otherwise answer with your IPv6 address, while `pip-shared` is IPv4 only (`publicIPAddressVersion: 'IPv4'` in `infra/modules/shared-network.bicep`): RDP reaches the VM over IPv4, so an IPv6 prefix deploys without error and blocks every RDP attempt. When your home address changes, set `SHARED_ADMIN_SOURCE_PREFIX` to the new address with `/32` and re-run the shared deployment (step 4): until then `nsg-shared` refuses RDP from the new address.

The shared deployment reads `vm-admin-password` through the Azure RBAC action `Microsoft.KeyVault/vaults/deploy/action` on the vault, which Owner and Contributor include; `Key Vault Secrets User` alone does not authorize it ([Microsoft Learn: Use Azure Key Vault to pass a secret as a parameter during Bicep deployment](https://learn.microsoft.com/azure/azure-resource-manager/bicep/key-vault-parameter#grant-access-to-the-secrets)). The role from step 2 includes it.

## 4. Deploy the shared host

Preview the changes, then deploy, in the session where step 3.3 set `SHARED_SUBSCRIPTION_ID` and `SHARED_ADMIN_SOURCE_PREFIX`. The old environment in `rg-dmauth` keeps running during this step.

```powershell
az deployment sub what-if --name dm-shared --location westus2 --parameters infra/shared.bicepparam
```

On the first run the what-if lists the creation of the resources in `rg-shared`; on a re-run it should list only the changes you intend. Then:

```powershell
az deployment sub create --name dm-shared --location westus2 --parameters infra/shared.bicepparam
```

The deployment waits for `bootstrap-host` to finish (its timeout is 5400 seconds in `infra/modules/shared-vm.bicep`); a `[FAIL]` line from the script fails the deployment.

Read the outputs; you need `publicIpAddress` in step 10 and `publicIpFqdn` for RDP:

```powershell
az deployment sub show --name dm-shared --query properties.outputs
```

### 4.1 Check the host bootstrap

```powershell
az vm run-command show --resource-group rg-shared --vm-name vm-shared --name bootstrap-host --instance-view --query "instanceView.{state:executionState, exitCode:exitCode, output:output, error:error}"
```

The `output` field holds only the last 4 KB of the script's output ([Microsoft Learn: managed Run Commands](https://learn.microsoft.com/azure/virtual-machines/windows/run-command-managed#using-run-commands)), and `bootstrap-host` writes nothing there but one `[OK]` or `[FAIL]` line per step, so that tail holds every step's result. A good run has exit code `0` and these seven lines, in this order:

1. `[OK] IIS`
2. `[OK] Default Web Site`
3. `[OK] Server header`
4. `[OK] Admin Approval Mode`
5. `[OK] URL Rewrite`
6. `[OK] Hosting Bundle (<version>)`
7. `[OK] SQL Server Express (.\SQLEXPRESS)`

A line can carry a detail in parentheses, such as `(already installed)` for a step a re-run skips or `(absent)` when IIS has no `Default Web Site`. `REBOOT-REQUIRED` follows the last line when an installer asked for a restart. A failed step writes one `[FAIL] <step>: <reason>` line instead, naming one of these steps or `Startup`, and the run exits 1.

Installer output never reaches the `output` field: each installer's standard output and standard error go to `<installer>.stdout.log` and `<installer>.stderr.log` in `C:\ProgramData\DMBootstrap` on the VM, next to the installer logs `urlrewrite-install.log` and `hosting-bundle-install.log`, and the full transcript of the run is `C:\ProgramData\DMBootstrap\bootstrap-host.log`.

**Reading those files on the VM.** Sign in over RDP with `mstsc /v:<publicIpFqdn>` as `adminUsername`. `bootstrap-host` grants access to `C:\ProgramData\DMBootstrap` and everything under it only to SYSTEM and Administrators, so a process can read them only while it holds an administrator token. `dmhostadmin` is the VM's built-in Administrator account under another name (relative identifier 500: its security identifier ends in `-500`). Windows runs the built-in Administrator with full administrative privilege unless the policy Admin Approval Mode for the built-in Administrator account is enabled ([Microsoft Learn: User Account Control settings and configuration](https://learn.microsoft.com/windows/security/application-security/application-control/user-account-control/settings-and-configuration#user-account-control-settings-list)), so until `bootstrap-host` has enabled it (`FilterAdministratorToken` = 1, the `Admin Approval Mode` step), every process of a `dmhostadmin` session holds a full administrator token. After the run that makes that change, sign out and back in (or restart the VM), and use **Run as administrator** to open the PowerShell in which you read `C:\ProgramData\DMBootstrap`. Do not open the folder in Explorer and choose **Continue** when it says you do not have permission: Continue permanently grants your own account Full Control of the folder ([Microsoft Learn: KB 950934](https://learn.microsoft.com/troubleshoot/windows-server/windows-security/dont-have-permission-access-folder)), and the next `bootstrap-host` run then fails because the folder is no longer restricted (see below).

**If the output contains `REBOOT-REQUIRED`**, an installer asked for a restart. Restart the VM, then re-run the shared deployment: in a session where `SHARED_SUBSCRIPTION_ID` and `SHARED_ADMIN_SOURCE_PREFIX` are set as in step 3.3, run the `create` command above again. Steps that already completed report `already installed` and are skipped.

```powershell
az vm restart --resource-group rg-shared --name vm-shared
```

**If the first deployment fails at `[FAIL] SQL Server Express`**:

- A restart that IIS or the Hosting Bundle asked for (installer exit code 3010) can still be pending, and SQL Server setup may refuse to run until it happens. Restart the VM and re-run the shared deployment as above; the earlier steps are skipped.
- The switches the script passes to the web installer (`SQL2025-SSEI-Expr.exe /ACTION=Download /MEDIAPATH=... /MEDIATYPE=Core /QUIET`) are not confirmed by a Microsoft source. On the VM, in an elevated PowerShell, read `C:\ProgramData\DMBootstrap\bootstrap-host.log` and the installers' `.stdout.log` and `.stderr.log` files, and run `C:\ProgramData\DMBootstrap\downloads\SQL2025-SSEI-Expr.exe /?` to see the switches the installer accepts. A change to the script goes through a pull request, after which you re-run the shared deployment.

**If the deployment fails at `[FAIL] Startup: C:\ProgramData\DMBootstrap is not restricted to SYSTEM and Administrators`**, the script found the folder (or its `downloads` folder) already there with permissions it does not trust. The full line reads `[FAIL] Startup: <folder> is not restricted to SYSTEM and Administrators (<reasons>); remove the directory and re-run the script, which recreates it restricted`, where the reasons are one or more of `it is owned by <account>`, `it has no owner`, `it inherits permissions from its parent` and `it grants <rights> to <account>`. The run stops before it starts its transcript, so the line is only in the `output` above. The folder was created by something other than `bootstrap-host` (by hand, or by an older `bootstrap-dmauth` on a VM where `bootstrap-host` had not created it yet), so it inherits `C:\ProgramData`'s permissions; or its permissions were widened afterwards, for example through Explorer's Continue prompt. The script does not repair the folder, because an account that could write to it may have left files in it. On the VM, in an elevated PowerShell, delete the folder the line names, with everything in it, through `cmd`'s `rmdir /s /q`, which removes any junction or symbolic link inside the folder without following it, for example:

```powershell
cmd /c rmdir /s /q C:\ProgramData\DMBootstrap
```

The command prints nothing when it succeeds, and it can exit 0 even when an open file or a subfolder that denies Administrators left part of the folder behind, so confirm the removal:

```powershell
Test-Path C:\ProgramData\DMBootstrap
```

It must print `False`. On `True`, part of the folder is still there. If a program holds a file open in it (an Explorer window, an editor, or a PowerShell whose current directory is inside it), close that program and run `rmdir` again. If a subfolder denies Administrators access, take ownership of the folder tree and reset its permissions first ([Microsoft Learn: takeown](https://learn.microsoft.com/windows-server/administration/windows-commands/takeown), [Microsoft Learn: icacls](https://learn.microsoft.com/windows-server/administration/windows-commands/icacls)), then run `rmdir` again and check once more:

```powershell
takeown /f C:\ProgramData\DMBootstrap /r /d y
icacls C:\ProgramData\DMBootstrap /reset /t
cmd /c rmdir /s /q C:\ProgramData\DMBootstrap
Test-Path C:\ProgramData\DMBootstrap
```

When `Test-Path` prints `False`, re-run the shared deployment as above, before any DM Auth deployment; `bootstrap-host` recreates the folder restricted.

### 4.2 Move an existing VM's password into kv-dm-shared

A VM deployed before `infra/shared.bicepparam` read its password from `kv-dm-shared` (the password came from an environment variable then) needs the vault and the secret before its next shared deployment. Adopt the vault in this order:

1. Deploy the vault:

   ```powershell
   az deployment sub create --name dm-shared-vault --location westus2 --template-file infra/shared-vault.bicep
   ```

2. Grant yourself `Key Vault Secrets Officer` on it, with the block of step 3.3, item 2.
3. Seed `vm-admin-password` once with the VM's existing password, the one in your password manager, through the temporary-file block of step 3.3, item 3. Never pass the password on a command line.
4. Confirm that you hold `Microsoft.KeyVault/vaults/deploy/action` on the vault, which the shared deployment needs to read the secret. Owner and Contributor include it; `Key Vault Secrets User` alone does not ([Microsoft Learn: Use Azure Key Vault to pass a secret as a parameter during Bicep deployment](https://learn.microsoft.com/azure/azure-resource-manager/bicep/key-vault-parameter#grant-access-to-the-secrets)). List your roles that apply to the vault, inherited ones included:

   ```powershell
   $sharedVaultId = az keyvault show --name kv-dm-shared --query id --output tsv
   $operatorId = az ad signed-in-user show --query id --output tsv
   az role assignment list --assignee $operatorId --scope $sharedVaultId --include-inherited --query "[].roleDefinitionName" --output tsv
   ```

   The list must include `Owner` or `Contributor`. If your role comes to you through a group, add `--include-groups`.
5. Set `SHARED_SUBSCRIPTION_ID`, and `SHARED_ADMIN_SOURCE_PREFIX` with your current IPv4 address, as in step 3.3, item 4.
6. Re-run the shared deployment: the `what-if` and `create` commands of step 4. Check `bootstrap-host` as in step 4.1. On a VM bootstrapped before `bootstrap-host` gained the `Default Web Site`, `Server header` and `Admin Approval Mode` steps, this run applies them, so sign out and back in afterwards (step 4.1).

## 5. Before the teardown: what the move loses

Read this before step 6. The fresh environment reuses the name `rg-dmauth`, so the old group must be deleted first, and nothing is carried over (discussion D8 and D10):

- **DM Auth is offline** from the deletion in step 6 until the checks in step 14 pass. `app-dmauth-api` and `dm-auth-web` stop answering at the deletion; the new sites answer at `https://<apiHostName>` and `https://<spaHostName>` only after steps 7 to 13.
- **No data is carried from the old database.** `db-dmauth` is deleted with its group and nothing is exported. Every user must re-register, and every OAuth client must be registered again (it gets a new client id and secret); each client application must then be pointed at the new issuer `https://<apiHostName>`.
- **Every existing access token, refresh token and session cookie stops working.** The new `kv-dmauth` holds a new JWT signing key (`Jwt--RsaPrivateKeyPem`, step 9) and a new Data Protection key (`dataprotection`), so tokens signed with the old key fail validation and cookies protected with the old key ring cannot be read. Refresh tokens lived in the old database and are gone with it.
- **Deleting `rg-dmauth` removes** `log-dmauth`, `appi-dmauth`, `Failure Anomalies - appi-dmauth` (the smart-detector alert rule that came with `appi-dmauth`), `sql-dmauth` with `db-dmauth`, `asp-dmauth-api`, `app-dmauth-api`, `kv-dmauth` (it becomes soft-deleted and is purged in step 6.2), `dm-auth-web` and `id-dmauth-api-github`. Check what the group holds today before deleting it:

  ```powershell
  az resource list --resource-group rg-dmauth --output table
  ```

- **Pushes to `main` stop deploying** from the deletion until step 7 and each target's part of step 15 are done (the API's steps 15.1 to 15.3, the SPA's step 15.4 as well): the deploy jobs of the `CI/CD` workflow sign in as `id-dmauth-api-github`, which the deletion removes.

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

`infra/dmauth.bicepparam` carries the committed host names `auth.dmauth.dev` (`spaHostName`) and `api.auth.dmauth.dev` (`apiHostName`), so the parameter file is deployed as it is (step 3.2). Preview, then deploy:

```powershell
az deployment sub what-if --name dm-auth --location westus2 --parameters infra/dmauth.bicepparam
```

```powershell
az deployment sub create --name dm-auth --location westus2 --parameters infra/dmauth.bicepparam
```

Besides the vault, Application Insights and the bootstrap, the deployment creates what the deploy jobs of the `CI/CD` workflow need: the staging storage account `stdmauthdeploy` with the container `deploy-packages`, the custom role `DM Auth VM Run Command Operator`, the three role grants of step 15.1, and the federated credential `github-main` with the subject `repo:dmarquez-dev/dm-auth:environment:production`. Creating the custom role and the role assignments needs the role from step 2.

The outputs are `resourceGroupName`, `keyVaultName`, `keyVaultUri`, `dataProtectionKeyId`, `githubIdentityClientId`, `deployStorageAccountName` and `deployContainerName`:

```powershell
az deployment sub show --name dm-auth --query properties.outputs
```

### 7.1 Check the DM Auth bootstrap

```powershell
az vm run-command show --resource-group rg-shared --vm-name vm-shared --name bootstrap-dmauth --instance-view --query "instanceView.{state:executionState, exitCode:exitCode, output:output, error:error}"
```

A good run has exit code `0` and an `[OK]` line for each of `log`, `prerequisites`, `parameters`, `app pools`, `API environment variables`, `sites`, `API HTTP to HTTPS redirect`, `SPA web.config`, `database` and `bootstrap-dmauth`. The full transcript is on the VM at `C:\ProgramData\DMBootstrap\bootstrap-dmauth.log`; read it in a PowerShell opened with **Run as administrator**, after signing out and back in once Admin Approval Mode is on, as step 4.1 describes for `dmhostadmin`. `[FAIL] prerequisites: ...` means the host bootstrap did not finish: go back to step 4.1.

**If the output is `[FAIL] log: C:\ProgramData\DMBootstrap does not exist; run the shared deployment (bootstrap-host) first`**, the folder `bootstrap-host` creates is missing, and `bootstrap-dmauth` stopped before changing anything on the VM. Run the shared deployment (step 4) so `bootstrap-host` creates the restricted folder, check it as in step 4.1, then re-run the DM Auth deployment above. Never create the folder by hand: a folder created any other way inherits the permissions of `C:\ProgramData`, and the next `bootstrap-host` run fails at `[FAIL] Startup` (step 4.1).

## 8. The API's settings

The API reads its secrets from `kv-dmauth` through the VM's system-assigned identity, which `infra/dmauth.bicep` grants `Key Vault Secrets User` on the vault and `Key Vault Crypto Service Encryption User` on the `dataprotection` key. Its non-secret settings are environment variables that live on the `DMAuthApi` app pool, in the pool's `environmentVariables` collection in `applicationHost.config`. They are set by `bootstrap-dmauth` on every DM Auth deployment, and an API deployment (step 12) never writes them, so a deployment that replaces the site's `web.config` never removes them:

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

A new role assignment can take up to 10 minutes to take effect ([Microsoft Learn: Troubleshoot Azure RBAC](https://learn.microsoft.com/azure/role-based-access-control/troubleshooting#azure-role-assignments)); if the next step answers `Forbidden`, wait and run it again.

### 9.2 Generate the key and store it

The key is generated as `eng/dev/setup.ps1` generates it: a 2048-bit RSA key, PEM-encoded as `RSA PRIVATE KEY` with `PemEncoding.Write` over `ExportRSAPrivateKey()`, never written to the console. It reaches the vault from a temporary file that is deleted afterwards, and `--output none` keeps the CLI from printing the stored secret.

The block runs as one script block with `$ErrorActionPreference = 'Stop'`, so a statement that fails stops every statement after it. It refuses to run, with a message, unless `$PSVersionTable.PSVersion -ge [version]'7.1'`, before it generates anything, and it calls `az keyvault secret set` only after checking that the PEM it produced is non-empty and begins `-----BEGIN RSA PRIVATE KEY-----`. Pasted into Windows PowerShell 5.1, it stops at the version check and stores nothing:

```powershell
& {
    $ErrorActionPreference = 'Stop'
    if (-not ($PSVersionTable.PSVersion -ge [version]'7.1')) {
        throw "This block needs PowerShell 7.1 or later; open pwsh (step 2). This is PowerShell $($PSVersionTable.PSVersion). Nothing was generated or stored."
    }

    $rsa = [System.Security.Cryptography.RSA]::Create(2048)
    try {
        $privateKeyPem = [string]::new([System.Security.Cryptography.PemEncoding]::Write('RSA PRIVATE KEY', $rsa.ExportRSAPrivateKey()))
    }
    finally {
        $rsa.Dispose()
    }

    if ([string]::IsNullOrEmpty($privateKeyPem) -or -not $privateKeyPem.StartsWith('-----BEGIN RSA PRIVATE KEY-----', [System.StringComparison]::Ordinal)) {
        throw 'No RSA PRIVATE KEY PEM was produced. Nothing was stored.'
    }

    $keyFile = Join-Path ([System.IO.Path]::GetTempPath()) ([System.IO.Path]::GetRandomFileName())
    try {
        [System.IO.File]::WriteAllText($keyFile, $privateKeyPem)
        $privateKeyPem = $null
        az keyvault secret set --vault-name kv-dmauth --name Jwt--RsaPrivateKeyPem --file $keyFile --encoding utf-8 --output none
        if ($LASTEXITCODE -ne 0) {
            throw "az keyvault secret set exited with code $LASTEXITCODE."
        }
    }
    finally {
        if (Test-Path -LiteralPath $keyFile) {
            Remove-Item -LiteralPath $keyFile -Force
        }
    }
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

Both sites are served over HTTPS on port 443 by SNI on the one public IP, with Let's Encrypt certificates obtained by [win-acme](https://www.win-acme.com/) (Gate 2 decision E4). Run this on the VM over RDP, in a PowerShell opened with **Run as administrator**.

1. Download `win-acme.v<version>.x64.pluggable.zip` from the latest release on [win-acme's GitHub releases page](https://github.com/win-acme/win-acme/releases) and extract it to `C:\Tools\win-acme`. Take it from GitHub: on 2026-12-14 the download links on win-acme's own site still pointed at a 2.2.9 release, while the latest GitHub release, v2.4.1, publishes only `pluggable` packages.
2. Find the IIS site ids: `& "$env:windir\System32\inetsrv\appcmd.exe" list site` prints lines such as `SITE "DMAuthSpa" (id:<n>,bindings:http/*:80:<spaHostName>,state:Started)`.
3. Request and install a Let's Encrypt certificate for each site:

   ```powershell
   C:\Tools\win-acme\wacs.exe --baseuri https://acme-v02.api.letsencrypt.org/ --source iis --siteid <DMAuthSpa id> --host <spaHostName> --installation iis --accepttos --emailaddress <your-email>
   C:\Tools\win-acme\wacs.exe --baseuri https://acme-v02.api.letsencrypt.org/ --source iis --siteid <DMAuthApi id> --host <apiHostName> --installation iis --accepttos --emailaddress <your-email>
   ```

   The arguments are those of win-acme's [command-line reference](https://www.win-acme.com/reference/cli); check them against `wacs.exe --help` for the version you downloaded. **`--baseuri` pins the certificate authority to Let's Encrypt.** Since version 2.4, win-acme's default ACME endpoint for a new installation is ZeroSSL's `https://acme.zerossl.com/v2/DV90`, and `--baseuri https://acme-v02.api.letsencrypt.org/` selects Let's Encrypt, the earlier default ([win-acme v2.4.1 release notes](https://github.com/win-acme/win-acme/releases/tag/v2.4.1)). Without it, a new 2.4.x installation issues ZeroSSL certificates.

What happens:

- Let's Encrypt validates each host name with the HTTP-01 challenge: it requests `http://<host>/.well-known/acme-challenge/<token>` on port 80, which `nsg-shared` allows. Both sites' HTTP to HTTPS redirect exempts paths under `/.well-known/acme-challenge/` (in `DMAuthSpa`'s `web.config` and in the `<location path="DMAuthApi">` section of `applicationHost.config`), so a challenge is never redirected.
- The IIS installation step binds the certificate on port 443 with the host name and SNI: `https/*:443:<spaHostName>` on `DMAuthSpa` and `https/*:443:<apiHostName>` on `DMAuthApi`. Run `appcmd.exe list site` again to see both bindings.
- win-acme creates a scheduled task that renews the certificates before they expire and updates the bindings. Renewal also uses port 80, so keep it open.
- `bootstrap-dmauth` never creates or removes an `https` binding, so a later DM Auth deployment leaves these bindings in place.

**Moving a ZeroSSL renewal to Let's Encrypt.** A site whose certificate win-acme 2.4.x issued without `--baseuri` renews from ZeroSSL. win-acme keeps its files per ACME endpoint, under `%programdata%\{ClientName}\{BaseUri}` by default ([win-acme settings reference](https://www.win-acme.com/reference/settings), `ConfigurationPath`), and stores its renewals there ([win-acme renewal management](https://www.win-acme.com/manual/renewal-management)), so a Let's Encrypt run adds a renewal beside the ZeroSSL one rather than replacing it. For each site:

1. Issue its Let's Encrypt certificate with the line in item 3 above, `--baseuri` included. The IIS installation step updates the site's existing `https` binding to the new certificate, even when the old one came from another authority ([win-acme IIS installation plugin](https://www.win-acme.com/reference/plugins/installation/iis)).
2. List the ZeroSSL renewals and note the site's renewal id (`--list`: "List all created renewals in unattended mode"):

   ```powershell
   C:\Tools\win-acme\wacs.exe --baseuri https://acme.zerossl.com/v2/DV90 --list
   ```

3. Cancel that ZeroSSL renewal (`--cancel` with `--id`, from the [command-line reference](https://www.win-acme.com/reference/cli)):

   ```powershell
   C:\Tools\win-acme\wacs.exe --baseuri https://acme.zerossl.com/v2/DV90 --cancel --id <renewal id>
   ```

   Cancelling stops the renewal only: the certificate, its bindings and other configuration already in place are not touched ([win-acme renewal management](https://www.win-acme.com/manual/renewal-management)). The site keeps serving the Let's Encrypt certificate from item 1.

## 11. Apply the database migrations

The bootstrap creates the empty database `DMAuth`; the schema comes from the EF Core migrations. The API's login `IIS APPPOOL\DMAuthApi` is only in `db_datareader` and `db_datawriter`, so it cannot create tables, and the API does not migrate at startup. Every API deploy of the `CI/CD` workflow applies the pending migrations for you (step 12): its deploy script applies them after the `DMAuthApi` pool stops and before the site is mirrored, so a merged pull request that adds a migration needs nothing from you.

Apply them by hand as this section describes in two cases only: for a database the API has not been deployed to yet, before the API's first deployment, and as the fallback when the deploy's `migrations` step fails (step 12, `[FAIL] migrations`).

On your machine, from the repository root, restore the pinned `dotnet-ef` (step 2) and generate an idempotent script (the `artifacts/` folder is ignored by git):

```powershell
dotnet tool restore
New-Item -ItemType Directory -Force -Path artifacts | Out-Null
dotnet ef migrations script --idempotent --project src/DMAuth.Infrastructure --startup-project src/DMAuth.Web --output artifacts/dmauth-migrations.sql
```

Copy `artifacts/dmauth-migrations.sql` to the VM over RDP (clipboard or drive redirection), for example to `C:\Deploy\dmauth-migrations.sql`. On the VM, open Windows PowerShell **as Administrator**: SQL Server Express was installed with `BUILTIN\Administrators` as a sysadmin, and that group only counts in an elevated session. Apply the script through Windows authentication against `.\SQLEXPRESS`, database `DMAuth`:

```powershell
Install-Module SqlServer -Scope CurrentUser -Force -AllowClobber
Invoke-Sqlcmd -ServerInstance '.\SQLEXPRESS' -Database 'DMAuth' -InputFile 'C:\Deploy\dmauth-migrations.sql' -TrustServerCertificate
```

`Invoke-Sqlcmd` without `-Username` signs in with Windows authentication. If PowerShellGet asks to install the NuGet provider first, answer yes. Port 1433 stays closed: the script runs on the VM against the local instance, and `nsg-shared` has no rule for it. Because the script is idempotent, running it again applies only the migrations not yet recorded in `__EFMigrationsHistory`. Apply it before the API's first start: the Data Protection key ring is stored in this database.

## 12. Deploy the API with the CI/CD workflow

One workflow, `CI/CD` (`.github/workflows/ci-cd.yml`), tests every pull request into `main` and, on every push to `main`, tests once and then packages and deploys the API and the SPA. This step describes the workflow and the API's two jobs; step 13 describes the SPA's. Before the first deploy, set up GitHub (step 15) and apply the migrations (step 11).

**The jobs.**

| Job | When it runs | What it does |
|---|---|---|
| `Build and Test` | On every run | Builds `src/DM-Auth.sln` in Release and runs its tests, then installs the client's dependencies, lints the client and runs its tests. |
| `Compute the version` | Only for `refs/heads/main`, beside `Build and Test` | Computes the build version once for the run from a full-history checkout (step 12.1). |
| `Package the API` | Only for `refs/heads/main`, after `Build and Test` and `Compute the version` passed | Publishes `src/DMAuth.Web` stamped with the version, generates the migrations script and zips the output (below). |
| `Deploy the API to vm-shared` | Only for `refs/heads/main`, after `Package the API` passed | Deploys the API package to `vm-shared` (below). |
| `Package the SPA` | Only for `refs/heads/main`, after `Build and Test` and `Compute the version` passed | Checks `VITE_API_BASE_URL` and builds the SPA stamped with the version (step 13). |
| `Deploy the SPA to vm-shared` | Only for `refs/heads/main`, after `Package the SPA` passed | Deploys the SPA package to `vm-shared` (step 13). |

**What triggers it.**

- **A pull request into `main`** runs only the `Build and Test` job of `CI/CD`. `Compute the version` and the four package and deploy jobs are skipped, because a pull request runs on `refs/pull/<number>/merge`, not on `refs/heads/main`. No job a pull request runs signs in to Azure or reads a secret or `VITE_API_BASE_URL`, so a pull request cannot deploy, and missing `production` secrets or an empty `VITE_API_BASE_URL` cannot fail it. `Build and Test` is the check the ruleset of step 15.6 requires before a pull request merges.
- **A push to `main`**, that is a merged pull request, runs `Build and Test` once and `Compute the version` beside it, and then, once both passed, the package and deploy jobs: `Package the API` then `Deploy the API to vm-shared`, and `Package the SPA` then `Deploy the SPA to vm-shared`. Nothing deploys unless `Build and Test` passed: when it fails, all four package and deploy jobs are skipped. A failed `Compute the version` likewise skips both package jobs, and so both deploys.
- **A run started by hand** (`workflow_dispatch`): see **Start a run by hand** below.

**The API and the SPA deploy independently.** They package and deploy in separate jobs, so a failed SPA package, for example at the step `Check the API origin against apiHostName` with an empty or wrong `VITE_API_BASE_URL`, does not stop the API deploy: `Deploy the API to vm-shared` still runs, `Deploy the SPA to vm-shared` is skipped, and the run is red. The reverse holds too: a failed `Package the API` does not stop the SPA deploy.

**Concurrency.** The deploy jobs use the job-level concurrency groups `deploy-api` (`Deploy the API to vm-shared`) and `deploy-spa` (`Deploy the SPA to vm-shared`), each with `cancel-in-progress: false`: a running deploy is never cancelled, and the deploy job of a newer run waits for it, replacing any deploy job of the same group that was already waiting. The groups are on the deploy jobs only, so a pull request's `Build and Test` never waits behind a deploy.

**What the API's jobs do.**

1. The job `Package the API` publishes `src/DMAuth.Web` in Release, passing the run's version (step 12.1) to `dotnet publish` as `-p:InformationalVersion`, and generates the migrations script from that build. Its step `Restore the .NET local tools` runs `dotnet tool restore`, which restores the `dotnet-ef` pinned in `.config/dotnet-tools.json` (step 2). Its step `Generate the migrations script` then runs `dotnet ef migrations script --idempotent` on the Release build just published, with `ASPNETCORE_ENVIRONMENT` set to `Production` and `KeyVault__Enabled` to `false`, and fails if the script is empty. The tools then read only `appsettings.json`, `appsettings.Production.json` and the environment: the step uses no secret, no user secret and no Key Vault, signs in to nothing and opens no database connection. A warning that the Entity Framework tools are older than the runtime is expected and does not fail the step. The job zips the publish output with its files at the archive root and hands the zip and the script, `dmauth-migrations.sql`, to the deploy job. It does not run the tests again: `Build and Test` already passed on the same commit.
2. The job `Deploy the API to vm-shared` runs only for `refs/heads/main`, in the GitHub environment `production`. It signs in to Azure with OIDC as `id-dmauth-api-github` (no stored credential). Its step `Upload the package to staging storage` uploads the package and the migrations script, each as its own blob, to the container `deploy-packages` in `stdmauthdeploy`: `api/<commit>-<run id>-<attempt>.zip` and, beside it, `api/<commit>-<run id>-<attempt>.sql`. The job then creates or updates the Run Command `deploy-dmauth-api` on `vm-shared`, which runs `infra/scripts/deploy-dmauth.ps1` from the commit being deployed with the URL and SHA-256 of each blob as the parameters `PackageUrl`, `PackageSha256`, `MigrationsUrl` and `MigrationsSha256`. The script, in this order:
   - downloads the package and the migrations script with the VM's own identity and checks the SHA-256 of each against the uploaded one, before anything is extracted or applied (steps `download` and `verify`);
   - extracts the package and checks its content: `DMAuth.Web.dll` and `web.config` must be at its root (steps `extract` and `package`). Up to here neither the pool nor the site folder has been touched;
   - stops the `DMAuthApi` app pool, which the script counts as part of step `api site`, so a pool that does not stop is reported as `[FAIL] api site`; then applies the pending migrations to the database `DMAuth` on `.\SQLEXPRESS` (step `migrations`). The step runs as the VM's LocalSystem account, a sysadmin of the instance, with Windows authentication, sends the script one batch per `GO` line on one connection with `SET XACT_ABORT ON`, and has 300 seconds for the whole script. Each migration commits in its own transaction, and because the script is idempotent, migrations already recorded in `__EFMigrationsHistory` are skipped;
   - mirrors the package into `C:\inetpub\dmauth\api` and starts the pool again (step `api site`).

   A failed migration ends the run before the mirror: the failing migration is rolled back, the migrations before it stay applied, the pool is started again on the old site files, which are unchanged, and the job fails (`[FAIL] migrations` below). The script writes no IIS configuration, so the pool's environment variables (step 8) and the site's HTTP to HTTPS redirect stay as `bootstrap-dmauth` set them; the published `web.config` replaces the site's.
3. The step `Check the deploy script's outcome` reads the Run Command's instance view, prints the script's output and error, and fails the job unless `executionState` is `Succeeded` and `exitCode` is `0`. The `az vm run-command create` step cannot report a failed script by itself: without `treatFailureAsDeploymentFailure`, the provisioning state "would only reflect whether the run command was run or not by the extensions platform" ([Microsoft Learn: managed Run Commands](https://learn.microsoft.com/azure/virtual-machines/windows/run-command-managed#notes)).

A lifecycle rule deletes each staged package and migrations script 7 days after it was written.

**Start a run by hand** from GitHub (Actions, `CI/CD`, Run workflow, branch `main`), or:

```powershell
gh workflow run ci-cd.yml --ref main
```

A run started by hand on `main` runs `Build and Test` and `Compute the version` and then redeploys both the API and the SPA: there is no way to start one target alone. A run started by hand on a branch other than `main` runs only `Build and Test` and skips the package and deploy jobs.

**Read a failed deploy.** The log of the step `Check the deploy script's outcome` shows the script's output. To read it yourself:

```powershell
az vm run-command show --resource-group rg-shared --vm-name vm-shared --name deploy-dmauth-api --instance-view --query "instanceView.{state:executionState, exitCode:exitCode, output:output, error:error}"
```

A good API run writes an `[OK]` line for each of `parameters`, `startup`, `download`, `verify`, `extract`, `package`, `migrations` and `api site`, in that order, and ends with `[OK] deploy-dmauth`. The `migrations` line counts the batches it sent, for example `[OK] migrations (8 batches)`; the count grows with the migrations. A failed step writes one `[FAIL] <step>: <reason>` line and exits 1; once the app pool has been stopped, the script first tries to start it again and says so in the reason.

| Failed step | What to check |
|---|---|
| `Compute the version` (workflow job) | The log's `compute-version: <reason>` line names the input it refused, for example a `DmAuthMajorMinorVersion` in `Directory.Build.props` that is missing, duplicated or not `<digits>.<digits>`. Neither package job runs, so neither the API nor the SPA deploys; fix the property in a pull request (step 12.1). |
| `Sign in to Azure` (workflow step) | The `production` environment secrets (step 15.3), or a federated credential that does not yet name `environment:production` (step 15.1). |
| `Restore the .NET local tools` or `Generate the migrations script` (workflow steps of `Package the API`) | The pinned `dotnet-ef` could not be restored, the tools could not build the API's host in `Production` with Key Vault off (for example a configuration change that throws at startup), or the script came out empty. Nothing of the API deploys; the SPA's jobs are not affected. |
| `Upload the package to staging storage` or `Run the deploy script on vm-shared` (workflow steps) | A role grant of step 15.1 that is missing or not yet in effect. |
| `[FAIL] startup` | `C:\ProgramData\DMBootstrap` does not exist: run the shared deployment (step 4); never create the folder by hand. |
| `[FAIL] download` | The VM's identity cannot read a blob, and the reason names the file, for example `the blob request for the migrations script failed: ...`: its `Storage Blob Data Reader` grant on `deploy-packages` (step 15.1) is missing or not yet in effect; a new grant can take up to 10 minutes to apply ([Microsoft Learn: Assign an Azure role for access to blob data](https://learn.microsoft.com/azure/storage/blobs/assign-azure-role-data-access#assign-an-azure-role)). A reason ending `wrote no file` or `is empty` means a blob the workflow staged is missing or empty. |
| `[FAIL] verify` or `[FAIL] extract` | The package or the migrations script on the VM is not the one the workflow uploaded, or the package is not a readable zip; the reason names the file. Re-run the workflow. |
| `[FAIL] package` | The package lacks a file the deploy needs at its root, and the reason names it: `DMAuth.Web.dll` or `web.config` for the API, `index.html` for the SPA (step 13), for example `[FAIL] package: the package has no web.config at its root`. An empty zip fails here too. The step runs before the pool, the database or any site folder is touched, so nothing on the VM was changed beyond the deploy's own staging folder, and the site keeps serving the previous release. Check the package job's log and re-run once the build is fixed. |
| `[FAIL] migrations` | A migration could not be applied to `DMAuth`. The reason names the failing batch and the SQL Server error, for example `[FAIL] migrations: batch 8 of 8 failed: Divide by zero error encountered.; app pool DMAuthApi was started again`; `batch <i> of <n> not started: the 300-second budget is spent` means the step ran out of time, and `the connection to the database failed: ...` means `.\SQLEXPRESS` or the database `DMAuth` is unreachable. The run stopped before the mirror: the pool was started again on the old code, and the site files are unchanged. The migrations in batches before the failing one stay applied; the failing one was rolled back, and later ones were not attempted. That leaves the failing migration in no production `__EFMigrationsHistory`, so correct it, or remove it and replace it, in a pull request, whose merge deploys it; a migration already applied in production is never edited. A new migration added after the failing one does not get past it: the migrations script lists the migrations in the order of their ids and the deploy stops at the first batch that fails, so while the failing one still fails, the deploy never reaches a later one. The other route is to apply the migrations by hand (step 11), for a failure the migration's own SQL does not cause, for example one that needs more than the step's 300 seconds, and then re-run the workflow. If the reason ends `starting app pool DMAuthApi again also failed: ...`, the API is down until you start the `DMAuthApi` pool on the VM. |
| `[FAIL] api site` | The pool did not stop or start, or the copy failed. On the VM, the copy's log is `C:\ProgramData\DMBootstrap\deploy\api\robocopy.log`, and a startup failure of the API is in Event Viewer (step 14.3). |

Re-run a failed run from its page in GitHub (Re-run jobs) once the cause is fixed.

### 12.1 The build version

Every deployed build carries one version, `MAJOR.MINOR.PATCH+<7-character sha>`, for example `1.0.57+4902a3a`:

- **MAJOR.MINOR** is the `DmAuthMajorMinorVersion` property in `Directory.Build.props`, currently `1.0`, and is declared nowhere else. Bump it by changing that value in a pull request; the deploy of its merge carries the new MAJOR.MINOR.
- **PATCH** is `git rev-list --count --first-parent HEAD` at the built commit, the number of commits on the first-parent line of `main`, so it rises with every merged pull request. The job `Compute the version` checks out the full history (`fetch-depth: 0`) to count it; a default shallow checkout holds one commit. PATCH does not reset when MAJOR.MINOR changes: a bump from `1.0` to `1.1` after `1.0.80` deploys as `1.1.81`.
- **The sha** is the first 7 characters of the built commit's sha.

The job `Compute the version` computes the value once per run, with `.github/scripts/compute-version.mjs`, and both package jobs stamp that one value: `Package the API` passes it to `dotnet publish` as `-p:InformationalVersion`, and `Package the SPA` builds the client with it as `VITE_APP_VERSION`. A pull request never runs the job.

Local and other unstamped builds (`dotnet build`, `dotnet run`, `dotnet publish` with no version passed, or the client built or served without `VITE_APP_VERSION`) read `1.0.0-dev`. The running API serves its version without a session at `GET /api/version`, as `{"version":"<version>"}`, and the SPA shows it in the page footer when signed in, and under the form on the sign-in and create-account pages. After a deploy both read the version the run's `Compute the version` log printed, `Version: <version>`.

## 13. Deploy the SPA with the CI/CD workflow

The SPA is packaged and deployed by two jobs of the same workflow `CI/CD` (`.github/workflows/ci-cd.yml`), `Package the SPA` and `Deploy the SPA to vm-shared`, on the same triggers as the API's jobs (step 12): after `Build and Test` and `Compute the version` pass, on a push to `main` or a run started by hand on `main`. `Deploy the SPA to vm-shared` has the same sign-in, staging and outcome check as `Deploy the API to vm-shared`, its own concurrency group `deploy-spa` with `cancel-in-progress: false` (so an SPA deploy never cancels a waiting API deploy), and the Run Command `deploy-dmauth-spa`. Before the first deploy, set up GitHub (step 15).

The SPA's jobs and the API's jobs are separate: a failure in `Package the SPA` or `Deploy the SPA to vm-shared` does not stop `Deploy the API to vm-shared`, and a failure in the API's jobs does not stop the SPA deploy (step 12).

**What the SPA's jobs do.**

1. The job `Package the SPA` first checks, in the step `Check the API origin against apiHostName`, that the repository variable `VITE_API_BASE_URL` (step 15.4) has the origin `https://<apiHostName>`, reading `apiHostName` from `infra/dmauth.bicepparam` (`.github/scripts/check-api-origin.mjs`), and stops the job otherwise: that is the only API origin the SPA's Content-Security-Policy `connect-src` admits. It then installs the client's dependencies and builds the client with that `VITE_API_BASE_URL` baked in (`src/DMAuth.Client/src/api/client.ts`), and refuses a build output that holds a `web.config`. The client's lint and tests already ran in `Build and Test`. A failed check or build ends the SPA's jobs before anything of the SPA is deployed.
2. The job `Deploy the SPA to vm-shared` stages the package and runs `infra/scripts/deploy-dmauth.ps1` through `deploy-dmauth-spa`; it stages no migrations script and passes no migrations parameter. After extracting the package, the script checks that `index.html` is at its root before it touches the site folder. It requires `C:\inetpub\dmauth\spa\web.config`, which `bootstrap-dmauth` writes; copies every file of the build except any `web.config` into `C:\inetpub\dmauth\spa` without deleting anything there; copies `index.html` last, so it is served only once the assets it references are in place; and fails if `web.config` changed. That `web.config` carries the security headers, the SPA fallback and the HTTP to HTTPS redirect. Files left over from an earlier build stay and are harmless.

**Start a run by hand** as in step 12, with `gh workflow run ci-cd.yml --ref main`: the run redeploys both the API and the SPA, because there is no way to start the SPA alone.

**Read a failed deploy** as in step 12, with the SPA's Run Command:

```powershell
az vm run-command show --resource-group rg-shared --vm-name vm-shared --name deploy-dmauth-spa --instance-view --query "instanceView.{state:executionState, exitCode:exitCode, output:output, error:error}"
```

A good SPA run writes an `[OK]` line for each of `parameters`, `startup`, `download`, `verify`, `extract`, `package` and `spa site`, in that order, and ends with `[OK] deploy-dmauth`. It has the `package` step, which requires `index.html` at the package's root (`[FAIL] package` in step 12), and no `migrations` step: the SPA has no database, and an SPA run never touches `DMAuth`. `[FAIL] spa site: C:\inetpub\dmauth\spa\web.config does not exist; ...` means the DM Auth bootstrap has not written it: re-run the DM Auth deployment (step 7). The copy's log is `C:\ProgramData\DMBootstrap\deploy\spa\robocopy.log` on the VM. A run that stops at `Check the API origin against apiHostName` has a `VITE_API_BASE_URL` that does not match `apiHostName`: fix the variable (step 15.4).

## 14. Post-deploy checks

### 14.1 Discovery

```powershell
Invoke-RestMethod -Uri 'https://<apiHostName>/.well-known/openid-configuration' | Select-Object issuer, authorization_endpoint, token_endpoint, jwks_uri
```

The `issuer` must be exactly `https://<apiHostName>`, the value of `Jwt__Issuer`. The endpoints must all be under `https://<apiHostName>`.

Check the API's HSTS header on the same URL with a GET that prints only the response headers:

```powershell
curl.exe -s -o NUL -D - https://<apiHostName>/.well-known/openid-configuration
```

The headers must include `Strict-Transport-Security: max-age=63072000; includeSubDomains`. Outside Development the API adds it to HTTPS responses through `app.UseHsts()` (`src/DMAuth.Web/Program.cs`, `MaxAge` 730 days with `IncludeSubDomains`), which leaves out loopback hosts such as `localhost` ([Microsoft Learn: Enforce HTTPS in ASP.NET Core](https://learn.microsoft.com/aspnet/core/security/enforcing-ssl#http-strict-transport-security-hsts-protocol)).

### 14.2 Security headers

```powershell
curl.exe -I https://<spaHostName>/
```

The response must carry these headers, from `infra/iis/dmauth-spa.web.config`:

- `Content-Security-Policy`, whose `connect-src` is `'self' https://<apiHostName>`
- `X-Frame-Options: DENY`
- `X-Content-Type-Options: nosniff`
- `Referrer-Policy: strict-origin-when-cross-origin`
- `Strict-Transport-Security: max-age=63072000; includeSubDomains`

Two more checks on the same site: `curl.exe -I http://<spaHostName>/` answers `301` with `Location: https://<spaHostName>/`, and `curl.exe -I https://<spaHostName>/login` answers `200` through the SPA fallback.

### 14.3 Register and sign in

Open `https://<spaHostName>/register`, register a user, then sign in at `https://<spaHostName>/login` and reach the dashboard. This exercises the database, the signing key and the Data Protection key together.

If it fails:

- **The API returns HTTP 500.30** ("ASP.NET Core app failed to start") when it cannot start: the VM's identity lacks `Key Vault Secrets User` on the vault, `Jwt--RsaPrivateKeyPem` is missing (step 9), or `ConnectionStrings__KeyVault` is wrong. The API's own log entries go to the console and to Application Insights `appi-dmauth`, and an unreadable vault can keep them from `appi-dmauth`, whose connection string is itself the vault secret `ConnectionStrings--ApplicationInsights`. The startup exception is recorded instead by IIS's ASP.NET Core Module: on the VM, Event Viewer, Windows Logs, Application, source `IIS AspNetCore Module V2`. Check `C:\ProgramData\DMBootstrap\bootstrap-dmauth.log` (on the VM, in a PowerShell opened with Run as administrator) and step 7.1 for a failed bootstrap, and `az role assignment list --scope $vaultId --output table` for the role.
- **The API starts, but sign-in returns HTTP 500**: the VM's identity lacks `Key Vault Crypto Service Encryption User` on the `dataprotection` key, so the API cannot wrap or unwrap its Data Protection keys. This does not stop the API starting: ASP.NET Core logs the key-ring failure at startup and carries on, so discovery (14.1) still answers. The API logs it to Application Insights `appi-dmauth`, not to the Windows event log. To see it, recycle the pool on the VM with `& "$env:windir\System32\inetsrv\appcmd.exe" recycle apppool /apppool.name:DMAuthApi`, request the discovery URL once so the API starts again, then in the Azure portal open `appi-dmauth`, Logs, and run `exceptions | where timestamp > ago(30m) | order by timestamp desc` (entries can take a few minutes to arrive). The startup entry reads "An error occurred while reading the key ring." and its exception is a Key Vault `403 Forbidden` for the `dataprotection` key; each failed sign-in adds an "Unhandled exception on ..." entry with the same 403. Re-run step 7 to restore the role assignment.
- **Errors naming missing tables**: the migrations were not applied (step 11).

When all three checks pass, register the OAuth clients again (step 5) and point their applications at `https://<apiHostName>`.

## 15. GitHub setup for the CI/CD workflow

The deploy jobs of `CI/CD` need Azure resources and GitHub settings that only you can create. Do this once, in this order, before the first deploy. Run the `gh` commands from the repository root (step 2).

A push to `main` runs the package and deploy jobs of `CI/CD`. The API and the SPA deploy independently (step 12), and each needs its own part of this setup: the API steps 15.1 to 15.3, the SPA those and step 15.4. A run that starts before this setup is complete deploys each target whose part is done and fails only a target whose part is missing: the API at `Sign in to Azure` in `Deploy the API to vm-shared` when the secrets of step 15.3 or the federated subject of step 15.1 are missing, and the SPA at `Check the API origin against apiHostName` in `Package the SPA` when `VITE_API_BASE_URL` is not set (step 15.4), or otherwise at `Sign in to Azure` in `Deploy the SPA to vm-shared` for the same reasons as the API. With steps 15.1 to 15.3 done and step 15.4 not, for example, the API deploys and only `Package the SPA` fails. When the setup is done, start a run by hand on `main` (step 12). Pull requests are not affected: `Build and Test`, the only job a pull request runs, reads no secret and no variable. A workflow run that references an environment that does not exist creates it, with no protection rule ([GitHub Docs: Managing environments for deployment](https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/manage-environments)): if a run referenced `production` before you created it, give it the branch rule of step 15.2.

### 15.1 Staging storage, role grants and the federated subject

An environment deployed before the GitHub deploy of ADR-012 existed has none of its Azure resources, and its federated credential `github-main` still names the subject `repo:dmarquez-dev/dm-auth:ref:refs/heads/main`. Re-run the DM Auth deployment (step 7, `what-if` then `create`) before the first deploy. On a new environment, step 7 has already done this. The deployment creates or updates:

- the staging storage account `stdmauthdeploy` with the private container `deploy-packages` (no anonymous access, no shared-key access, TLS 1.2 or later);
- the three role grants, each scoped as narrowly as its use:

  | Principal | Role | Scope |
  |---|---|---|
  | `id-dmauth-api-github` | `Storage Blob Data Contributor` | the container `deploy-packages` |
  | `vm-shared`'s system-assigned identity | `Storage Blob Data Reader` | the container `deploy-packages` |
  | `id-dmauth-api-github` | the custom role `DM Auth VM Run Command Operator`: read the VM, read and write its Run Commands, not delete them | the VM `vm-shared` |

- the federated credential `github-main`, updated in place to the subject `repo:dmarquez-dev/dm-auth:environment:production`, so only a job that runs in the GitHub environment `production` can sign in as the identity.

The re-run also runs `bootstrap-dmauth` again (step 16). A new role assignment can take up to 10 minutes to take effect ([Microsoft Learn: Troubleshoot Azure RBAC](https://learn.microsoft.com/azure/role-based-access-control/troubleshooting#azure-role-assignments)); a workflow run started sooner can fail at the upload or at the Run Command, and succeeds when re-run later. To list the GitHub identity's two grants:

```powershell
$githubPrincipalId = az identity show --resource-group rg-dmauth --name id-dmauth-api-github --query principalId --output tsv
az role assignment list --assignee-object-id $githubPrincipalId --all --query "[].{role:roleDefinitionName, scope:scope}" --output table
```

### 15.2 The `production` environment

In the repository on GitHub, open Settings, Environments, New environment, name it `production`, and choose Configure environment. Under Deployment branches and tags, choose Selected branches and tags, then Add deployment branch or tag rule: Ref type Branch, name pattern `main`, Add rule ([GitHub Docs: Managing environments for deployment](https://docs.github.com/en/actions/how-tos/deploy/configure-and-manage-deployments/manage-environments)). The environment's deployment branch policy is then `main` only.

The deploy jobs declare `environment: production` and run only for `refs/heads/main`; the branch rule keeps any other branch from deploying through the environment, and with it from signing in to Azure.

### 15.3 The environment secrets

The deploy jobs sign in with three `production` environment secrets. Pipe each value from the Azure CLI into `gh secret set`, which reads the value from standard input when `--body` is not given, so no value is typed or shown:

```powershell
az deployment sub show --name dm-auth --query properties.outputs.githubIdentityClientId.value --output tsv | gh secret set AZURE_CLIENT_ID --env production
az account show --query tenantId --output tsv | gh secret set AZURE_TENANT_ID --env production
az account show --query id --output tsv | gh secret set AZURE_SUBSCRIPTION_ID --env production
gh secret list --env production
```

`AZURE_CLIENT_ID` is the `githubIdentityClientId` output of the `dm-auth` deployment (step 7): the client id of the `id-dmauth-api-github` that deployment created. `AZURE_TENANT_ID` and `AZURE_SUBSCRIPTION_ID` are the tenant and the subscription you deploy to (step 2). The list shows the three names.

### 15.4 The `VITE_API_BASE_URL` variable

The SPA's build reads the API's origin from the repository variable `VITE_API_BASE_URL`:

```powershell
gh variable set VITE_API_BASE_URL --body https://api.auth.dmauth.dev
```

It must be `https://` followed by `apiHostName` from `infra/dmauth.bicepparam`. The variable is read by the job `Package the SPA`, whose step `Check the API origin against apiHostName` refuses any other origin (step 13). It is a repository variable, not an environment one, because `Package the SPA` runs outside the `production` environment.

### 15.5 Delete the old secrets

The deleted App Service and Static Web Apps workflows used four repository secrets that nothing reads any more. List the repository secrets, then delete the four:

```powershell
gh secret list
gh secret delete AZUREAPPSERVICE_CLIENTID_537D9E5F1EE048D0B1505C1F381C64B5
gh secret delete AZUREAPPSERVICE_TENANTID_AE29853AC964491192F2F619290DB652
gh secret delete AZUREAPPSERVICE_SUBSCRIPTIONID_9140CA4C482D479FA7C5CEAE4AA4961D
gh secret delete AZURE_STATIC_WEB_APPS_API_TOKEN_PURPLE_ISLAND_0B65CA11E
```

### 15.6 Protect `main` with the ruleset

`.github/rulesets/main.json` is the repository ruleset `main`. Once applied, it enforces on the branch `main`:

- a pull request is required for every change to `main`, with 0 approving reviews required, so you can merge your own;
- the status check `Build and Test`, reported by the `Build and Test` job of `CI/CD` from GitHub Actions, must pass before a pull request merges. The branch need not be up to date with `main` first: the push to `main` runs `Build and Test` again on the merge commit before anything deploys;
- merge commits only: a squash or rebase merge into `main` is refused;
- force pushes to `main` and deleting `main` are blocked;
- there are no bypass actors, so no role, team or app can bypass these rules.

Applying or updating the ruleset needs a repository admin: the account `gh` is signed in as must hold the Administration repository permission (write). Run the commands from the repository root, on an up-to-date `main` that holds `.github/rulesets/main.json` and `.github/workflows/ci-cd.yml`.

Apply it:

```powershell
gh api --method POST repos/dmarquez-dev/dm-auth/rulesets --input .github/rulesets/main.json
```

Without admin rights `gh api` fails (HTTP 403 or 404) and nothing is created.

Check it:

```powershell
gh api repos/dmarquez-dev/dm-auth/rulesets
```

The list shows the ruleset `main` with `enforcement` `active`; note its `id`.

**If the ruleset `main` already exists**, for example after a change to `.github/rulesets/main.json`, do not apply it again with `POST` (what a second `POST` does was not checked). Update it in place instead, with the `id` the check command lists for `main` in place of `<ruleset-id>`:

```powershell
gh api --method PUT repos/dmarquez-dev/dm-auth/rulesets/<ruleset-id> --input .github/rulesets/main.json
```

Run the check command again after an update.

Once the ruleset is applied, a direct push to `main` is refused, and a merged pull request is the only way onto `main` (step 16). Start the first deploy by hand on `main` (step 12), or merge a pull request into `main`.

## 16. Re-running and day-to-day operation

- **Deploying**: every pull request merged into `main` runs the tests and deploys both the API and the SPA through `CI/CD` (steps 12 and 13): `Build and Test` runs once on the merge commit, and nothing deploys unless it passed. Once the ruleset of step 15.6 is applied, a direct push to `main` is refused, so every change reaches `main`, and production, through a merged pull request; a run started by hand on `main` (step 12) redeploys what is already there. The API deploy of a merged pull request also applies any pending migration to `DMAuth`, after the API's pool stops and before its new files are mirrored (step 12); applying them by hand (step 11) is the fallback when that deploy's `migrations` step fails.
- **Re-running the shared deployment** is safe: `bootstrap-host` skips every step whose outcome already holds. Set `SHARED_SUBSCRIPTION_ID` and `SHARED_ADMIN_SOURCE_PREFIX` first (step 3.3); the password comes from `vm-admin-password` in `kv-dm-shared`.
- **Your home IP address changed**: set `SHARED_ADMIN_SOURCE_PREFIX` to the new IPv4 address with `/32` (step 3.3) and re-run the shared deployment.
- **Re-running the DM Auth deployment** rewrites the SPA's `web.config`, resets the six API variables, and removes any other variable on the `DMAuthApi` pool (step 8). It creates no duplicate pool, site, binding, login or user, and updates the staging storage, the role grants and the federated credential in place.
- **Changing a host name**: edit `infra/dmauth.bicepparam` through a pull request, add the DNS record, and re-run the DM Auth deployment. The bootstrap adds the new port-80 binding and keeps the old one: it never removes a binding, which is also why win-acme's 443 bindings survive a redeploy. Remove stale bindings by hand on the VM, for example:

  ```powershell
  & "$env:windir\System32\inetsrv\appcmd.exe" set site /site.name:DMAuthApi "/-bindings.[protocol='http',bindingInformation='*:80:<old-apiHostName>']"
  ```

  Then run win-acme for the new name (step 10.2), and remove the old `https` binding the same way. For a new API host name, set the repository variable `VITE_API_BASE_URL` to the new origin (step 15.4) and start `CI/CD` again by hand on `main` (step 12): its job `Package the SPA` refuses a variable that does not match `apiHostName` (step 13). A new API host name is a new issuer: existing tokens stop validating and client applications must be updated.
- **Patching**: Windows updates install automatically (`patchMode: 'AutomaticByOS'` in `infra/modules/shared-vm.bicep`). SQL Server updates, the Hosting Bundle and win-acme are yours to keep current.
- **Backups**: nothing backs up the `DMAuth` database for you. Schedule `BACKUP DATABASE [DMAuth]` on the VM (for example with Task Scheduler and `Invoke-Sqlcmd`) and copy the backups off the VM.
