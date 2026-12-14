<!-- frozen: 20261210-1908-azure-infra-bicep, Gate 2 -->

# C2 - DM Auth: `infra/dmauth.bicep` and the DM Auth site bootstrap

Producer: T2. Consumer: T3 (runbook and ADR use these names, parameters, outputs and guarantees).
T2 consumes C1.1 names (`rg-shared`, `vm-shared`, `log-shared`) and C1.5 guarantees.

Clauses tagged **[E3]** or **[E4]** were settled by Gate 2 decisions E3 (SQL Server 2025
Express, instance `SQLEXPRESS`) and E4 (two host names under the user's own domain, 443 by SNI,
Let's Encrypt via win-acme).

## C2.1 Template entry point

- File `infra/dmauth.bicep`, `targetScope = 'subscription'`. Creates `rg-dmauth`, deploys DM
  Auth's resources into it through modules under `infra/modules/` named `dmauth-*.bicep`, and
  deploys the `bootstrap-dmauth` Run Command onto the shared VM through a `dmauth-*.bicep` module
  scoped to the shared resource group. Every `dmauth-*.bicep` module is reachable from
  `infra/dmauth.bicep`.
- The shared VM and workspace are read as `existing` resources by name in the shared resource
  group; the VM's principal id comes from the existing VM's `identity.principalId`. No output of
  `shared.bicep` is passed in by hand.
- Each `param` is declared on a line of its own that begins with `param`. A module parameter that
  carries a top-level parameter keeps the top-level name.
- Parameters, exactly:

| Name | Type | Default |
|---|---|---|
| `location` | string | `westus2` |
| `resourceGroupName` | string | `rg-dmauth` |
| `sharedResourceGroupName` | string | `rg-shared` |
| `sharedVmName` | string | `vm-shared` |
| `sharedLogAnalyticsWorkspaceName` | string | `log-shared` |
| `keyVaultName` | string | `kv-dmauth` |
| `appInsightsName` | string | `appi-dmauth` |
| `githubIdentityName` | string | `id-dmauth-api-github` |
| `githubFederatedSubject` | string | `repo:dmarquez-dev/dm-auth:ref:refs/heads/main` |
| `spaHostName` | string | none **[E4]** |
| `apiHostName` | string | none **[E4]** |
| `jwtAudience` | string | `https://${apiHostName}` |

- Outputs, exactly, all `string`: `resourceGroupName`, `keyVaultName`, `keyVaultUri`,
  `dataProtectionKeyId` (the key's versionless `keyUri`, `https://<vault>.vault.azure.net/keys/dataprotection`),
  `githubIdentityClientId`.

## C2.2 Parameter file

- File `infra/dmauth.bicepparam`, `using 'dmauth.bicep'`. It holds no secret: every value is a
  literal or omitted to take the default. `spaHostName` and `apiHostName` are literal host names;
  until the user's domain is known they are the RFC 2606 placeholders `auth.example.com` and
  `api.auth.example.com`, which the runbook replaces before the first deployment. **[E4]**

## C2.3 Resources in `rg-dmauth`

| Resource | Name | Declared properties consumers rely on |
|---|---|---|
| Key Vault | `keyVaultName` | SKU `standard`; `enableRbacAuthorization: true`; `enableSoftDelete: true`; `softDeleteRetentionInDays: 90`; `enablePurgeProtection` not declared (omitted, so purge stays possible) |
| Key Vault key | `dataprotection` | RSA, 2048 bits, key operations `wrapKey` and `unwrapKey`; protects the Data Protection key ring (`KeyVault:DataProtectionKeyId`) |
| Key Vault secret | `ConnectionStrings--DmAuth` | value exactly `Server=.\SQLEXPRESS;Database=DMAuth;Trusted_Connection=True;TrustServerCertificate=True` **[E3]** |
| Key Vault secret | `ConnectionStrings--ApplicationInsights` | value: the Application Insights resource's connection string |
| Application Insights | `appInsightsName` | kind `web`, `Application_Type: web`, workspace-based on the shared workspace `log-shared` |
| User-assigned identity | `githubIdentityName` | GitHub OIDC identity for the CI/CD session |
| Federated identity credential | `github-main` (child of the identity) | issuer `https://token.actions.githubusercontent.com`; audiences exactly `api://AzureADTokenExchange`; subject `githubFederatedSubject` |
| Role assignment | deterministic `guid(...)` name | principal: the shared VM's system-assigned identity; role `Key Vault Secrets User` (`4633458b-17de-408a-b874-0445c86b69e6`); scope: the vault |
| Role assignment | deterministic `guid(...)` name | principal: the shared VM's system-assigned identity; role `Key Vault Crypto Service Encryption User` (`e147488a-f6f5-4113-8e2d-b22465e65bf6`); scope: the key `dataprotection` |

- Exactly those two role assignments. The GitHub OIDC identity has **no** role assignment.
- The template does **not** create `Jwt--RsaPrivateKeyPem`; the runbook seeds it.
- No `Microsoft.Web/*` or `Microsoft.Sql/*` resource.

## C2.4 Resource in `rg-shared`

| Resource | Name | Declared properties consumers rely on |
|---|---|---|
| VM managed Run Command | `bootstrap-dmauth` (child of `sharedVmName`) | `source.script` is the text of `infra/scripts/bootstrap-dmauth.ps1` loaded at compile time; `treatFailureAsDeploymentFailure: true`; synchronous; no `protectedParameters`. Deleting `rg-dmauth` does not delete it. |

## C2.5 DM Auth site bootstrap guarantees (`infra/scripts/bootstrap-dmauth.ps1`)

Runs under Windows PowerShell 5.1 as LocalSystem on a VM where C1.5 holds. Receives host names,
the vault URI, the key identifier, the audience and the SPA `web.config` template; none is a
secret.

Prerequisites: if IIS, the ASP.NET Core Module V2, IIS URL Rewrite or the `MSSQL$SQLEXPRESS`
service is absent, the script writes `[FAIL] prerequisites: <what is missing>` and exits 1.

On exit code 0:

1. **App pools** `DMAuthApi` and `DMAuthSpa`: .NET CLR version "No Managed Code"
   (`managedRuntimeVersion` empty), identity `ApplicationPoolIdentity`, `loadUserProfile` true.
2. **API environment variables**, on the `DMAuthApi` app pool's `environmentVariables`
   collection in `applicationHost.config` (so an API deployment, which replaces the site's
   `web.config`, never removes them), exactly these six names:

| Name | Value |
|---|---|
| `ConnectionStrings__KeyVault` | the `keyVaultUri` output |
| `KeyVault__DataProtectionKeyId` | the `dataProtectionKeyId` output |
| `Jwt__Issuer` | `https://<apiHostName>` **[E4]** |
| `Jwt__Audience` | `jwtAudience` |
| `Cors__AllowedOrigins__0` | `https://<spaHostName>` **[E4]** |
| `Client__BaseUrl` | `https://<spaHostName>` **[E4]** |

   `OAuth__ClientIdPrefix` is not set: `src/DMAuth.Web/appsettings.json` supplies `dmauth_`.
3. **Sites**: `DMAuthApi`, physical path `C:\inetpub\dmauth\api`, app pool `DMAuthApi`;
   `DMAuthSpa`, physical path `C:\inetpub\dmauth\spa`, app pool `DMAuthSpa`. Each has an `http`
   binding on port 80 with its host name (`apiHostName`, `spaHostName`). The script creates no
   `https` binding and never removes one: HTTPS bindings (port 443, SNI) and certificates are
   added by the runbook's win-acme step, and a re-run leaves them in place. **[E4]**
4. **HTTP to HTTPS**: on both sites a request over `http` is redirected permanently to the same
   host and path over `https`, except paths under `/.well-known/acme-challenge/`. For
   `DMAuthSpa` the rule lives in its `web.config` (C2.6); for `DMAuthApi` it lives in a
   `<location path="DMAuthApi">` section of `applicationHost.config`, because an API deployment
   replaces the site's `web.config`.
5. **SPA `web.config`**: `C:\inetpub\dmauth\spa\web.config` is the template of C2.6 with every
   `__API_ORIGIN__` replaced by `https://<apiHostName>`, rewritten on every run.
6. **Database**: database `DMAuth` exists on `.\SQLEXPRESS`; login `[IIS APPPOOL\DMAuthApi]`
   `FROM WINDOWS` exists; database user for that login exists in `DMAuth` and is a member of
   `db_datareader` and `db_datawriter` and of no other role. The script creates no table: the
   schema comes from the runbook's migration step. Port 1433 is never opened.

Idempotency: re-running on a configured VM changes nothing except rewriting the SPA `web.config`
and resetting the six environment variables to the values passed; it creates no duplicate pool,
site, binding, login, user or role membership. Errors: `[FAIL] <step>: <reason>` and exit 1;
success lines `[OK] <step>`. Log: transcript at
`C:\ProgramData\DMBootstrap\bootstrap-dmauth.log`. ASCII only; parses without error under the
Windows PowerShell 5.1 parser.

## C2.6 SPA `web.config` template (`infra/iis/dmauth-spa.web.config`)

- Well-formed XML. The token `__API_ORIGIN__` appears exactly once, in the
  `Content-Security-Policy` value's `connect-src`.
- `system.webServer/httpProtocol/customHeaders` carries the four headers of
  `src/DMAuth.Client/staticwebapp.config.json` `globalHeaders` with values identical to those,
  except that the CSP's `https://app-dmauth-api.azurewebsites.net` is `__API_ORIGIN__`.
- `system.webServer/rewrite/rules` carries the SPA fallback of that file's
  `navigationFallback`: a request that matches no file and is not under `/assets/` is rewritten
  to `/index.html`; and the HTTP to HTTPS redirect of C2.5 item 4.
- `src/DMAuth.Client/staticwebapp.config.json` is not changed.

## C2.7 Names the runbook and ADR use

`rg-dmauth`, `kv-dmauth`, key `dataprotection`, secrets `ConnectionStrings--DmAuth`,
`ConnectionStrings--ApplicationInsights` (template-created) and `Jwt--RsaPrivateKeyPem`
(runbook-seeded), `appi-dmauth`, `id-dmauth-api-github`, credential `github-main`, outputs of
C2.1, Run Command `bootstrap-dmauth`, sites and pools `DMAuthApi` / `DMAuthSpa`, paths
`C:\inetpub\dmauth\api` and `C:\inetpub\dmauth\spa`, database `DMAuth`, login
`IIS APPPOOL\DMAuthApi`, log `C:\ProgramData\DMBootstrap\bootstrap-dmauth.log`.
