# Coverage

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| DoD1 old workflows and staticwebapp.config.json removed | T5, T6 | covered | met (T5 23/23, T6 23/23) |
| DoD2 API deploy workflow | T5 | covered | met (T5 23/23) |
| DoD3 SPA deploy workflow | T6 | covered | met (T6 23/23) |
| DoD4 SPA API-origin check | T6 (T2 supplies the `apiHostName` line) | covered | met (T6 23/23, T2 29/29) |
| DoD5 environment and concurrency | T5, T6 | covered | met (T5 23/23, T6 23/23) |
| DoD6 SHA pinning and Dependabot | T5, T6 | covered | met (T5 23/23, T6 23/23) |
| DoD7 global.json and global-json-file | T5 (T6 count control) | covered | met (T5 23/23, T6 23/23) |
| DoD8 ci.yml kept and pinned | T5 | covered | met (T5 23/23) |
| DoD9 VM download with managed identity | T4 | covered | met (T4 18/18, criterion 5 as amended by A2) |
| DoD10 API site replaced, pool variables untouched | T4 | covered | met (T4 18/18, criterion 5 as amended by A2) |
| DoD11 SPA site replaced, web.config untouched | T4 | covered | met (T4 18/18, criterion 5 as amended by A2) |
| DoD12 script failure fails the workflow | T4, T5, T6 | covered | met (T4 18/18, T5 23/23, T6 23/23) |
| DoD13 staging storage | T2 | covered | met (T2 29/29) |
| DoD14 least-privilege grants | T2 | covered | met (T2 29/29) |
| DoD15 environment-scoped federated subject | T2 | covered | met (T2 29/29) |
| DoD16 kv-dm-shared and az.getSecret | T2 | covered | met (T2 29/29) |
| DoD17 committed host names | T2 | covered | met (T2 29/29) |
| DoD18 bootstrap Run Command region | T2 | covered | met (T2 29/29, criteria 14 and 15 as amended by A1) |
| DoD19 bootstrap-dmauth missing folder | T3 | covered | met (T3 17/17) |
| DoD20 bootstrap-host output tail | T3 | covered | met (T3 17/17) |
| DoD21 Default Web Site stopped | T3 | covered | met (T3 17/17) |
| DoD22 Admin Approval Mode | T3 | covered | met (T3 17/17) |
| DoD23 no Server header | T3 | covered | met (T3 17/17) |
| DoD24 Bicep builds, scripts parse | T2, T3, T4 | covered | met (T2 29/29, T3 17/17, T4 18/18) |
| DoD25 SPA web.config HSTS and comment | T3 | covered | met (T3 17/17) |
| DoD26 API HSTS outside Development | T1 | covered | met (T1 11/11) |
| DoD27 Development Serilog sinks | T1 | covered | met (T1 11/11) |
| DoD28 dotnet test passes | T1 | covered | met (T1 11/11) |
| DoD29 pwsh and section 9 guards | T7 | covered | met (T7 30/30) |
| DoD30 IPv4 address | T7 | covered | met (T7 30/30) |
| DoD31 elevation wording | T7 | covered | met (T7 30/30) |
| DoD32 section 4.1 results and rmdir check | T7 | covered | met (T7 30/30) |
| DoD33 Failure Anomalies | T7 | covered | met (T7 30/30) |
| DoD34 committed host names in section 7 | T7 | covered | met (T7 30/30) |
| DoD35 win-acme asset and Let's Encrypt | T7 | covered | met (T7 30/30) |
| DoD36 GitHub setup replaces manual deploy | T7 | covered | met (T7 30/30) |
| DoD37 kv-dm-shared order | T7 | covered | met (T7 30/30) |
| DoD38 deploy ADR and ADR-011 | T7 | covered | met (T7 30/30) |
| DoD39 authorize check as a GET in the rewritten row | orchestrator | uncovered: the orchestrator's, because no task owns `.sir/`; evidence: the rewritten row in `.sir/backlog.md` at the records commit, quoted in the Gate 3 report | met after approval: `grep -c 'curl -s -o /dev/null -D - "https://<api host>/connect/authorize' .sir/backlog.md` prints 1 and the `curl -sI` form prints 0, in the rewritten 20261210-1908-azure-infra-bicep row (item 5) |
| DoD40 backlog edits | orchestrator | uncovered: the orchestrator's, because backlog edits are Gate 3's; evidence: `.sir/backlog.md` at the records commit against 82cf083, each removed, rewritten and added row named in the Gate 3 report | met after approval: the four App Service / Static Web Apps human checks retired with W5's note (a grep for their three sessions' `[human check]` rows prints 0); the 11 rows this session completed removed (a grep for their 11 opening phrases prints 0); the runbook-walk row rewritten to W28's remainder; rows added for the post-merge deploy verification, database migrations from the API workflow, W7, W20 (with S1, Gate 3 D1) and W26, plus the three carried advisories (T3 A2, T4 A1, T4 A2); IW-016's Verify rewritten per Gate 3 D2. `git diff --numstat -- .sir/backlog.md` prints `10 17` |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| C1.1 fixed resource names | T2 | T4, T5, T6, T7 | covered | applied: `stdmauthdeploy` and `deploy-packages` in `infra/modules/dmauth-deploy-storage.bicep`, read by `.github/workflows/deploy-api.yml:94` and `deploy-spa.yml:115` |
| C1.2 staging storage properties | T2 | T5, T6, T7 | covered | applied: `infra/modules/dmauth-deploy-storage.bicep` |
| C1.3 OIDC federated subject | T2 | T5, T6, T7 | covered | applied: `infra/dmauth.bicep:35`, passed to `dmauth-github-identity` at `:95` |
| C1.4 G1 and G3 grants | T2 | T5, T6 | covered | applied: `infra/modules/dmauth-deploy-storage.bicep` (G1) and `infra/modules/dmauth-runcommand-role.bicep` (G3) |
| C1.4 G2 grant | T2 | T4 | covered | applied: `infra/modules/dmauth-deploy-storage.bicep` |
| C1.5 custom role | T2 | T5, T6, T7 | covered | applied: `infra/modules/dmauth-runcommand-role.bicep` |
| C1.6 package and blob naming | T5, T6 | T4 | covered | applied: `.github/workflows/deploy-api.yml:92-96`, `deploy-spa.yml:113-117`; `infra/scripts/deploy-dmauth.ps1` validates the URL |
| C1.7 GitHub inputs | T7 | T5, T6 | covered | applied: `docs/deployment.md` section 15; the workflows read the three `secrets.AZURE_*` and `vars.VITE_API_BASE_URL` |
| C1.8 workflow interface | T5, T6 | T7 | covered | applied: `.github/workflows/deploy-api.yml`, `deploy-spa.yml`; documented in `docs/deployment.md` |
| C1.9 VM deploy script | T4 | T5, T6 | covered | called: `.github/workflows/deploy-api.yml:112`, `.github/workflows/deploy-spa.yml:133` (`--script @infra/scripts/deploy-dmauth.ps1`); neither file exists at 82cf083 |
| C1.10 apiHostName line | T2 | T6 | covered | applied: `infra/dmauth.bicepparam:8`, read by `.github/scripts/check-api-origin.mjs:15` from `deploy-spa.yml:38` |
| C2.1-C2.5 shared vault | T2 | T7 | covered | applied: `infra/shared-vault.bicep:15`, `infra/modules/shared-keyvault.bicep`, `infra/shared.bicepparam:11`; order in `docs/deployment.md` |
| C3.1 bootstrap-host good-run lines | T3 | T7 | covered | applied: `infra/scripts/bootstrap-host.ps1` (`Write-StepOk` per step); quoted in `docs/deployment.md` section 4.1 |
| C3.2 bootstrap-dmauth missing-folder line | T3 | T7 | uncovered; Gate 2 D2: became a T7 criterion (runbook section 7.1 quotes the line and its remedy) | applied: `infra/scripts/bootstrap-dmauth.ps1:247`; quoted at `docs/deployment.md:327` |
