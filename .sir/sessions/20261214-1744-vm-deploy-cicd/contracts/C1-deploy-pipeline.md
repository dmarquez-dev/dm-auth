<!-- frozen: 20261214-1744-vm-deploy-cicd, Gate 2 -->

# C1 Deploy pipeline: staging storage, identities, Run Command, VM-side deploy script

Declarations only. Every literal below is fixed for the session; a file that needs one carries it verbatim, because no
import mechanism exists between Bicep, GitHub workflow YAML, PowerShell and the runbook. Each owning task's criteria
check its own copy against this file.

## C1.1 Fixed resource names (owners: T2 declares the Azure resources in Bicep, T5 and T6 name the Run Command resources; consumers: T4, T5, T6, T7)

| Name | Value |
|---|---|
| Staging storage account | `stdmauthdeploy` (resource group `rg-dmauth`, region: the `location` parameter of `infra/dmauth.bicep`) |
| Staging container | `deploy-packages` |
| Blob endpoint | `https://stdmauthdeploy.blob.core.windows.net` |
| VM / its resource group | `vm-shared` / `rg-shared` (unchanged) |
| GitHub OIDC identity | `id-dmauth-api-github` in `rg-dmauth` (unchanged) |
| Federated credential resource name | `github-main` (unchanged name; see C1.3) |
| Managed Run Command resources for deploys | `deploy-dmauth-api`, `deploy-dmauth-spa` (children of `vm-shared`) |

`stdmauthdeploy` answered `nameAvailable: true` to `az storage account check-name` on 2026-12-14; it is not reserved.

## C1.2 Staging storage properties (owner: T2)

| Property | Value |
|---|---|
| `kind` / `sku.name` | `StorageV2` / `Standard_LRS` |
| `allowBlobPublicAccess` | `false` |
| `allowSharedKeyAccess` | `false` |
| `minimumTlsVersion` | `TLS1_2` |
| `supportsHttpsTrafficOnly` | `true` |
| Container `publicAccess` | `None` |
| Lifecycle management policy | one enabled rule: block blobs whose name starts `deploy-packages/` are deleted when `daysAfterModificationGreaterThan` is `7` |

## C1.3 OIDC federated credential (owner: T2; consumers: T5, T6 jobs; T7 runbook)

- `infra/dmauth.bicep` parameter `githubFederatedSubject` defaults to `repo:dmarquez-dev/dm-auth:environment:production`.
- Issuer `https://token.actions.githubusercontent.com` and audience `api://AzureADTokenExchange` are unchanged.
- The credential keeps the resource name `github-main`, so redeploying `infra/dmauth.bicep` updates the existing
  credential in place; a renamed resource would leave the branch-subject credential behind under incremental mode.
- Consequence consumers rely on: only a job that declares `environment: production` can sign in as the identity.

## C1.4 Role grants (owner: T2; every grant is a Bicep resource reached from `infra/dmauth.bicep`)

| Id | Principal | Role | Scope |
|---|---|---|---|
| G1 | `id-dmauth-api-github` (its `principalId`) | Storage Blob Data Contributor, `ba92f5b4-2d11-453d-a403-e96b0029c9fe` | the container `deploy-packages` |
| G2 | `vm-shared`'s system-assigned identity | Storage Blob Data Reader, `2a2b9908-6ea1-4ae2-8e65-a410df84e7d1` | the container `deploy-packages` |
| G3 | `id-dmauth-api-github` | custom role `DM Auth VM Run Command Operator` (C1.5) | the `vm-shared` resource |

- Every assignment sets `principalType: 'ServicePrincipal'` and a deterministic name `guid(<scope id>, <principalId>, <roleDefinitionId>)`.
- No other role assignment to either principal is added by this session. The two existing VM-identity Key Vault
  assignments in `infra/modules/dmauth-keyvault.bicep` are unchanged.

## C1.5 Custom role `DM Auth VM Run Command Operator` (owner: T2)

- Resource `Microsoft.Authorization/roleDefinitions`, deterministic name (a `guid(...)` over the `rg-shared` resource group id and the role name).
- `assignableScopes`: exactly the `rg-shared` resource group id.
- `actions`: exactly `Microsoft.Compute/virtualMachines/read`, `Microsoft.Compute/virtualMachines/runCommands/read`,
  `Microsoft.Compute/virtualMachines/runCommands/write`. `notActions`, `dataActions`, `notDataActions`: empty.
