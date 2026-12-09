sir-sdlc 1.0.62 — Gate 3 report — 20261209-1756-integration-test-flakes

**Decisions needed:** none blocking — Gate 3 asks a disposition on 4 findings in section 4.

## 2. Acceptance criteria

- **T1** · test · 10 criteria · 10 met
- **T2** · test · 7 criteria · 6 met · 1 not applicable (criterion 5, the no-cause branch: the cause was found)
- **T3** · test · 4 criteria · 4 met

Criteria resting on a demonstration (6 criteria, 6 demonstrations):

- **T1 c2** · met · red step: Test in new `Common/StartupFailureTestFactoryTests.cs`; forcing is `TaskCompletionSource.Wait(30s)` on container disposal, no fixed delay; `uniq -c` over `runs/red/*.txt` gives 20 `Failed: 1` lines, each with the ODE at `StartupFailureTestFactory.cs:line 42`
- **T1 c5** · met · injected defect: `grep -n '"0"'` finds only line 79 now, only line 77 at startRef; `inject5.txt` shows `Failed: 10, Passed: 2, Total: 12` with 10 "but no exception was thrown"; `cmp` of the pre-injection copy identical
- **T1 c7** · met · reviewer-reproduced: `runs/classes/*.txt` holds 20 `Passed: 16, Total: 16` and 0 ODE lines; reviewer's rerun matched
- **T2 c3** · met · red step, reviewer-reproduced: c3red/ 20 `Failed! … Total: 1` and 20 `exit 1`, each with the 500 assertion; c3green/ 20 `Passed!`, 20 `exit 0`; reviewer reproduced 3/3 red and 3/3 green
- **T2 c7** · met · red step: Test file last written 11:23:09, before the red build 11:23:18; only later change was the fix (11:25:44), picked up by the green build (11:25:54)
- **T3 c3** · met · reviewer-reproduced: Same command over the 10 T3 files: 0 each; positive control over the 20 T1 red-step files: 3 each

Every criterion's verdict is in `reviews/T1.md`, `reviews/T2.md` and `reviews/T3.md`.

**Coverage**, as mapped at Gate 2, amended where an amendment changed a contract, and checked at Gate 3: DoD1 to DoD5 met; the session froze no contracts, so there are no operation rows.

- **DoD6** · uncovered at Gate 2, the orchestrator's row (Gate 2 D3) · applied after approval: the Gate 3 backlog edit removes the 20261205-0132-client-registration-consistency row (T3 passed) and the 20261202-1809-token-client-auth row (T2 found and fixed a cause)

**Limits:** none — every verification command ran in the worktree.

**Human checks:** this session asks none (Gate 1 listed none). One check is still open in `.sir/backlog.md`:

- **20261207-1907-swa-security-headers, the SPA security headers on the deployed host.** It needs the deployed Static Web Apps host, not a local stack, and this session changed nothing it covers. Steps, from the row:
  1. Run `curl -sI https://<swa host>/` and `curl -sI https://<swa host>/consent`. Pass: both list `Content-Security-Policy` (ending `frame-ancestors 'none'`), `X-Frame-Options: DENY`, `X-Content-Type-Options: nosniff` and `Referrer-Policy: strict-origin-when-cross-origin`.
  2. With the DevTools Console open, sign in on the deployed SPA and open the Clients and Profile pages. Pass: no `Refused to ... Content Security Policy` message, and calls to `app-dmauth-api.azurewebsites.net` succeed.
  3. Run an authorization-code flow from a registered client through the deployed consent screen, once with Allow and once with Deny. Pass: each lands on the redirect URI, with `code=` and `state` on Allow and `error=access_denied` on Deny, and no CSP violation.
  4. Load the deployed `/consent` inside an `<iframe>` on another origin. Pass: the browser refuses to render it.

## 3. What ran

- **T1** · sir-test-engineer, then sir-reviewer · test · opus / opus · 1 review · 0 rounds · 0 redispatches · 7ea1714
- **T2** · sir-test-engineer, then sir-reviewer · test · opus / opus · 1 review · 0 rounds · 1 redispatch · 7fc6a4b
- **T3** · sir-test-engineer, then sir-reviewer · test · opus / opus · 1 review · 0 rounds · 0 redispatches · no commit (verification only, `owns: []`)

T2's redispatch: the first run ended incomplete when the harness stopped its background run script under memory pressure, before the criterion-2 experiment ran (`log.md`). `state.json` carries no `redispatches` field; the count is read from `log.md`'s two `DISPATCH T2` lines.

Every `sir-git` dispatch ran on haiku: `init-session`, `commit-T1`, `commit-T2`.

**Change surface:** `9be3d56..7fc6a4b` (merge-base of `main` and `fix/integration-test-flakes` to the branch tip), 2 commits, 9 files changed, 370 insertions, 5 deletions, all under `tests/DMAuth.Tests.Integration`. `git diff 9be3d56..7fc6a4b` shows it in full. GitHub performs the merge after this gate, so no merged tree exists locally to compare.

## 4. Advisory findings

Correctness risks: 2

- `tests/DMAuth.Tests.Integration/Common/StartupFailureTestFactory.cs:31-52`: the `CreateHost` override copies the base's Build then Start and omits `TryConfigureServerPort`. That step matters only after `UseKestrel(int)`, which no fixture calls, but a future Mvc.Testing version that adds steps to the base `CreateHost` would have them silently dropped (T1).
- `tests/DMAuth.Tests.Integration/Common/IntegrationTestFactory.cs:125-129` (at 7fc6a4b): unverified whether evicting a cache entry disposes the RSA inside the cached provider. If it does, production could also reach a disposed key. There is no evidence either way (T2).

Session conduct: 2

- T2's hand-off: the orchestrator read `c1/` while the first agent's run script was still running and wrote "filtered 23/30" on the re-dispatch line in `log.md`, but `c1/` held all 30 filtered runs. The second agent then re-ran 30 filtered runs (`c1b/`) beyond criterion 1's bound. The re-dispatch was still needed for the criterion-2 experiment (T2).
- T3's report gives a "240 + 1 + 1" breakdown of its 242 tests without attributing it to a count. The 242 itself is attributed and verified (T3).

Test and CI concerns: 4 (`reviews/T1.md`, `reviews/T2.md`, `reviews/T3.md`)

Cosmetics: 3 (`reviews/T1.md`, `reviews/T2.md`)

## 5. Metrics

- **userInteractions:** 3 (Gates 1, 2 and 3; the closeout question is part of Gate 3)
- **escalationsRaised:** 0
- **reviewRounds:** 0
