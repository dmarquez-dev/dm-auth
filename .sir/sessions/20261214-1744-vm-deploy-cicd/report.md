sir-sdlc 1.0.62 — Gate 3 report — 20261214-1744-vm-deploy-cicd

**Decisions needed:** none open. E1 to E6 are resolved, and no blocking finding was raised.

Decided earlier at this gate, every answer the recommended one:

- **D1** · S1, the automated security review of def5316 (HIGH): "HSTS behind a TLS-terminating proxy fails open" at `src/DMAuth.Web/Program.cs:270-273`. No proxy fronts the API today: IIS terminates TLS in-process (`reviews/T1.md`). Carried as a clause of the new W20 row.
- **D2** · first seen at this gate: backlog row IW-016 (Swagger `IsDevelopment()` branch) verifies that `grep -n 'IsDevelopment' src/DMAuth.Web/Program.cs` prints nothing. At 82cf083 that grep found one match (`:256`). Now it finds `:263` and `:270`, and `:270` is this session's `UseHsts` branch, Gate 1 D4's stated exception. The row's Verify will be rewritten to exempt `:270`.
- **Section 4 dispositions**: carry T3 A2, T4 A1 and T4 A2 to the backlog. Carry T3 A1 as a lesson. Drop T6 A2, T7 A1, T2 A1, T4 A3 and T6 A1. Fix T7 A2 and A3 now, in T7 revision round 1, commit 2db20d7. Its re-review passed with one new advisory, A4, filed under cosmetics.

## 2. Acceptance criteria

- **T1** · backend · 11 criteria · 11 met
- **T2** · backend · 29 criteria · 29 met
- **T3** · backend · 17 criteria · 17 met
- **T4** · backend · 18 criteria · 18 met
- **T5** · backend · 23 criteria · 23 met
- **T6** · backend · 23 criteria · 23 met
- **T7** · backend · 30 criteria · 30 met

Rows with a demonstration or an amendment (20 rows covering 20 criteria):

- **T1 C1** · red step: HstsTests.cs:24-56 uses `UseEnvironment("Production")`, base `https://test.dmauth.local`, exact `max-age=63072000; includeSubDomains`. T1/red-step-2.txt:18,30 fails with `Expected boolean to be True ... found False` before the Program.cs change. HstsTests.cs was last modified before that log closed (lesson 12 holds).
- **T1 C2** · injected defect: HstsTests.cs:59-81 asserts no header. The site is Program.cs:270, the only `!app.Environment.IsDevelopment()` match. T1/injection.txt:18,30 fails with `Expected boolean to be False ... found True`. A `diff` of the pre-injection copy against the worktree Program.cs printed IDENTICAL.
- **T1 C6** · reviewer-reproduced: the criterion's `python -I -c ...` printed `['Console', 'File']`.
- **T1 C9** · reviewer-reproduced: the reviewer's `dotnet build src/DM-Auth.sln -c Release --no-incremental` with global.json present gave 0 warnings and 0 errors.
- **T2 C5** · reviewer-reproduced: the count prints 0 now and 2 at startRef.
- **T2 C13** · reviewer-reproduced: the placeholder/example.com count is 0 now and 3 at startRef.
- **T2 C14** · reviewer-reproduced; amended (A1): the `^param location ` count is 0 now and 1 at startRef. The compiled module receives only sharedVmLocation, sharedVmName, spaHostName, apiHostName, jwtAudience, keyVaultUri and dataProtectionKeyId.
- **T2 C15** · reviewer-reproduced; amended (A1): the two greps print 1 and 1 (dmauth.bicep:130, dmauth-bootstrap.bicep:36), and 0 and 0 at startRef. The compiled Run Command takes `location: [parameters('sharedVmLocation')]`.
- **T3 C15** · reviewer-reproduced: the cited instrument on the real file printed exactly `parsed`, exit 0. Read as "output is exactly `parsed`" (see T3 A1 in section 4).
- **T4 C4** · injected defect, reviewer-reproduced: all three cases were re-run, and each printed one `[FAIL] parameters: ` line with `LASTEXITCODE=1`. On a scratch copy with the Target throw at :233 removed, case 2 printed `[OK] parameters` then `[FAIL] startup: ...`.
- **T4 C5** · amended (A2): not met on its original letter (CQ1), met as amended. Inside the body, every failure reaches `Stop-WithFailure` (one `[FAIL]` line, `exit 1`). An empty or missing argument is rejected at parameter binding, before the body runs.
- **T4 C6** · reviewer-reproduced: the injected run printed `[FAIL] startup: C:\ProgramData\DMBootstrap does not exist; ...`, exit 1, and `Test-Path` stayed `False`.
- **T5 C14** · injected defect, reviewer-reproduced: the command printed `0`. On a scratch copy with `${{ github.sha }}` injected at :92, it printed `1`.
- **T5 C15** · injected defect, reviewer-reproduced: no flagged lines, with counts `6` and `3`. On a scratch copy with the :81 comment cut to `# v3`, line `81:` was flagged.
- **T6 C8** · reviewer-reproduced: `https://api.auth.dmauth.dev` and `https://api.auth.dmauth.dev/` each printed the match line and `exit=0`.
- **T6 C9** · reviewer-reproduced: the azurewebsites URL, `http://api.auth.dmauth.dev`, `''` and the shared.bicepparam case each printed one `check-api-origin:` reason and `exit=1`.
- **T6 C10** · injected defect, reviewer-reproduced: a `.split('\n')` at :31 turned CRLF into `found 0`, `exit=1`. An `apiBaseUrl !== expectedOrigin` at :63 rejected the trailing-slash URL, `exit=1`. Both ran on scratch copies.
- **T6 C21** · reviewer-reproduced: `gh api repos/<o>/<r>/commits/<tag> --jq .sha` returned the pinned SHA for each of the five distinct tags.
- **T7 C3** · reviewer-reproduced: the 9.2 block was run verbatim with `az` stubbed. Under powershell.exe 5.1 it threw the version message with 0 `az` calls. Under pwsh 7.6.3 it passed the guard.
- **T7 C4** · reviewer-reproduced: under pwsh, `$privateKeyPem = ''`, and separately the label changed to `'PRIVATE KEY'`, each threw "No RSA PRIVATE KEY PEM was produced" with 0 `az` calls.