- Reason it is custom: Microsoft Learn ("Run scripts in your Windows VM by using managed Run Commands", Limiting access)
  names Virtual Machine Contributor as the built-in role that can run a managed Run Command, and that role carries
  `Microsoft.Compute/virtualMachines/*`. The runCommands operations above are the three `az provider operation show
  --namespace Microsoft.Compute` lists for `virtualMachines/runCommands` (read, write, delete); delete is not granted.

## C1.6 Package and blob naming (owners: T5 API, T6 SPA)

- Package: a zip archive with the payload at the archive root, no enclosing folder. API: the output of
  `dotnet publish src/DMAuth.Web/DMAuth.Web.csproj -c Release` (holds `web.config` and `DMAuth.Web.dll` at the root).
  SPA: the contents of `src/DMAuth.Client/dist` (holds `index.html` at the root; holds no `web.config`).
- Blob name: `api/<github.sha>-<github.run_id>-<github.run_attempt>.zip` or `spa/<github.sha>-<github.run_id>-<github.run_attempt>.zip`.
  Unique per run attempt, so every deploy changes the Run Command's parameters.
- Package URL passed to the VM: `https://stdmauthdeploy.blob.core.windows.net/deploy-packages/<blob name>`.
- Package digest passed to the VM: the lowercase hex SHA-256 of the zip the workflow uploaded.

## C1.7 GitHub inputs (created by the user from runbook steps, owner of the documentation: T7; consumers: T5, T6)

| Kind | Name | Value / note |
|---|---|---|
| Environment | `production` | deployment branch policy: `main` only |
| Environment secret | `AZURE_CLIENT_ID` | the `githubIdentityClientId` output of the `dm-auth` deployment |
| Environment secret | `AZURE_TENANT_ID` | tenant id |
| Environment secret | `AZURE_SUBSCRIPTION_ID` | subscription id |
| Repository variable | `VITE_API_BASE_URL` | `https://api.auth.dmauth.dev` |
| Secrets to delete | `AZUREAPPSERVICE_CLIENTID_537D9E5F1EE048D0B1505C1F381C64B5`, `AZUREAPPSERVICE_TENANTID_AE29853AC964491192F2F619290DB652`, `AZUREAPPSERVICE_SUBSCRIPTIONID_9140CA4C482D479FA7C5CEAE4AA4961D`, `AZURE_STATIC_WEB_APPS_API_TOKEN_PURPLE_ISLAND_0B65CA11E` | names as the deleted workflows used them |

## C1.8 Deploy workflows (owners: T5 `deploy-api.yml`, T6 `deploy-spa.yml`; consumer: T7)

| Property | API | SPA |
|---|---|---|
| File | `.github/workflows/deploy-api.yml` | `.github/workflows/deploy-spa.yml` |
| `name:` | `Deploy API` | `Deploy SPA` |
| Triggers | `push` to `main`; `workflow_dispatch` | same |
| `concurrency.group` / `cancel-in-progress` | `deploy-api` / `false` | `deploy-spa` / `false` |
| Run Command resource | `deploy-dmauth-api` | `deploy-dmauth-spa` |
| `Target` parameter | `Api` | `Spa` |

- The two groups differ on purpose: a concurrency group holds at most one pending run and cancels an older pending one,
  so a shared group would let an SPA push cancel a pending API deploy.
- The job that signs in to Azure declares `environment: production`, `permissions: id-token: write, contents: read`,
  and `if: github.ref == 'refs/heads/main'`.
- Sign-in: `azure/login` with `client-id`, `tenant-id`, `subscription-id` from `secrets.AZURE_CLIENT_ID`,
  `secrets.AZURE_TENANT_ID`, `secrets.AZURE_SUBSCRIPTION_ID`; no client secret.
- Upload: `az storage blob upload --auth-mode login --account-name stdmauthdeploy --container-name deploy-packages`.
- Run: `az vm run-command create` with these arguments and no others that change execution:

| Argument | Value |
|---|---|
| `--resource-group` / `--vm-name` | `rg-shared` / `vm-shared` |
| `--name` | the Run Command resource above |
| `--location` | read in the same job from `az vm show --resource-group rg-shared --name vm-shared --query location --output tsv` |
| `--script` | `@infra/scripts/deploy-dmauth.ps1` (the Azure CLI loads an argument from a file given as `@<path>`), from a checkout of the commit being deployed |
| `--parameters` | `Target=<Api or Spa>` `PackageUrl=<C1.6 URL>` `PackageSha256=<C1.6 digest>` |
| `--async-execution` | `false` |
| `--timeout-in-seconds` | a value of at most `1800` |

