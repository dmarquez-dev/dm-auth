# Azure infrastructure as Bicep

Rebuild DM Auth's Azure environment from the repository: Bicep for a shared Windows VM (IIS and SQL Server Express) in `rg-shared` and DM Auth's own resources in a fresh `rg-dmauth`, the bootstrap scripts that configure the VM, ADR-011, and the deployment runbook.

## Context

Production today is hand-built in `rg-dmauth` (westus2): App Service `app-dmauth-api` on `asp-dmauth-api`, Static Web App `dm-auth-web`, `sql-dmauth`/`db-dmauth`, `kv-dmauth`, `appi-dmauth` with `log-dmauth`, and the GitHub OIDC identity `id-dmauth-api-github` (`az resource list --resource-group rg-dmauth`, 2026-12-10). None of it is codified. At Gate 1 the user chose one shared Windows VM for the IIS sites and SQL Server of DM Auth and DM Fitness, Key Vault and Application Insights kept as Azure services, and an empty start (discussion D3 to D11). This is the first of two sessions; the second retools CI/CD for IIS.

## Definition of done

- [ ] DoD1 `infra/shared.bicep` and `infra/shared.bicepparam` compile with no error and no compiler or linter warning.
- [ ] DoD2 No secret and no admin IP address is committed: the VM admin password and the RDP source prefix are read from environment variables in the parameter file, and no parameter file or script holds a secret.
- [ ] DoD3 `infra/shared.bicep` declares exactly the C1 interface and the C1.3 resources: `rg-shared`, VNet and subnet, an NSG allowing TCP 80 and 443 from anywhere and 3389 only from the admin prefix, one Standard static public IP with a DNS label, the NIC, a Windows Server 2022 VM (`Standard_B2s`, StandardSSD OS disk, system-assigned identity), and the `log-shared` workspace.
- [ ] DoD4 `infra/scripts/bootstrap-host.ps1`, delivered by the `bootstrap-host` Run Command, installs IIS, URL Rewrite 2.1, the .NET 10 Hosting Bundle (hash-checked) and SQL Server 2025 Express with Windows authentication only, idempotently, with the C1.5 failure, reboot and log protocol, parsing under Windows PowerShell 5.1, ASCII only.
- [ ] DoD5 `infra/dmauth.bicep` and `infra/dmauth.bicepparam` compile with no error and no compiler or linter warning.
- [ ] DoD6 `infra/dmauth.bicep` declares exactly the C2 interface and the C2.3 resources: an RBAC Key Vault with the `dataprotection` RSA key and the two template-created secrets, workspace-based Application Insights on `log-shared`, the OIDC identity and its federated credential, and exactly two role assignments for the VM identity (Key Vault Secrets User on the vault, Key Vault Crypto Service Encryption User on the key), with none for the OIDC identity and no App Service, Azure SQL or Static Web Apps resource.
- [ ] DoD7 `infra/scripts/bootstrap-dmauth.ps1`, delivered by the `bootstrap-dmauth` Run Command, creates the `DMAuthApi` and `DMAuthSpa` app pools and sites with port-80 host-name bindings, sets the six API environment variables on the API app pool, redirects HTTP to HTTPS except ACME challenges, and creates database `DMAuth` with a Windows login for the API app pool, idempotently, per C2.5.
- [ ] DoD8 The Static Web Apps security headers and SPA fallback are carried by `infra/iis/dmauth-spa.web.config`, with only the API origin templated, and the bootstrap writes it to the SPA site.
- [ ] DoD9 `docs/deployment.md` is the runbook: prerequisites, the outage warning before the teardown, the teardown and purge, what-if then deploy in order, DNS and certificates, secret seeding without printing the key, the API settings, migrations, a manual first deployment, and post-deploy checks.
- [ ] DoD10 README's Deployment section is a short pointer to the runbook, and README no longer describes App Service or Azure SQL.
- [ ] DoD11 ADR-011 is appended to `docs/architecture-decisions.md` in the file's format, recording the VM hosting decision with sourced prices, its consequences and the alternatives, with ADR-001 to ADR-010 untouched.
- [ ] DoD12 No file under `src/`, `tests/` or `.github/` changes in this session, `src/DMAuth.Client/staticwebapp.config.json` included.
- [ ] DoD13 After merge, the user runs the runbook: what-if, deployment, teardown of the old `rg-dmauth`, certificates, first deployment and post-deploy checks.