All 151 rows are in `reviews/T1.md` to `reviews/T7.md`. T7's round-2 review re-ran criteria 1, 21, 24, 26, 28, 29 and 30 after revision round 1. All seven are met, and criterion 29 now holds for `docs/deployment.md:366` too.

**Coverage** (mapped at Gate 2, amended where an amendment changed a contract, and checked at Gate 3): DoD1–DoD38 are met, each by its covering tasks' full criteria. DoD39 and DoD40 are the orchestrator's rows, and they are `applied after approval`: their evidence is this gate's backlog edit. C1.9 is `called` from `.github/workflows/deploy-api.yml:112` and `deploy-spa.yml:133`, and neither file exists at 82cf083. Every other contract part declares names, properties or output lines rather than a callable operation, and is `applied`, naming the file that carries it. No row is `not called`. Exception:

- **C3.2** · uncovered at Gate 2; D2 made it a T7 criterion · applied: `infra/scripts/bootstrap-dmauth.ps1:247`, quoted at `docs/deployment.md:327`

**Limits:** re-probed at dd75c66.

- `npm --prefix src/DMAuth.Client run lint`: `'eslint' is not recognized as an internal or external command` (no `node_modules` in the worktree; the session changes no client source, only deletes `staticwebapp.config.json`).
- `npm --prefix src/DMAuth.Client test`: `'vitest' is not recognized as an internal or external command`.
- `npm --prefix src/DMAuth.Client run build`: `'tsc' is not recognized as an internal or external command`.
- `actionlint`: `actionlint: command not found`, exit 127.

**Human checks.** Gate 1 (D4) put this session's deploy verification after the merge, and this gate asks none. No one can make the reviewers' 15 observations before the merge: each needs the deployed VM or GitHub after the workflows exist on `main`. They all go into one new post-merge backlog row in this gate's edit, made from the main checkout after the merge, following the runbook's sections 15 and 16:

