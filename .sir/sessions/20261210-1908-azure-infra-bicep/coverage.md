# Coverage

<!-- Definition of done: one row per spec.md item. `Item`, `Covering task`, and
     `Gate 2` are written at Gate 2; `End state` is written at Gate 3. -->

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| DoD1 shared.bicep and shared.bicepparam compile with no error or warning | T1 (criteria 1-3) | covered | met (T1 20/20 met, reviews/T1.md) |
| DoD2 no secret or admin IP committed | T1 (4), T2 (4) | covered | met (T1 20/20, T2 29/29 met) |
| DoD3 shared interface and C1.3 resources | T1 (5-10) | covered | met (T1 20/20 met) |
| DoD4 host bootstrap | T1 (11-20) | covered | met (T1 20/20 met, re-reviewed in round 3 after the Gate 3 fix 5f23d6a) |
| DoD5 dmauth.bicep and dmauth.bicepparam compile with no error or warning | T2 (1-3) | covered | met (T2 29/29 met, reviews/T2.md) |
| DoD6 dmauth interface and C2.3 resources, exactly two VM role assignments | T2 (5-12) | covered | met (T2 29/29 met) |
| DoD7 DM Auth site bootstrap | T2 (13-16, 21-29) | covered | met (T2 29/29 met) |
| DoD8 SWA headers and SPA fallback moved to IIS | T2 (17-20, 26) | covered | met (T2 29/29 met) |
| DoD9 runbook docs/deployment.md | T3 (1-20) | covered | met (T3 28/28 met, criterion 20 as amended by A1, reviews/T3.md round 2; re-reviewed in rounds 3, 4 and 5 after the Gate 3 fixes c1ca6ec and 57c92c8) |
| DoD10 README Deployment pointer, no App Service or Azure SQL text | T3 (21-22) | covered | met (T3 28/28 met) |
| DoD11 ADR-011 | T3 (23-28) | covered | met (T3 28/28 met) |
| DoD12 nothing under src/, tests/ or .github/ changes | orchestrator | uncovered: the orchestrator's (Gate 2 D3); filled at Gate 3 from `git diff --name-only <base>..<tip> -- src tests .github`, which must print nothing, recorded here | met (orchestrator's row, evidence run at Gate 3): `git -C <repo> diff --name-only aa9c627..27e7ba4 -- src tests .github` printed nothing; control: the same command with `infra` added printed the 14 infra files; re-run after the Gate 3 fix as `git -C <repo> diff --name-only aa9c627..5f23d6a -- src tests .github`, which printed nothing, and after the T3 fix as `git -C <repo> diff --name-only aa9c627..feat/azure-infra-bicep -- src tests .github` at c1ca6ec and again at 57c92c8, which printed nothing both times |
| DoD13 post-merge what-if, deployment, teardown and checks | none | uncovered: accepted out of scope (Gate 2 D3); one `.sir/backlog.md` row at Gate 3: after merge, run `docs/deployment.md` from what-if through the post-deploy checks | out of scope (accepted at Gate 2; backlog row at Gate 3) |

<!-- Contract operations: one row per declared contract operation. `Operation`,
     `Consuming task`, and `Gate 2` are written at Gate 2; `Implementing task`
     and `End state` are written at Gate 3. -->

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| C1.1 shared.bicep parameters and outputs (`publicIpAddress`) | T1 | T3 (6; runbook DNS step) | covered | called (docs/deployment.md) |
| C1.1/C1.3 names `rg-shared`, `vm-shared`, `log-shared` and the VM identity | T1 | T2 (5, 7, 11) | covered | called (infra/dmauth.bicep, existing VM and workspace read by name) |
| C1.2 environment variables `SHARED_VM_ADMIN_PASSWORD`, `SHARED_ADMIN_SOURCE_PREFIX` | T1 | T3 (7) | covered | called (docs/deployment.md) |
| C1.3/C1.4 Run Command `bootstrap-host` | T1 | T3 (10) | covered | called (docs/deployment.md) |
| C1.5 host guarantees (IIS, ASP.NET Core Module V2, URL Rewrite, `MSSQL$SQLEXPRESS`, sysadmins) | T1 | T2 (21, 27), T3 (10, 15) | covered | applied (infra/scripts/bootstrap-host.ps1; checked as prerequisites by infra/scripts/bootstrap-dmauth.ps1) |
| C2.1 dmauth.bicep parameters and outputs (`githubIdentityClientId`) | T2 | T3 (5, 6, 9) | covered | called (docs/deployment.md) |
| C2.2 placeholder host names in dmauth.bicepparam | T2 | T3 (9) | covered | called (docs/deployment.md) |
| C2.3 secrets, role assignments, vault `kv-dmauth` | T2 | T3 (3, 4, 12, 13) | covered | called (docs/deployment.md) |
| C2.4 Run Command `bootstrap-dmauth` | T2 | T3 (10) | covered | called (docs/deployment.md) |
| C2.5 sites, paths, app pool environment variables, database `DMAuth` | T2 | T3 (14-17) | covered | applied (infra/scripts/bootstrap-dmauth.ps1; named by docs/deployment.md) |
| C2.6 SPA web.config template `dmauth-spa.web.config` | T2 | T2 (26), T3 (17, 19) | covered | called (docs/deployment.md; T2's own load in infra/modules/dmauth-bootstrap.bicep discarded as the implementing task's) |

<!-- Gate 3 end-state search: whole-word `grep -cwF` of each operation's name over
     `git diff --name-only aa9c627..27e7ba4`, read in the worktree at 27e7ba4 (scratch opsearch.sh);
     definition sites and files owned by the implementing task discarded; no test files in the
     range. docs/deployment.md and infra/dmauth.bicep do not exist at aa9c627, so no caller is
     pre-existing. C1.5 and C2.5 declare guarantees rather than callable operations, hence
     `applied`. No Gate 2 cell carried a prediction. -->
