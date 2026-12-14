<!-- frozen: 20261210-1908-azure-infra-bicep, Gate 2 -->

# C1 - Shared hosting: `infra/shared.bicep` and the host bootstrap

Producer: T1. Consumers: T2 (references the VM and workspace by name; its bootstrap relies on
C1.5), T3 (runbook and ADR use these names, parameters, outputs and guarantees).

Clauses tagged **[E3]** or **[E4]** were settled by Gate 2 decisions E3 (SQL Server source:
SQL Server 2025 Express installed by the bootstrap on the Windows Server 2022 Azure Edition image)
and E4 (hostnames and TLS: two host names under the user's own domain, 443 by SNI on one public
IP, Let's Encrypt via win-acme).

## C1.1 Template entry point

- File `infra/shared.bicep`, `targetScope = 'subscription'`. Creates the resource group, then
  deploys its resources through one or more modules under `infra/modules/`, each named
  `shared-*.bicep`. Every `shared-*.bicep` module is reachable from `infra/shared.bicep`.
- Each `param` is declared on a line of its own that begins with `param`. A module parameter that
  carries a top-level parameter keeps the top-level name.
- Parameters, exactly (name, type, default; "none" = no default, value required):

| Name | Type | Default |
|---|---|---|
| `location` | string | `westus2` |
| `resourceGroupName` | string | `rg-shared` |
| `vmName` | string | `vm-shared` |
| `vmSize` | string | `Standard_B2s` |
| `adminUsername` | string | none |
| `adminPassword` | string, `@secure()` | none |
| `adminSourceAddressPrefix` | string | none |
| `publicIpDnsLabel` | string | none |
| `logAnalyticsWorkspaceName` | string | `log-shared` |

- Outputs, exactly, all `string`: `resourceGroupName`, `vmName`, `vmPrincipalId` (the VM's
  system-assigned identity principal id), `publicIpAddress`, `publicIpFqdn`,
  `logAnalyticsWorkspaceId`.

## C1.2 Parameter file

- File `infra/shared.bicepparam`, `using 'shared.bicep'`.
- `adminPassword` is assigned only as `readEnvironmentVariable('SHARED_VM_ADMIN_PASSWORD')` and
  `adminSourceAddressPrefix` only as `readEnvironmentVariable('SHARED_ADMIN_SOURCE_PREFIX')`, each
  with no default argument, so neither value is ever in the repository and compiling the file
  without the variable set fails with BCP427.
- `adminUsername` and `publicIpDnsLabel` are literal values in the file.

## C1.3 Resources in `rg-shared` (names are fixed)

| Resource | Name | Declared properties consumers rely on |
|---|---|---|
| Log Analytics workspace | `logAnalyticsWorkspaceName` (default `log-shared`) | SKU `PerGB2018` |
| Network security group | `nsg-shared` | inbound allow rules exactly: TCP 80 from `*`; TCP 443 from `*`; TCP 3389 from `adminSourceAddressPrefix`. No other inbound allow rule. **[E4]** |
| Virtual network / subnet | `vnet-shared` / `snet-hosting` | NSG `nsg-shared` associated with the subnet or the NIC |
| Public IP | `pip-shared` | SKU Standard, IPv4, allocation Static, `dnsSettings.domainNameLabel` = `publicIpDnsLabel`. One public IP. **[E4]** |
| Network interface | `nic-<vmName>` | one IP configuration on `snet-hosting` with `pip-shared` |
| Virtual machine | `vmName` (default `vm-shared`) | image `MicrosoftWindowsServer:WindowsServer:2022-datacenter-azure-edition:latest` **[E3]**; size `vmSize`; OS disk `StandardSSD_LRS`; identity `SystemAssigned`; admin credentials from `adminUsername` / `adminPassword` |
| VM managed Run Command | `bootstrap-host` (child of the VM) | `source.script` is the text of `infra/scripts/bootstrap-host.ps1` loaded at compile time; `treatFailureAsDeploymentFailure: true`; synchronous (no `asyncExecution: true`); no `parameters` and no `protectedParameters` |

No resource of any type outside those listed (child types `virtualNetworks/subnets` and
`networkSecurityGroups/securityRules` excepted) and no `Microsoft.Web/*` or `Microsoft.Sql/*` type.

## C1.4 Bootstrap delivery

The host bootstrap is delivered by a managed Run Command (`Microsoft.Compute/virtualMachines/runCommands`)
with the script inlined at compile time, not by the Custom Script Extension. The script runs on
the VM under Windows PowerShell 5.1 as LocalSystem.

## C1.5 Host bootstrap guarantees (`infra/scripts/bootstrap-host.ps1`)

Inputs: a `param()` block whose parameters are all optional with defaults; no parameter carries a
secret. At least `DotNetChannel` (default `10.0`) and `SqlInstanceName` (default `SQLEXPRESS`).

On exit code 0 the VM has, in this order of installation:

1. **IIS**: Windows feature `Web-Server` with its management tools.
2. **IIS URL Rewrite 2.1**: installed from
   `https://download.microsoft.com/download/1/2/8/128E2E22-C1B9-44A4-BE2A-5859ED1D4592/rewrite_amd64_en-US.msi`
   after its Authenticode signature verifies as Valid and issued to Microsoft Corporation.
3. **ASP.NET Core Hosting Bundle, channel `DotNetChannel`**: resolved from
   `https://builds.dotnet.microsoft.com/dotnet/release-metadata/<DotNetChannel>/releases.json`:
   the release whose `release-version` equals the document's `latest-release`, its
   `aspnetcore-runtime` file named `dotnet-hosting-win.exe`; downloaded from that file's `url`
   and run only when its SHA-512 equals that file's `hash`. Installed after IIS, so the ASP.NET
   Core Module V2 registers with IIS; IIS is restarted after an install. No `current`
   permalink is used: `dotnetcore-current` resolves to the newest major version, which on
   2026-12-10 is 11.0.1 (releases-index.json), and a `net10.0` application does not run on it.
4. **SQL Server 2025 Express** (Gate 2 decision E3): the web installer
   `https://download.microsoft.com/download/ffd82b4c-9955-47c0-8efe-6290f7795cf6/SQL2025-SSEI-Expr.exe`
   (the target of `https://aka.ms/sql2025express`, read 2026-12-10) is downloaded, and run only
   after its Authenticode signature verifies as Valid and issued to Microsoft Corporation; it
   obtains the Express installation media unattended, and the media's setup installs the
   instance unattended. Every installer the script runs passes the same signature check. Named instance
   `SqlInstanceName` (`SQLEXPRESS`), Database Engine only, Windows authentication only (no SQL
   authentication, no `sa` password), sysadmins `BUILTIN\Administrators` and
   `NT AUTHORITY\SYSTEM`. After install the script reads `SERVERPROPERTY('ProductMajorVersion')`
   and `SERVERPROPERTY('Edition')` and fails unless they are `17` and an Express edition.
   SQL Server 2025 Express supports Windows Server 2022 Datacenter: Azure Edition and allows a
   50 GB relational database (Microsoft Learn, SQL Server 2025 hardware and software
   requirements; editions and supported features of SQL Server 2025).
   No TCP listener or firewall rule is required: the API connects locally.

Idempotency: every step first checks whether its outcome already holds and skips the install when
it does (URL Rewrite: `%SystemRoot%\System32\inetsrv\rewrite.dll` exists; Hosting Bundle:
`%ProgramFiles%\dotnet\shared\Microsoft.AspNetCore.App\<latest-release>` exists; SQL: the
`MSSQL$<SqlInstanceName>` service exists). Re-running the script on a finished VM installs nothing
and exits 0.

Reboot: an installer exit code 3010 counts as success; the script then writes one line
`REBOOT-REQUIRED` to its output and still exits 0.

Errors: any failed download, signature check, hash check, installer exit code other than 0 or
3010, or post-install check writes one line `[FAIL] <step>: <reason>` and exits 1, which fails
the deployment through `treatFailureAsDeploymentFailure`. Each step that succeeds writes
`[OK] <step>`.

Log: the script writes a transcript to `C:\ProgramData\DMBootstrap\bootstrap-host.log`.

Text: the script is ASCII only (the Run Command and Windows PowerShell 5.1 misread non-ASCII
characters in a BOM-less script) and parses without error under the Windows PowerShell 5.1
parser.

## C1.6 Names the runbook and ADR use

`rg-shared`, `vm-shared`, `pip-shared`, `nsg-shared`, `log-shared`, Run Command `bootstrap-host`,
log `C:\ProgramData\DMBootstrap\bootstrap-host.log`, the `REBOOT-REQUIRED` marker, environment
variables `SHARED_VM_ADMIN_PASSWORD` and `SHARED_ADMIN_SOURCE_PREFIX`, SQL instance
`.\SQLEXPRESS`.
