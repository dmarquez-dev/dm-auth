sir-sdlc 1.0.62 — Gate 3 report — 20261210-1908-azure-infra-bicep

**Decisions needed:** none blocking. E1 to E5 are resolved, and every blocking finding was closed within its revision rounds. Gate 3 asks a disposition on 1 finding in section 4.

Decided earlier at this gate, every answer the recommended one:

- **D1** · T1#1 and T2#1 base-state clause (`contradicts`, `manifest.json:24`, `:60`): record, don't amend.
- **D2** · download directory ACL in `infra/scripts/bootstrap-host.ps1`: fixed now, T1 revision rounds 1 and 2, commit 5f23d6a.
- **D3** · signer check by regex in `infra/scripts/bootstrap-host.ps1`: fixed now, same rounds and commit.
- **D4** · no HSTS on either site: carry to the backlog.
- **D5** · four App Service and Static Web Apps human-check rows the teardown strands: fold into the DoD13 row.
- **D6** · `bootstrap-dmauth` Run Command region (`infra/modules/dmauth-bootstrap.bicep:33`): carry to the backlog.
- **D7** · mandatory parameters with no `[FAIL]` line (`infra/scripts/bootstrap-dmauth.ps1:40-56`): drop.
- **D8** · `exceptions` table name (`docs/deployment.md:412`): drop.
- **D9** · README's `SameSite=Strict` claim: carry to the backlog.
- **D10** · `Client__BaseUrl` row: fold into the DoD13 row and remove it.
- **D11** · forwarded-headers row: rewrite it for the VM.
- **D12** · scale-out row: rewrite it for the VM.
- **N1** · runbook sends the operator into the restricted folder without elevation: fixed now, T3 revision round 1, commit c1ca6ec.
- **N2** · no runbook entry for the `[FAIL] Startup ... is not restricted` failure: fixed now, same round and commit.
- **N3** · `bootstrap-dmauth.ps1:243-245` creates the folder with an inherited ACL: carry to the backlog.
- **N4** · the N2 remedy's `Remove-Item -Recurse` may follow a planted junction: fixed now, T3 revision round 2, commit c1ca6ec; its re-review raised D13.
- **D13** · T3 round 4, C1: the N4 replacement, `Directory.Delete`, stopped on a planted junction or read-only file. Answer: replace it with `cmd /c rmdir /s /q`. Done in T3 revision round 3, past the two-round cap on this answer, commit 57c92c8. Its re-review passed with one advisory, N5.

## 2. Acceptance criteria

- **T1** · backend · 20 criteria · 20 met
- **T2** · backend · 29 criteria · 29 met
- **T3** · architecture · 28 criteria · 28 met

Rows with a demonstration or an amendment (7 rows covering 11 criteria):

