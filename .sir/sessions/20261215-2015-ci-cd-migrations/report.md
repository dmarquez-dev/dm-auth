sir-sdlc 1.0.62 — Gate 3 report — 20261215-2015-ci-cd-migrations

**Decisions needed:** none open. Gate 3 asks a disposition on 2 findings in section 4, raised by the review of T3's revision round 1. Answered at this gate:

- D1 (T3 contradicts finding C1): the runbook's `[FAIL] migrations` row prescribed a new migration as the remedy, which the in-order apply (`deploy-dmauth.ps1:308-321`) never reaches past a failing migration. Fixed now with the recommended remedy: correct, or remove and replace, the failed migration in a pull request, because it was rolled back and is in no production `__EFMigrationsHistory`; a migration applied in production is never edited. This went through escalation E3 and amendment A1 to T3 criterion 6, and was committed in T3's revision round 1 as 11a6dd9.
- D2 (S1, from a harness plugin's security review of bb982ce): the raw SQL Server message reaches the `[FAIL] migrations` line and so the public GitHub Actions log. Carried to the backlog.
- D3 (S2): the `migrations` step runs as LocalSystem, a sysadmin of `.\SQLEXPRESS`. Dropped, as decided at Gate 1 (D3).
- Section 4 dispositions: T2 A2 and T2 A3 dropped; T3 A1 and T3 A2 fixed in 11a6dd9; T2 A4 and T4 A1 carried to `.sir/lessons.md`.

## 2. Acceptance criteria

87 criteria across 4 tasks (`validate.mjs criteria`): 87 met, 0 not met, 1 amended.

- **T1** · backend · 23 criteria · 23 met
- **T2** · backend · 36 criteria · 36 met
- **T3** · backend · 21 criteria · 21 met
- **T4** · backend · 7 criteria · 7 met

Criteria resting on a demonstration: 31 criteria in 17 rows.

- **T1 C1, C2, C4, C5, C6, C7, C9, C10, C11, C14** · met · reviewer-reproduced: the reviewer re-ran every instrument on the worktree file and on the startRef blob, with the commands pasted from the criteria into its `checks.sh`
- **T1 C8** · met · reviewer-reproduced: in the reviewer's own scratch copy, publish, restore and generate under `bash -e` with empty APPDATA, empty AZURE_CONFIG_DIR and scratch RUNNER_TEMP each exited 0; counts 8/7/7; SHA-256 `e2159126…6c97` equals C1.3. Must-fail controls exited 1: generate before publish (NETSDK1004); `KeyVault__Enabled` unset ("Key Vault connection string cannot be empty.")
- **T1 C12, C13** · met · red step from the implementer's startRef run; after-state reviewer-reproduced: `az` shadowed as a bash function with an empty AZURE_CONFIG_DIR; startRef gave 2 output lines and 1 az line
- **T2 C10, C15, C16** · met · red step: the report records the startRef red run `20261215234347163`; startRef run 7 lines without `package` (C15); at startRef the connection literal occurred 0 times (C16)
- **T2 C11, C12, C13, C14** · met · injected defect I3 (C11, C12) and reviewer-reproduced r2 (all four): r2 line 486 `Invoke-Step -Step 'package' -Action {` → `$null = {`; under r2 the incomplete packages were mirrored or reached `migrations`
- **T2 C20** · met · injected defect I4; reviewer-reproduced r3: under r3 (`$WarningPreference = 'Continue'`) `WARNING: harness warning` appeared between `[OK] startup` and `[OK] download (265 bytes)`
- **T2 C24** · met · red step, reviewer-reproduced: H2 was edited after its first red step and shown red again afterwards (startRef copy, I1, I2, I5 in the report; r1 and r4 by the reviewer on the final H2)
- **T2 C25** · met · injected defect, outer-variable control: Check-FunctionVariables printed `(none)` and its control (one site, line 254) names `$PoolWaitSeconds`
- **T2 C28** · met · injected defect I2; reviewer-reproduced r4: H2 case 3 (LF) passes; under r4 (split on `'\r\n'`) pass False
- **T2 C29** · met · injected defect I1; reviewer-reproduced r1: under r1 (`'SET XACT_ABORT ON;'` → `'SELECT 1;'`) history 7, COL_LENGTH 10, pass False
- **T2 C30** · met · injected defect I5: with I5 (fixed 30 s timeout) the report shows 10.03 s and ProbeTx present
- **T3 C5** · met · reviewer-reproduced: prints 2 (0 at startRef); the reviewer's control, renaming the row to `` `[FAIL] packages` ``, prints 1
- **T3 C8** · met · reviewer-reproduced: all nine names print `True`; the reviewer's control `[FAIL] migration:` adds `('migration', False)`
- **T3 C11** · met · injected defect: the implementer's control `ctrl11-deployment.md`, re-run by the reviewer, gives `Generate the migrations script 0 1`
- **T3 C15** · met · reviewer-reproduced: the reviewer's control (a blank line at deployment.md:95 replaced by a space) gives `0af9741d…`
- **T4 C1** · met · reviewer-reproduced: the startRef copy printed the frozen reading `restore=-1 efupdate=1579`; a reviewer control with the restore moved after the update printed red

Amended:

- **T3 C6** · met · amended (A1, E3): the remedy is now to correct, or remove and replace, the failing migration in a pull request, with section 11's by-hand route as the alternative, and the row must not say a new migration alone gets past a failing one. The revision-round-1 review found every element in the row at deployment.md:556. The id-ordering claim is measured for this repository (the 7 `[Migration]` ids equal their file names); that EF emits the idempotent script in id order rests on judgment.

Every row: `reviews/T1.md`, `reviews/T2.md`, `reviews/T3.md`, `reviews/T4.md`.

**Coverage**, as mapped at Gate 2 and checked at Gate 3 (amendment A1 changed a criterion, not a contract): 16 definition-of-done rows met through their tasks' verdicts, and all 6 contract operations reached (5 `called`, 1 `applied`, every Gate 2 prediction confirmed). Exceptions, the three orchestrator rows left uncovered at Gate 2:

- **DoD 17** · uncovered at Gate 2, the orchestrator's (D9) · applied after approval: the live first-push observation becomes a human-check row in `.sir/backlog.md`
- **DoD 18** · uncovered at Gate 2, the orchestrator's · applied after approval: the CI/CD-migrations row is replaced by DoD 17's row, and the `$WarningPreference` and package-check rows are deleted
- **DoD 19** · uncovered at Gate 2, the orchestrator's · met: `git diff --name-only 04ce3291..4e711030` lists 7 files, each in one task's `owns` (dc7ad89 → T1's 2, bb982ce → T2's 1, 4e71103 → T3's 2, 9c6664c → T4's 2), and the same diff `-- src/DMAuth.Infrastructure/Migrations` printed nothing

**Limits**, re-probed at 4e71103 in the worktree, before revision round 1 (a docs-only commit) made 11a6dd9 the tip:

- `actionlint`: command -v actionlint printed nothing, exit=1
- `dotnet build src/DM-Auth.sln -c Release --no-restore`: 6 Error(s) (NETSDK1004, no project.assets.json: no task restored in the worktree), exit=1
- `dotnet test src/DM-Auth.sln -c Release --no-build`: no output, exit=0 (nothing built to test)
- `npm --prefix src/DMAuth.Client run lint`: 'eslint' is not recognized as an internal or external command, exit=1

**Human checks.** Gate 1 listed none for this gate: D9 sent the live observation to a backlog row. One more joins that row, T4's local setup run, because T4 criterion 7 kept the run out of the session. Neither check can be made before the merge, so on approval both go into one new `.sir/backlog.md` row:

1. On the first `CI/CD` push run on `main` after this PR merges, in job `Package the API`, check three things. `Restore the .NET local tools` and `Generate the migrations script` pass; the only warning expected is "tools version '10.0.15' is older than … runtime". The `api-package` artifact lists `api.zip` and `dmauth-migrations.sql`.
2. In the same run, in `Deploy the API to vm-shared`, `Upload the package to staging storage` uploads `api/<sha>-<run>-<attempt>.sql` beside the `.zip`. `Check the deploy script's outcome` prints the Run Command output with `[OK] migrations (<n> batches)` directly before `[OK] api site`, and `executionState: Succeeded, exitCode: 0`.
3. On vm-shared, in an elevated PowerShell, `Invoke-Sqlcmd -ServerInstance '.\SQLEXPRESS' -Database 'DMAuth' -Query 'SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId'` lists all 7 migrations, `InitialSchema` through `AddPasswordChangedAtToUsers`.
4. On your machine, from the main checkout at `main`, run `pwsh -File <repo>\eng\dev\setup.ps1`. This applies any pending migrations to your `localhost\Dev` database and seeds it, so it touches your local dev data. The `[tool-restore]` banner and `[OK]   tool-restore step: local tools restored` print before `[migration]`, and `dotnet ef --version` in the repository root then prints `10.0.15`.

Pass: every step's condition holds. Fail: any step does not, or `[FAIL] migrations` appears; the runbook's failure table says what each line means.

Open human-check rows already in `.sir/backlog.md`, each made from the main checkout at `main` and on vm-shared, with steps as their rows give them:

- **20261210-1908-azure-infra-bicep**, "make what remains of the runbook walkthrough": six numbered observations: the shared deployment re-run, the 443 SNI bindings after a win-acme redeploy, the six `environmentVariables` and one redirect rule in `applicationHost.config`, the renewal after 2027-02-07, the signed-out `/connect/authorize` 302, and the key-ring failure check that needs a non-production environment.
- **20261214-1744-vm-deploy-cicd**, "do the GitHub and Azure setup in `docs/deployment.md` section 15 … and make these observations": 21 numbered observations of the `CI/CD` workflow, the VM and the `main` ruleset.

## 3. What ran

- **T1** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · dc7ad89
- **T2** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · bb982ce
- **T3** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 2 reviews · 1 round · 0 redispatches · 11a6dd9 (revision round 1, on top of 4e71103)
- **T4** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · 9c6664c

Other dispatches: `init-session` and six commits through `sir-git` on haiku (`commit-T1` to `commit-T4`, `amend-message-T3` and `commit-T3-r1`), and `decomposition` through `sir-architect` on opus. T3 was first committed as 2983488 under a subject claiming an action its docs-only diff does not perform. Only the subject was amended, giving 4e71103: `git diff 2983488 4e71103` is empty. T3's revision round 1 at this gate (D1, T3 A1, T3 A2) was committed as 11a6dd9.

Amendments: 1.

- **A1** · `manifest.json`, T3 criterion 6 · authorised by E3 · before: the remedy is a new migration (database discipline: a released migration is never edited) or the by-hand route of section 11 · after: the remedy is to correct, or remove and replace, the failing migration in a pull request (rolled back, in no production history; a migration applied in production is never edited), or section 11's by-hand route; the row does not say a new migration alone gets past one that fails

**Change surface:** `04ce3291..11a6dd93`, from `git merge-base main feat/ci-cd-migrations` to the branch tip: 5 commits, 7 files changed, 322 insertions, 58 deletions (`git diff --stat`). The full diff is `git diff 04ce3291..11a6dd93`. GitHub performs the merge after this gate, so no local merged tree exists to compare.

## 4. Advisory findings

Contract gaps: 2

- `contracts/C1-migrations-deploy.md:19`: C1.1 lists T3's ADR change as "ADR-012's migrations consequence". Revision round 1 also edited ADR-012's Decision bullets at `docs/architecture-decisions.md:337-338` for T3 A2. The file is in T3's `owns`, and no scoped work moves (T3 revision round 1, R2; asked now).
- `infra/scripts/deploy-dmauth.ps1:464`: the package `verify` failure echoes the expected `PackageSha256` (T2 A2; dropped).

Correctness risks: 4

- `docs/deployment.md:474`, `:737`, `docs/architecture-decisions.md:351`: these present the by-hand route as the fallback whenever `migrations` fails. The `[FAIL] migrations` row at `docs/deployment.md:556` limits it to failures the migration's own SQL does not cause. Criteria 2, 14 and 19 fix the wording of these lines (T3 revision round 1, R1; asked now).
- `infra/scripts/deploy-dmauth.ps1:427`, `:434`, `:442`, `:452`: the download failure reasons were reworded, and the runbook should quote the new wording; the `[FAIL] download` row at `docs/deployment.md:553` quotes both new forms (T2 A3; dropped).
- `docs/deployment.md:523`: the pool stop was placed inside the `migrations` step bullet (T3 A1; fixed in 11a6dd9).
- `docs/architecture-decisions.md:338`: ADR-012's Decision bullet omitted `MigrationsUrl`/`MigrationsSha256` (T3 A2; fixed in 11a6dd9).

Session conduct: 2

- T2's harness H1 (scratch only): its non-SQL Api cases kept the real `.\SQLEXPRESS;Database=DMAuth` connection literal (T2 A4; carried to lessons).
- `manifest.json` T4 criterion 1: the frozen command's `\"` quoting does not run verbatim under pwsh 7.6 without `$PSNativeCommandArgumentPassing='Legacy'` (T4 A1; carried to lessons).

Test and CI concerns: 3, in `reviews/T1.md` and `reviews/T2.md`.

## 5. Metrics

- userInteractions: 3 (Gate 1, Gate 2 and this gate, which also asks the closeout question)
- escalationsRaised: 3. E3 was this gate's own offer for D1, not a stop the session hit.
- reviewRounds: 1 (T3's revision round 1 at this gate)
