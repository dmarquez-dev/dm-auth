# VM deploy and CI/CD

Make DM Auth deployable from GitHub to IIS on vm-shared through managed Run Command with private blob staging, retire everything that only served App Service and Static Web Apps, and fold in the runbook and bootstrap corrections the walkthrough found.

## Context

20261210-1908-azure-infra-bicep (PR #48, main at 82cf083) codified the VM environment in `infra/` and wrote the runbook `docs/deployment.md`, leaving CI/CD to a later session (`docs/architecture-decisions.md:309`, ADR-011: "CI/CD is retooled in a later session"). This session's discussion walked runbook sections 4-14 with the user: DM Auth now runs on vm-shared at `https://auth.dmauth.dev` and `https://api.auth.dmauth.dev`, deployed by hand (discussion.md W1-W28). The two deploy workflows on main target the App Service `app-dmauth-api` and the Static Web App `dm-auth-web`, which the teardown deleted (W14), so both fail on every push. Gate 1 chose managed Run Command with private blob staging as the deploy mechanism (D2) and fixed the workflow defaults (D4) and the backlog rows folded in (D5).

## Definition of done

Workflows

- [ ] DoD1. `.github/workflows/main_app-dmauth-api.yml`, `.github/workflows/azure-static-web-apps-purple-island-0b65ca11e.yml` and `src/DMAuth.Client/staticwebapp.config.json` no longer exist.
- [ ] DoD2. An API deploy workflow runs on push to `main` and on `workflow_dispatch`, builds and tests the solution before any deploy step, publishes `src/DMAuth.Web`, signs in to Azure with OIDC as `id-dmauth-api-github`, uploads the package to the private staging container, and runs the VM-side deploy script on vm-shared through a managed Run Command.
- [ ] DoD3. An SPA deploy workflow runs on push to `main` and on `workflow_dispatch`, lints and tests the client before any deploy step, builds it with `VITE_API_BASE_URL` taken from the repository variable `vars.VITE_API_BASE_URL`, uploads the `dist/` package to the staging container, and runs the VM-side deploy script on vm-shared through a managed Run Command.
- [ ] DoD4. The SPA workflow fails before uploading when the origin of `VITE_API_BASE_URL` is not `https://` plus the `apiHostName` in `infra/dmauth.bicepparam`, the origin `bootstrap-dmauth` writes into the CSP's `connect-src` (20261207-1907-swa-security-headers' CSP `connect-src` row, re-targeted).
- [ ] DoD5. Each deploy job declares `environment: production`, and each deploy workflow declares a `concurrency` group with `cancel-in-progress: false`.
- [ ] DoD6. Every `uses:` in `.github/workflows/*.yml` names a 40-hex commit SHA with its full release tag as a trailing comment, each SHA is the commit its tag names, and `.github/dependabot.yml` enables `github-actions` version updates.
- [ ] DoD7. A root `global.json` pins the .NET SDK with a `rollForward` policy, and every `actions/setup-dotnet` step uses `global-json-file: global.json`.
- [ ] DoD8. `.github/workflows/ci.yml` still runs on `pull_request` to `main` with job name `Build and Test`, carrying DoD6's pinning and DoD7's `global-json-file`.

VM-side deploy

- [ ] DoD9. A VM-side deploy script, run as SYSTEM by the Run Command under Windows PowerShell 5.1, downloads the staged package from blob storage with vm-shared's system-assigned identity, using no stored credential and no SAS.
- [ ] DoD10. Deploying the API replaces the `DMAuthApi` site content and brings the API back, and never writes the `DMAuthApi` app pool's environment variables.
- [ ] DoD11. Deploying the SPA replaces the `DMAuthSpa` site content and never overwrites or deletes `C:\inetpub\dmauth\spa\web.config`.
- [ ] DoD12. A deploy script failure exits non-zero, and the deploy workflow fails at the step that reads the Run Command's instance view (`az vm run-command create` itself exits 0 on a script failure; contract C1.8).

Infrastructure