- **T1 C1** · red step: prints exactly `exit=0`; the implementer's run before any file existed gave `exit=1` (base message "Could not find a part of the path", see D1).
- **T1 C11, C12** · injected defect: C11 prints `0`; the implementer injected `??` at bootstrap-host.ps1:35 and the command printed `1`. C12 prints `0`; the implementer injected an em dash at :312 and the command printed `1`. For both, the reviewer's `cmp` against the pre-injection copy shows the revert complete. Both print `0` again on the revised file (round 3).
- **T1 C15, C17** · reviewer-reproduced (round 3, after the Gate 3 fix): with the script's own `Assert-MicrosoftSignature` and `Get-SubjectOrganization` and a Valid signature over a DER-built certificate, exact `Microsoft Corporation` is accepted, and the trailing NUL, U+00AD, U+200D and U+FEFF-prefix variants and lower case are rejected; the same test against the pre-round-2 snapshot accepts all four variants. The ordinal signature check runs before msiexec (:379, :382) and before SSEI, SQLEXPR and setup.exe (:465, :473, :481).
- **T2 C1** · red step; reviewer-reproduced: `az bicep build` printed `exit=0`, lint printed nothing. The implementer's base run (no `infra/`) gave exit=1 "Could not find a part of the path"; the reviewer's scratch copy with `infra/` and no dmauth.bicep gave "Could not find file", exit=1.
- **T3 C1** · reviewer-reproduced: loop prints `107 113 171 184 193 197`, strictly ascending; at aa9c627 docs/deployment.md does not exist, so the base prints nothing.
- **T3 C21, C22, C23** · reviewer-reproduced: C21 counts 2/0/1 now and 0/2/1 at aa9c627. C22 count 0; base lines `300 308 309 489 490 496 506` at aa9c627. C23 counts 1 and 11 now and 0 and 10 at aa9c627, and `head -n 269 | tr -d '\r' | sha256sum` gives the whole 269-line aa9c627 file's hash.
- **T3 C20** · amended (A1): met by reading in the round-2 review. Missing secrets, a missing Secrets User role or a wrong vault setting give 500.30 (docs/deployment.md:411). A missing crypto role leaves the API running, logs "An error occurred while reading the key ring." to `appi-dmauth`, and makes sign-in return 500 (:412), with no pointer to the Windows event log for the API's own entries.

All 77 rows are in `reviews/T1.md`, `reviews/T2.md` and `reviews/T3.md`; T1's rows are its round-3 review and T3's its round-5 review, each re-run after that task's last Gate 3 fix.

**Coverage** (mapped at Gate 2, amended where an amendment changed a contract, and checked at Gate 3): DoD1–DoD11 are met. DoD12 is the orchestrator's row and is met: `git diff --name-only aa9c627..27e7ba4 -- src tests .github` printed nothing, the same command with `infra` added listed the 14 infra files, and after the fixes `git diff --name-only aa9c627..5f23d6a -- src tests .github` and the same command at c1ca6ec and at 57c92c8 printed nothing. Nine contract operations are `called`, from `docs/deployment.md` and from `infra/dmauth.bicep`; neither file exists at aa9c627. The C1.5 and C2.5 guarantees are `applied` by the two bootstrap scripts. No row is `not called`. Exception:

- **DoD13** · uncovered at Gate 2, accepted out of scope there (D3), with one backlog row at this gate · out of scope

**Limits:** re-probed at 27e7ba4.

- `pwsh Invoke-ScriptAnalyzer -Path <script>`: `Get-Module -ListAvailable PSScriptAnalyzer` lists no module (count 0); not installed. Round 2's implementer found it under neither pwsh nor Windows PowerShell 5.1.
- `npm --prefix src/DMAuth.Client run lint`: `'eslint' is not recognized as an internal or external command` (no `node_modules` in the worktree; this session changes no client file).

**Human checks.** Gate 1 (D8) listed none for this gate, and this gate asks none. Every observation the reviewers asked for needs the deployed VM, which no one can reach before the merge. They all go into the DoD13 backlog row in this gate's edit, as post-deploy steps. Three are added by the fixes' re-reviews: the ACL and elevation checks, because the D2 fix changed what the bootstrap does to `C:\ProgramData\DMBootstrap`, and the junction check, because the `rmdir` remedy D13 chose was measured only on a client build without elevation:

- `bootstrap-host` Run Command output shows four `[OK]` lines including `[OK] SQL Server Express (.\SQLEXPRESS)` and no `[FAIL] Startup`. This is the only check of the SSEI download switches and of the real installers' signers passing the parsed, ordinal O check.
- Elevated, `icacls C:\ProgramData\DMBootstrap` shows only `NT AUTHORITY\SYSTEM:(OI)(CI)(F)` and `BUILTIN\Administrators:(OI)(CI)(F)`, and the owner is SYSTEM or Administrators. A re-run of the shared deployment exits 0 with each step already installed.
- As `adminUsername`, without elevating, open `bootstrap-host.log` in Notepad. Do not click Explorer's "Continue" prompt: it would add your account to the folder's ACL and the next bootstrap would fail closed.
- In an elevated Windows PowerShell 5.1 on vm-shared, make `C:\Temp\t\downloads\planted` with `cmd /c mklink /J`, pointing at `C:\Temp\target`, which holds a file. Then run `cmd /c rmdir /s /q C:\Temp\t`. It passes if it prints nothing, `Test-Path C:\Temp\t` is `False`, and `C:\Temp\target`'s file survives.
- `pip-shared` accepts the DNS label `dm-shared` in westus2.
- `C:\ProgramData\DMBootstrap\bootstrap-dmauth.log` shows `[OK]` for every step and no `[FAIL]`. A redeploy after win-acme keeps both 443 SNI bindings and logs `rule 'DMAuth HTTP to HTTPS' already in place`.
- `applicationHost.config` holds exactly six `add` elements under DMAuthApi's `environmentVariables` and one redirect rule in `<location path="DMAuthApi">`.
- http on both hosts returns 301 to https, `/.well-known/acme-challenge/x` is not redirected, and a deep SPA route serves index.html with the four headers and `connect-src 'self' https://<api host>`.
- In SSMS, `IIS APPPOOL\DMAuthApi`'s `DMAuth` user is only in `db_datareader` and `db_datawriter`.
- The two `wacs.exe` lines (docs/deployment.md section 10.2) accept their flags and create the 443 SNI bindings. Section 11's `Invoke-Sqlcmd` applies the idempotent script.
- In a non-production run, removing the crypto role and recycling DMAuthApi puts "An error occurred while reading the key ring." in `appi-dmauth`'s `exceptions`. Restore the role afterwards.

Open human checks already in `.sir/backlog.md`, each made against the deployed host or GitHub, so no checkout is needed (by D5, the DoD13 row now says to make or retire the last four before the teardown):

- 20261123-0703-codebase-audit: make the pull request workflow a required status check on `main` (RP-004).
- 20261207-1907-swa-security-headers: after that PR deploys, check the SPA's security headers and CSP on the deployed host.
- 20261209-2014-ci-test-gate: on the first push to `main` after that PR merged, check that each deploy waits on its tests.
- 20261210-0058-data-protection-hardening: after that PR deploys, check that the production key ring is encrypted.
- 20261210-0058-data-protection-hardening: after that PR deploys, check the one-time sign-out from the new application name.

## 3. What ran

- **T1** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 3 reviews · 2 rounds · 0 redispatches · f523c90, then 5f23d6a
- **T2** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · ea844e9
- **T3** · sir-architect, then sir-reviewer · architecture · opus / opus · 5 reviews · 3 rounds · 0 redispatches · 27e7ba4, then c1ca6ec, then 57c92c8

T1's two revision rounds are this gate's fix-now for D2 and D3. In revision round 1 the directory ACL and a parsed Organization check were added. Its re-review found the Organization compared with culture-aware `-cne`, which accepted `Microsoft Corporation` with a trailing NUL or an invisible character (blocking B1). Revision round 2 made that comparison and the SID, OID and hash comparisons ordinal, and its re-review passed. T3's revision round 1 is the fix-now for N1 and N2, and its re-review passed with one advisory, N4. Revision round 2 is the fix-now for N4, and its re-review passed with the `contradicts` finding D13. Revision round 3 is D13's answer, past the two-round cap, and its re-review passed with one advisory, N5. `state.json` records T3's `revisionRounds` as 2, because its schema caps the field at 2. The third round is in the task's `note` and is counted in `reviewRounds`, so section 5's total is one more than the per-task fields add up to. T3's second implementer dispatch and second review came from amendment A1, not from a revision or a crash, so they count no round.

Other dispatches: sir-architect (opus) for the decomposition, and sir-git (haiku) for `init-session`, six task commits, and one message amendment on T2's commit (commit-task wrote 09bd036; the message was amended at readback to ea844e9, content unchanged).