- T2: after the first `dm-auth` deployment, `id-dmauth-api-github` holds "DM Auth VM Run Command Operator" on vm-shared (RBAC accepted G3's subscription-form role id). It has exactly one federated credential, `github-main`, with subject `repo:dmarquez-dev/dm-auth:environment:production`.
- T3: the next `bootstrap-host` run prints exactly C3.1's seven `[OK]` lines, and `C:\ProgramData\DMBootstrap` holds the installer `.stdout.log` and `.stderr.log` files. `Default Web Site` is Stopped with Start Automatically False, and the bare IP serves no IIS page. No site sends `Server: Microsoft-IIS/10.0`. `FilterAdministratorToken` is 1, and after a fresh sign-in an unelevated shell shows Administrators as "Group used for deny only". The SPA sends `Strict-Transport-Security: max-age=63072000; includeSubDomains`. On a fresh VM without the folder, `bootstrap-dmauth` prints only C3.2's line.
- T4: the first `Deploy API` run's instance view ends `[OK] deploy-dmauth` with exit code 0, and `DMAuthApi` is Started. The first `Deploy SPA` run leaves `C:\inetpub\dmauth\spa\web.config`'s hash unchanged and keeps the older hashed assets.
- T5: `Sign in to Azure` gets an OIDC token for `production`, the upload succeeds, and `Check the deploy script's outcome` prints `executionState: Succeeded, exitCode: 0`. A `workflow_dispatch` from a branch other than `main` skips the deploy job.
- T7: H1, after `FilterAdministratorToken` = 1 and a fresh sign-in, a plain PowerShell is denied on `C:\ProgramData\DMBootstrap` and an elevated one can read `bootstrap-host.log`. H2, `wacs.exe --baseuri https://acme.zerossl.com/v2/DV90 --list` lists a ZeroSSL renewal, and `--cancel --id <id>` with the same `--baseuri` removes it while the Let's Encrypt renewal stays. H3, the 15.2 GitHub environment click path matches the UI, and `production` shows the `main`-only policy.

Open human checks already in `.sir/backlog.md`, each made against GitHub or the deployed host:

- 20261123-0703-codebase-audit: make the pull request workflow a required status check on `main` (RP-004). Kept open.
- 20261210-1908-azure-infra-bicep: the runbook-walk row. This gate rewrites it to what the walkthrough left: the shared re-run, the redeploy after win-acme, `applicationHost.config`, the renewal, the signed-out authorize check as a GET that follows no redirect, and the non-production key-ring check.
- 20261207-1907-swa-security-headers (SPA security headers), 20261209-2014-ci-test-gate (deploy waits on tests), and 20261210-0058-data-protection-hardening's two checks (encrypted key ring, one-time sign-out): this gate retires them unmade. Their hosts were torn down (W5), and runbook section 14 and the walkthrough row cover the IIS equivalents.

## 3. What ran

- **T1** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · def5316
- **T2** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · 030cafd
- **T3** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · be71e1c
- **T4** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · 8784491
- **T5** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · 092b7c3
- **T6** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · c86aba0
- **T7** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 2 reviews · 1 round · 0 redispatches · dd75c66, then 2db20d7

T2's second implementer dispatch was not a crash or a revision. The first dispatch stopped on E5 (Bicep BCP120 rejects `location: sharedVm.location` on a Run Command). The second made the A1 change. T4's criterion question CQ1 became E6, answered by A2 with no code change, so it took no revision round. T7's revision round 1 is this gate's fix-now for A2 (ADR-011's Decision bullet, `docs/architecture-decisions.md:301`) and A3 (section 9.1's role-assignment delay, `docs/deployment.md:366`). Each changed one line, and its re-review passed.

Other dispatches: sir-architect (opus) for the decomposition, and sir-git (haiku) for `init-session` and eight task commits.

Amendments: 2.

- **A1** · `manifest.json`, authorised by E5 · before: T2 criteria 14-15 said dmauth.bicep passes no `location` to the bootstrap module and the Run Command takes `location: sharedVm.location` · after: no `location` parameter; dmauth.bicep passes `sharedVmLocation: sharedVm.location`, and the Run Command takes `location: sharedVmLocation`.
- **A2** · `manifest.json`, authorised by E6 · before: T4 criterion 5 said every failure ends in one `[FAIL] <step>: <reason>` line and exit 1 · after: every failure once the script body runs does; an empty or missing argument rejected at parameter binding is outside the criterion.

Change surface: `82cf083..2db20d7` (merge-base with `main` to the tip of `ci/vm-deploy-cicd`), 8 commits, 27 files changed, 1659 insertions and 299 deletions. `git diff 82cf083..2db20d7` gives the full diff. GitHub performs the merge after this gate under PR mode, so there is no local merged tree to compare.

## 4. Advisory findings

- **Correctness risks: 7**
  - **T3 A2** · `infra/scripts/bootstrap-host.ps1:400`: `$site.State` throws when WAS or W3SVC is not running, so the `Default Web Site` step would fail as `[FAIL] Default Web Site: ...` rather than do nothing. Unlikely right after the IIS step. Recommended: carry.
  - **T4 A1** · `infra/scripts/deploy-dmauth.ps1:55-56`: `$WarningPreference` is never set, so a cmdlet warning would reach the Run Command output as an extra `WARNING:` line, against C1.9's "no other line". Nothing in the script is expected to warn. Recommended: carry.
  - **T4 A2** · `infra/scripts/deploy-dmauth.ps1:326`: a package that is an empty archive with the correct hash would be mirrored with `/MIR` and empty the API site. The size check at :296 rejects only a zero-length file, and C1.9 asks for no package-content check. Recommended: carry.
  - **T6 A2** · `.github/scripts/check-api-origin.mjs:63`: the check compares origins only, so `https://api.auth.dmauth.dev/api` or a URL with user info passes. Recommended: drop, because CSP `connect-src` also matches by origin, so the check tests exactly what the policy enforces.
  - **T7 A1** · `docs/deployment.md:459`, `:465`: it is unconfirmed whether `--list` and `--cancel` with `--baseuri https://acme.zerossl.com/v2/DV90` reach the ZeroSSL renewal store. Every argument is cited. Recommended: drop, because the post-merge row carries it as human check H2.
  - **T7 A2** · `docs/architecture-decisions.md:301`: ADR-011's Decision bullet still says "the VM password and the RDP source prefix come from environment variables" and lists only `shared.bicep` and `dmauth.bicep`. Since C2 the password comes from `kv-dm-shared`, and `shared-vault.bicep` exists. Recommended: fix it now, because the ADR misleads its next reader.
  - **T7 A3** · `docs/deployment.md:366`: section 9.1 says a role assignment takes "a few minutes", with no citation. `:112` and `:621` say "up to 10 minutes", cited. Recommended: fix it now, in the same T7 revision round as A2.
- **Session conduct: 4** (a carry goes to `.sir/lessons.md`)
  - **T2 A1** · T2's report: its claim that `infra/dmauth.bicep` and `dmauth-bootstrap.bicep` stay all-LF (`grep -c $'\r$'` prints 0) is false of the working tree (`git ls-files --eol`: `i/lf w/crlf`), and that `grep` printed 8 for an LF file. Harmless, because the blobs are LF. Recommended: drop, since lesson 2026-11-23 on CRLF readings already covers it.
  - **T3 A1** · `manifest.json:112`, T3 criterion 15: its `[xml]` parse instrument cannot fail as written. A cast error does not end the statement list, so it prints `parsed` and exits 0 on a malformed file. The `$ErrorActionPreference='Stop'` form exits 1. Recommended: carry as a lesson.
  - **T4 A3** · T4's report: its line numbers are 2-5 lines off. The review gives the anchors. Recommended: drop.
  - **T6 A1** · `manifest.json`, T6 criterion 10: its parenthetical calls `infra/dmauth.bicepparam` CRLF in this working tree. It is LF (`file`: `ASCII text`), and the criterion is met under both. Recommended: drop.
- **Test and CI concerns: 1**, in `reviews/T1.md`.
- **Cosmetics: 4**, in `reviews/T1.md`, `reviews/T5.md`, `reviews/T6.md` and `reviews/T7.md` (round 2's A4).

T2's carried implementer deviation, G3's subscription-form `roleDefinitionId`, is not an advisory finding. The post-merge row checks it (T2's first human observation). T4's CQ1 became E6.

## 5. Metrics

- **userInteractions** · 5 (Gate 1 with E1 and E2, the E3 stop during the walkthrough, Gate 2 with E4, the E5 and E6 batch, and this Gate 3; the closeout question is part of this gate)
- **escalationsRaised** · 6 (E1 and E2 at Gate 1, E3 in discussion, E4 at Gate 2, E5 and E6 during implement)
- **reviewRounds** · 1: T7's revision round 1, this gate's fix for A2 and A3.