- [ ] DoD13. Bicep defines a storage account in `rg-dmauth` with a private staging container: no anonymous blob access, shared-key access disabled, minimum TLS 1.2, and a lifecycle rule that deletes staged blobs.
- [ ] DoD14. Bicep grants `id-dmauth-api-github` blob write on the staging container and run-command rights scoped to vm-shared only, and grants vm-shared's identity blob read on the staging container; no broader role is granted to either.
- [ ] DoD15. The federated credential of `id-dmauth-api-github` matches the token a job in the `production` environment of `dmarquez-dev/dm-auth` presents.
- [ ] DoD16. Bicep defines an RBAC Key Vault `kv-dm-shared` in `rg-shared` with `enabledForTemplateDeployment: true`, deployed by its own subscription-scope template `infra/shared-vault.bicep` before the shared deployment, and `infra/shared.bicepparam` reads `adminPassword` with `az.getSecret` from its secret `vm-admin-password`.
- [ ] DoD17. `infra/dmauth.bicepparam` sets `spaHostName = 'auth.dmauth.dev'` and `apiHostName = 'api.auth.dmauth.dev'`.
- [ ] DoD18. The `bootstrap-dmauth` Run Command takes its `location` from the vm-shared resource and the module has no `location` parameter of its own (20261210-1908-azure-infra-bicep's Run Command region row).
- [ ] DoD19. `bootstrap-dmauth.ps1` stops with `[FAIL]` and exits 1 when `C:\ProgramData\DMBootstrap` does not exist, instead of creating it (20261210-1908-azure-infra-bicep's missing-folder row).
- [ ] DoD20. `bootstrap-host.ps1` keeps installer output out of the Run Command's output, so every step's `[OK]` or `[FAIL]` line is in the 4 KB tail `az vm run-command show` returns (W10).
- [ ] DoD21. `bootstrap-host.ps1` stops IIS's `Default Web Site` and keeps it from starting automatically (W21).
- [ ] DoD22. `bootstrap-host.ps1` enables Admin Approval Mode for the built-in Administrator (`FilterAdministratorToken` = 1) (W13).
- [ ] DoD23. `bootstrap-host.ps1` configures IIS to send no `Server` header (W25).
- [ ] DoD24. `az bicep build` exits 0 for every template under `infra/`, and every script under `infra/scripts/` parses with 0 errors under the Windows PowerShell 5.1 parser.

Application

- [ ] DoD25. `infra/iis/dmauth-spa.web.config` adds `Strict-Transport-Security: max-age=63072000; includeSubDomains`, and its comment no longer cites `staticwebapp.config.json`.
- [ ] DoD26. Outside Development the API sends `Strict-Transport-Security` with `max-age=63072000; includeSubDomains` on HTTPS responses through `app.UseHsts()`, and in Development it does not.
- [ ] DoD27. `src/DMAuth.Web/appsettings.Development.json`'s `Serilog:WriteTo` has no `ApplicationInsights` entry and keeps its Console and File sinks.
- [ ] DoD28. `dotnet test src/DM-Auth.sln -c Release` passes.

Runbook and ADR

- [ ] DoD29. Runbook section 2 says to open `pwsh`, and section 9's key block refuses to run under PowerShell below 7.1 and refuses to call `az keyvault secret set` unless a PEM was produced (W17).
- [ ] DoD30. Runbook section 3.3 reads the operator's IPv4 address with `curl.exe -4 https://ifconfig.me` and says a changed address means re-running the shared deployment (W8).
- [ ] DoD31. Runbook sections 4.1 and 7.1 describe elevation for the built-in Administrator under Admin Approval Mode, with no claim that the operator's own session is non-elevated by default (W13, DoD22).
- [ ] DoD32. Runbook section 4.1 says where each step's result is read, and after the `rmdir` line says how to confirm the removal with `Test-Path` (W10; 20261210-1908-azure-infra-bicep's `rmdir` confirmation row).
- [ ] DoD33. Runbook section 5's list names `Failure Anomalies - appi-dmauth` (W11).
- [ ] DoD34. Runbook section 7 deploys with the committed host names (W2, W15).
- [ ] DoD35. Runbook section 10.2 names the win-acme release asset (`win-acme.v<version>.x64.pluggable.zip` from the GitHub releases page), pins Let's Encrypt with `--baseuri https://acme-v02.api.letsencrypt.org/`, and says how to move an existing ZeroSSL renewal to it (W21).
- [ ] DoD36. The runbook replaces sections 12, 13 and 15's manual deployment with the GitHub setup the workflows need (the `production` environment limited to `main`, its secrets for the client, tenant and subscription ids, the `VITE_API_BASE_URL` variable, deleting the three `AZUREAPPSERVICE_*` secrets and `AZURE_STATIC_WEB_APPS_API_TOKEN_PURPLE_ISLAND_0B65CA11E`), the re-run of the `dm-auth` deployment that creates the staging storage and role grants, and how to read a failed deploy.
- [ ] DoD37. The runbook gives kv-dm-shared's order for both an existing VM (deploy the vault, grant the operator Key Vault Secrets Officer, seed `vm-admin-password` once with the VM's existing password, confirm the operator holds `Microsoft.KeyVault/vaults/deploy/action`, set `SHARED_SUBSCRIPTION_ID`, re-run the shared deployment) and a first deployment (the vault and a new seeded password before section 4) (W6; contract C2.5).
- [ ] DoD38. `docs/architecture-decisions.md` records the deploy mechanism (managed Run Command with private blob staging, D2), and ADR-011's Consequences no longer say CI/CD is retooled in a later session.
- [ ] DoD39. 20261210-1908-azure-infra-bicep's runbook-walk row, rewritten at Gate 3 (DoD40), writes the signed-out authorize check as a GET that does not follow redirects (W27).