Amendments: 1.

- **A1** · `manifest.json`, authorised by E5 · before: T3.20 named the failure as "startup failure in the bootstrap log or the API returning 500.30" · after: missing vault secrets or the Secrets User role fail startup (500.30); a missing Crypto Service Encryption User role leaves the API running, logs a key-ring load error at startup to Application Insights, and makes sign-in return 500; no pointer to the Windows Application log for the API's own entries.

Change surface: `aa9c627..57c92c8` (merge-base with `main` to the tip of `feat/azure-infra-bicep`), 6 commits, 17 files changed, 2337 insertions and 23 deletions. `git diff aa9c627..57c92c8` gives the full diff. GitHub performs the merge after this gate under PR mode, so there is no local merged tree to compare.

## 4. Advisory findings

- **Correctness risks: 5**. N5 is open; N1 to N4 were dispositioned earlier at this gate (section 1):
  - **N5** · `docs/deployment.md:147-153` (T3 round-5 A1): the runbook does not say how to tell that the removal worked. `cmd /c rmdir /s /q` exits 0 even when it leaves files or folders behind: a file held open (X2) or a subfolder that denies the caller (X3) leave the tree in place, with only a message on stderr. It fails closed, because re-running the shared deployment hits `[FAIL] Startup` again, but that costs a wasted deployment. A folder carrying an explicit deny entry would need `takeown /r` and `icacls /reset` first, and the runbook gives no route for that (untested elevated). The reviewer's fix is one line after `:150`: the command prints nothing, and `Test-Path C:\ProgramData\DMBootstrap` prints `False`.
  - **N1** · `docs/deployment.md:134` and `:145` (T1 round-2 A3): the runbook sent the operator into `C:\ProgramData\DMBootstrap` without saying to elevate, and Explorer's "Continue" prompt would make the next bootstrap fail closed. Fixed in c1ca6ec: elevated-PowerShell wording at :134, :145, :220 and :419, plus a one-time Continue warning at :134.
  - **N2** · `docs/deployment.md` (T1 round-2 A4): the runbook had no entry for `[FAIL] Startup: ... is not restricted`. Fixed in c1ca6ec: a section 4.1 entry at :147-153.
  - **N3** · `infra/scripts/bootstrap-dmauth.ps1:243-245` (T1 round-2 A5): when `C:\ProgramData\DMBootstrap` is absent, bootstrap-dmauth creates it with `New-Item`, so the folder inherits `C:\ProgramData`'s ACL, and every later bootstrap-host run fails closed. Unreachable in the runbook's order. Carried to the backlog.
  - **N4** · `docs/deployment.md:150` (T3 round-3 A1): the remedy's `Remove-Item -Recurse -Force` might follow a planted junction. Fixed in c1ca6ec. Its re-review contradicted the premise, and that became D13, done in 57c92c8.

The same re-review's A6 records the cost of failing closed: any user who creates the folder first blocks the bootstrap until an administrator deletes it. It asks for no action. T1 A1 and A2, and T2 A1 and A5, were handed to T3 as runbook content, and T3's review found all four in the runbook (docs/deployment.md:145, :136 and :144, :235 and :425, :426). T2 A3 is the same finding as D1. T3's round-1 A1 was resolved in round 2, and round-2 A2 is a corrected note in `reviews/T3.md`.

## 5. Metrics

- **userInteractions** · 4 (Gate 1, Gate 2, the E5 escalation, and this Gate 3; the closeout question and these re-presentations are part of this gate)
- **escalationsRaised** · 5 (E1 and E2 at Gate 1, E3 and E4 at Gate 2, E5 during implement)
- **reviewRounds** · 5. That is T1's two revision rounds for D2 and D3, and T3's three for N1, N2, N4 and D13, all of them this gate's fixes. T3's amendment-caused review is excluded. The per-task `revisionRounds` fields add up to 4, because the schema caps T3's at 2 (section 3).