- Outcome: the workflow reads `az vm run-command show --resource-group rg-shared --vm-name vm-shared --name <resource>
  --instance-view` and the step fails unless `instanceView.executionState` is `Succeeded` and `instanceView.exitCode`
  is `0`; it prints `instanceView.output` and `instanceView.error` either way.
  Reason: `az vm run-command create` in Azure CLI 2.84.0 has no option for `treatFailureAsDeploymentFailure`
  (`az vm run-command create -h | grep -c -i treat` printed 0 on 2026-12-14), and Microsoft Learn (same page, REST
  notes) says that with it false "ProvisioningState would only reflect whether the run command was run or not by the
  extensions platform. It would not indicate whether the script failed".

## C1.9 VM-side deploy script `infra/scripts/deploy-dmauth.ps1` (owner: T4; caller: T5, T6 through C1.8)

### Execution context

Delivered inline by a managed Run Command; runs as LocalSystem under Windows PowerShell 5.1 on `vm-shared`. The file
is ASCII only. Run Command passes parameters as `-Name value` arguments.

### Parameters

| Name | Type | Mandatory | Valid values (checked in step `parameters`, not by parameter attributes) |
|---|---|---|---|
| `Target` | `[string]` | yes | `Api` or `Spa`, ordinal case-sensitive |
| `PackageUrl` | `[string]` | yes | an absolute `https` URI whose host ends in `.blob.core.windows.net` |
| `PackageSha256` | `[string]` | yes | exactly 64 hexadecimal characters |

### Output and exit protocol

- Each completed step writes one line `[OK] <step>` (optionally `[OK] <step> (<detail>)`).
- A failure writes one line `[FAIL] <step>: <reason>` with the reason on one line, and the script exits `1`.
- The last line of a successful run is `[OK] deploy-dmauth`, and the script exits `0`.
- No other line reaches the script's output stream: robocopy, archive and download output go to a log file under
  `C:\ProgramData\DMBootstrap` or nowhere. No access token is ever written anywhere.

### Steps, in this order

| Step | Effect | Fails when |
|---|---|---|
| `parameters` | validates the three parameters; touches nothing on the machine | any value is invalid |
| `startup` | requires `C:\ProgramData\DMBootstrap` to exist; never creates it; recreates the staging folder `C:\ProgramData\DMBootstrap\deploy\<api or spa>` inside it | the folder is absent |
| `download` | sets TLS 1.2 for the session; gets a token from IMDS `http://169.254.169.254/metadata/identity/oauth2/token?api-version=2018-02-01&resource=https://storage.azure.com/` with header `Metadata: true`; GETs `PackageUrl` with `Authorization: Bearer <token>` and `x-ms-version: 2020-04-08` into the staging folder | IMDS or the blob request fails, or the file is empty |
| `verify` | compares the file's SHA-256 with `PackageSha256` by `[string]::Equals(..., [System.StringComparison]::OrdinalIgnoreCase)` | the digests differ |
| `extract` | extracts the zip into the staging folder | the archive is unreadable |
| `api site` (Target `Api`) | stops app pool `DMAuthApi`, waits for it to stop, mirrors the extracted files into `C:\inetpub\dmauth\api`, starts the pool, waits for it to start | stop, copy (robocopy exit code 8 or above) or start fails |
| `spa site` (Target `Spa`) | requires `C:\inetpub\dmauth\spa\web.config`; copies every extracted file except any `web.config` into `C:\inetpub\dmauth\spa` without deleting anything there, `index.html` last; then confirms `web.config`'s SHA-256 is unchanged | `web.config` is absent before the copy, a copy fails (robocopy exit code 8 or above), or `web.config` changed |
| `deploy-dmauth` | final line | never |

### Guarantees callers rely on

- The script never writes IIS configuration: no `CommitChanges`, no `environmentVariables` collection, no `appcmd set`.
  Stopping and starting a pool is a runtime operation. The `DMAuthApi` pool's environment variables are therefore never written.
- The script never writes, replaces or deletes `C:\inetpub\dmauth\spa\web.config`.
- After `api site` has stopped the pool, any later failure attempts to start the pool before exiting `1`.
- No stored credential, account key or SAS is used or accepted; the VM's system-assigned identity is the only credential.

## C1.10 API origin check input (owner of the file: T2; consumer: T6)

`infra/dmauth.bicepparam` carries exactly one line of the form `param apiHostName = '<host>'` (single quotes, one
space each side of `=`), and `<host>` is `api.auth.dmauth.dev`. This is the host `bootstrap-dmauth` writes into the
SPA's CSP `connect-src` as `https://<apiHostName>`.