Backlog (Gate 3, orchestrator)

- [ ] DoD40. `.sir/backlog.md` at Gate 3: the four App Service / Static Web Apps human-check rows are retired with W5's note; the rows this session completes are removed; 20261210-1908-azure-infra-bicep's runbook-walk row is rewritten to what remains (W28); new rows are added for W7, W20, W26, the post-merge deploy verification, and applying database migrations from the API workflow.

## Scope

The workflows, the VM-side deploy script, the Bicep for staging storage, roles, the environment-scoped federated credential and kv-dm-shared, the bootstrap and runbook corrections the walkthrough found, HSTS on both sites, and the backlog rows Gate 1 folded in (D5).

### Not in scope

- Creating, changing or deleting anything in Azure or GitHub. Every such change is a runbook step the user runs (D4).
- Verifying this session's own deploy, including whether `azure/login` needs `allow-no-subscriptions` for an identity whose roles are all resource-scoped. That happens after the merge, as a backlog row (D4; `.sir/lessons.md`, 20261209-2014-ci-test-gate on PR-mode checks).
- Applying database migrations from the workflow. Runbook section 11 stays the manual step, and DoD40 carries the work as a backlog row.
- W7 (shared-infra repository), W20 (Cloudflare proxy with origin lock-down), W26 (e-mail verification and password reset): backlog rows at Gate 3.
- Backlog rows kept open as post-deploy checks: the required status check on `main`, the production client address the rate limiter sees, and the single-worker-process rate-limit row.
- README's Deployment paragraph (`README.md:487`, "the first deployment") is not reworded.

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| Does the workflow apply database migrations? | No; runbook section 11 stays manual | 1 | discussion.md "What the walkthrough adds": only sections 12, 13 and 15 move to the workflows |
| Document ZeroSSL or pin Let's Encrypt? | Pin Let's Encrypt with `--baseuri`, and the runbook says how to move the two existing renewals | 2 | `docs/architecture-decisions.md` ADR-011 Consequences: "Certificates come from Let's Encrypt via win-acme"; discussion.md W21 |
| Should `bootstrap-host` enable Admin Approval Mode for the built-in Administrator? | Yes, `FilterAdministratorToken` = 1; the runbook says to sign out and back in (or restart) afterwards and makes no claim about timing | 3 | Azure guest configuration Windows baseline, CCE-36494-3, expected value 1, severity Critical: https://learn.microsoft.com/azure/governance/policy/samples/guest-configuration-baseline-windows#security-options---user-account-control |
| Stop or remove IIS's `Default Web Site`? | Stop it and set `serverAutoStart` false; do not delete it | 4 | discussion.md W21; stopping is reversible |
| Where is the `Server` header removed? | At server level, by `bootstrap-host`, so every site on vm-shared drops it | 4 | discussion.md W25 (`requestFiltering removeServerHeader`); `bootstrap-host` configures the host, `bootstrap-dmauth` the sites |
| Which role lets the GitHub identity run a Run Command on vm-shared only? | A custom role `DM Auth VM Run Command Operator` (VM read, runCommands read and write), assignable in `rg-shared`, assigned at vm-shared | 3 | Microsoft Learn, managed Run Command "Limiting access": the built-in role named is Virtual Machine Contributor (`virtualMachines/*`); contract C1.5 |
| How does a workflow learn that the deploy script failed? | A step reads `az vm run-command show --instance-view` and fails unless `executionState` is `Succeeded` and `exitCode` is 0 | 3 | `az vm run-command create -h` on Azure CLI 2.84.0 has no `treatFailureAsDeploymentFailure` option; Microsoft Learn, managed Run Command REST notes; contract C1.8 |
| Which subject does the federated credential carry? | `repo:dmarquez-dev/dm-auth:environment:production`, updated in place on `github-main`; deploy jobs also run only for `refs/heads/main` and the environment's branch policy is `main` only | 1 | discussion.md W15 (current subject); contract C1.3 |
| Where does the shared deployment get the subscription id for `az.getSecret`? | `readEnvironmentVariable('SHARED_SUBSCRIPTION_ID')`; no id is committed | 4 | contract C2.4; the architect compiled it with `az bicep build-params` in scratch |
| Which role does the operator need to seed the vault and to let the shared deployment read it? | Key Vault Secrets Officer to seed; `Microsoft.KeyVault/vaults/deploy/action` (Owner or Contributor) for the deployment. W6's "Key Vault Secrets User" does not authorize ARM parameter retrieval | 3 | Microsoft Learn, "Use Azure Key Vault to pass a secret as a parameter during Bicep deployment"; contract C2.5 |
| Which SDK does `global.json` pin? | `10.0.100` with `rollForward: latestFeature`, which admits the installed 10.0.403 | 1 | discussion.md W1 (.NET SDK 10.0.403); `dotnet --version` prints 10.0.403 in the worktree |
| One concurrency group or two? | Two, `deploy-api` and `deploy-spa`, so an SPA push cannot cancel a pending API deploy | 4 | GitHub concurrency semantics (judgment); contract C1.8 |
| `app.UseHsts()` outside Development branches on the environment name, which the backend discipline forbids | D4 fixed the mechanism, so it stands as a stated exception, following `Program.cs:256` | 1 | discussion.md D4; backend discipline, Configuration |
| Can tasks build concurrently? | No: one `bin`/`obj` tree. Only T1 builds, and T1 runs after T5 because `global.json` changes SDK resolution | 1 | `tests/DMAuth.Tests.Integration/bin`, `obj`; manifest `dependsOn` |
| Which tasks inject a defect into a production file? | Only T1, into its own `Program.cs`, one injection at a time; no peer runs a command that reads it. This orders nothing | 1 | manifest T1 criteria |

## Contracts

- [C1 Deploy pipeline](contracts/C1-deploy-pipeline.md): names, staging storage, OIDC subject, role grants, custom role, package naming, GitHub inputs, workflow interface, VM deploy script, the `apiHostName` line.
- [C2 Shared vault](contracts/C2-shared-vault.md): `infra/shared-vault.bicep`, vault properties, secret, `shared.bicepparam`, permissions.
- [C3 Bootstrap output](contracts/C3-bootstrap-output.md): `bootstrap-host` good-run lines, `bootstrap-dmauth`'s missing-folder line.

## Open questions

None.