## Scope

Bicep templates, modules and parameter files under `infra/`; the two bootstrap scripts under `infra/scripts/`; the SPA `web.config` template under `infra/iis/`; `docs/deployment.md`; ADR-011; README's Deployment and Configuration text that names App Service or Azure SQL.

### Not in scope

- Running any `az deployment`, creating or deleting any Azure resource (discussion D8). The post-merge runbook steps are carried to `.sir/backlog.md` as one row at Gate 3 (DoD13).
- Any change under `src/`, `tests/` or `.github/`: no application code, no change to `staticwebapp.config.json`, no workflow change (DoD12).
- CI/CD for IIS, retiring the App Service and Static Web Apps workflows, GitHub environments and concurrency, pinning actions to SHAs, and new roles and GitHub secrets for the OIDC identity: the CI/CD session (discussion D13).
- DM Fitness resources; `rg-shared` only leaves room for them.
- README's claim that session cookies are `SameSite=Strict` (README.md:520 at aa9c627; Program.cs sets `SameSiteMode.None`): offered for the backlog at Gate 3.
- The backlog rows on forwarded headers behind App Service, rate-limit counters under App Service scale-out, and `Client__BaseUrl` on App Service (discussion D15): re-worded or closed at Gate 3 against the VM layout; no task edits `.sir/backlog.md`.

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| Which SQL Server does the VM run? | Windows Server 2022 Datacenter Azure Edition image, SQL Server 2025 Express (50 GB per database) installed unattended by `bootstrap-host` from `SQL2025-SSEI-Expr.exe` (Gate 2 decision E3, the user chose 2025 over the recommended 2022) | escalation | `az vm image list-skus` for `sql2022-ws2022` in westus2 lists enterprise-gen2, sqldev-gen2, standard-gen2, web-gen2 (2026-12-10); no offer lists an Express SKU; Microsoft Learn SQL VM FAQ; Learn SQL Server 2025 requirements (WS2022 Datacenter: Azure Edition supported) and editions (Express 50 GB); `aka.ms/sql2025express` redirects to the C1.5 URL, which answers 200 (2026-12-10) |
| How are the SPA and API addressed, and where do certificates come from? | Two host names under a domain the user registers, both on 443 by SNI on one public IP, Let's Encrypt via win-acme; placeholders `auth.example.com` / `api.auth.example.com` until then (Gate 2 decision E4) | escalation | Let's Encrypt community threads on the shared azure.com limit; `cloudapp.azure.com` absent from the Public Suffix List (2026-12-10); two-origin support at Program.cs:66-68, :91-94, :200-214 and client.ts:5 |
| How is the bootstrap delivered? | Managed Run Command with the script inlined by `loadTextContent`, not the Custom Script Extension that discussion D6 named. The outcome D6 lists is unchanged | 3 external | Microsoft Learn: Windows CSE takes only `fileUris` and `commandToExecute`, and one CSE per VM; managed Run Command takes `source.script` inline, up to 25 per VM, `treatFailureAsDeploymentFailure` |
| Does the VM identity need more than Key Vault Secrets User? | Yes: Key Vault Crypto Service Encryption User on the `dataprotection` key, and the vault gets that RSA key; the API reads `KeyVault:DataProtectionKeyId` | 1 repo | src/DMAuth.Infrastructure/DependencyInjection.cs:69-70, :128-137; README "Environment Variables (Production)" |
| Which .NET Hosting Bundle? | Channel 10.0 from `builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json`, SHA-512 checked; never the `current` permalink, which resolves to .NET 11 | 3 external | releases-index.json lists 11.0.1 latest (2026-12-08); Directory.Build.props targets net10.0 |
| How does the API reach SQL Server? | Windows authentication for `IIS APPPOOL\DMAuthApi` (`db_datareader`, `db_datawriter`); connection string `Server=.\SQLEXPRESS;Database=DMAuth;Trusted_Connection=True;TrustServerCertificate=True`, holding no password | 1 repo | ADR-010 uses Trusted_Connection; `.sir/disciplines/backend.md` names the connection string `DmAuth` and secret `ConnectionStrings--DmAuth` |
| Who creates the Key Vault secrets? | The template creates `ConnectionStrings--DmAuth` and `ConnectionStrings--ApplicationInsights`; the runbook seeds only `Jwt--RsaPrivateKeyPem`, after granting the operator Key Vault Secrets Officer (D12 listed all three as runbook seeding) | 4 judgment | Neither secret holds a password; fewer manual steps |
| Can `kv-dmauth` be reused? | Yes, after the runbook purges the soft-deleted vault, which the old group's deletion leaves for 90 days; the purge is irreversible and consistent with the empty start | 3 external | `az keyvault show --name kv-dmauth`: soft delete on, retention 90, purge protection off (2026-12-10) |
| What does the OIDC identity keep? | Name `id-dmauth-api-github` and subject `repo:dmarquez-dev/dm-auth:ref:refs/heads/main` from the live credential; no role (its only role, Website Contributor on the App Service, goes away) | 3 external | `az identity federated-credential list`, `az role assignment list --assignee` (2026-12-10) |
| Where do the admin IP and VM password live? | Environment variables `SHARED_ADMIN_SOURCE_PREFIX` and `SHARED_VM_ADMIN_PASSWORD`, read by `readEnvironmentVariable` in `infra/shared.bicepparam`; the repository is public | 1 repo | `gh repo view` reports `isPrivate:false` (architect) |
| Where do the API settings live on the VM? | The six variables on the `DMAuthApi` app pool's `environmentVariables` in `applicationHost.config`, so a deployment that replaces `web.config` keeps them; `OAuth:ClientIdPrefix` comes from `appsettings.json` (`dmauth_`) | 1 repo | src/DMAuth.Web/appsettings.json; README "Required startup settings" |
| How are migrations applied? | The runbook generates an idempotent script with `dotnet ef migrations script --idempotent` and runs it on the VM; port 1433 stays closed | 1 repo | No `Migrate()` or `EnsureCreated` in `src/` (Grep, 2026-12-10) |
| How do the app's bits reach the VM before the CI/CD session? | The runbook documents a manual first deployment (publish, npm build with `VITE_API_BASE_URL`, copy to the site folders) | 4 judgment | D13 defers CI/CD; D8 has the user run the runbook |
| Where does the runbook live? | New `docs/deployment.md`; README's Deployment section becomes a pointer, since it describes App Service and Azure SQL | 4 judgment | README.md lines 300, 308, 309, 489, 490, 496, 506 at aa9c627 name App Service or Azure SQL |
| Which prices may ADR-011 state? | Retail USD from prices.azure.com read 2026-12-10, 730 h/month: B2s Windows $0.0496/h ($36.21), B2s Linux $0.0416/h, Standard static IPv4 $0.005/h ($3.65), E10 Standard SSD $9.60, App Service B1 Linux $0.017/h ($12.41), B1 Windows $0.075/h ($54.75); the user's $50 DM Fitness figure, attributed | 3 external | Azure Retail Prices API queries (scratch `prices.mjs`) |
| Can T1 and T2 build concurrently? | Yes: `az bicep build --stdout`, `build-params --stdout` and `lint` write no output files and no registry modules are used | 1 repo | Architect ran three lints in parallel with results identical to serial runs |
| Does any criterion inject a defect? | No: no criterion injects a defect into a shipped file; every instrument was shown to discriminate on a scratch control at spec time | 4 judgment | Controls recorded in the criteria (e.g. T1.11, T1.12, T2.17, T2.19) |

## Contracts

- [contracts/C1-shared-host.md](contracts/C1-shared-host.md): `infra/shared.bicep` parameters, outputs and resources, Run Command delivery, host bootstrap guarantees.
- [contracts/C2-dmauth.md](contracts/C2-dmauth.md): `infra/dmauth.bicep` parameters, outputs and resources, the two role assignments, the `bootstrap-dmauth` guarantees, the SPA `web.config` template.

## Open questions

None. Gate 2 settled E3 (SQL Server 2025 Express installed by the bootstrap), E4 (the user's own domain, two subdomains, win-acme) and the routing of DoD12 (the orchestrator's, from `git diff --name-only <base>..<tip> -- src tests .github` at Gate 3) and DoD13 (one `.sir/backlog.md` row at Gate 3).
