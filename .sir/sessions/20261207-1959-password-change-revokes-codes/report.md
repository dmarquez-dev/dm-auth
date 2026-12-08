sir-sdlc 1.0.62 — Gate 3 report — 20261207-1959-password-change-revokes-codes

**Decisions needed:** none blocking. E1 was resolved at Gate 1, and its deferred half (the security stamp) is asked under spec routing. E2 was resolved by amendment A1. Gate 3 asks a disposition on 1 finding in section 4.

## 2. Acceptance criteria

- **T1** · database · 26 criteria · 26 met
- **T1 revision round 1** · database · 7 review criteria (R1–R7) · 7 met
- **T2** · backend · 14 criteria · 14 met
- **T3** · test · 9 criteria · 9 met

Demonstrations: 27 criteria rest on 23 demonstrations, quoted from the review files.

- **T1 C2** · met · injected defect: `RevokedAt = expiresAt;` as the constructor's last statement fails it; revert read back IDENTICAL.
- **T1 C3** · met · injected defect: deleting the one `RevokedAt = DateTimeOffset.UtcNow;` in Revoke() fails it; revert read back.
- **T1 C4** · met · injected defect: deleting the Revoke() guard alone fails it (Failed 1 / Passed 9).
- **T1 C6, C12** · met · injected defect: deleting the code-revocation foreach in CommitInTransactionAsync fails both.
- **T1 C7** · met · injected defect: deleting the load-and-revoke block in CommitWithoutTransactionAsync fails it.
- **T1 C8** · met · injected defect: deleting the `&& authCode.UsedAt == null` conjunct fails it.
- **T1 C9** · met · injected defect: deleting `authCode.UserId == userId` fails it (Failed 1 / Passed 4).
- **T1 C10, C11** · met · injected defect: the immediate awaited ExecuteUpdateAsync body fails both.
- **T1 C13, C14** · met · injected defect: reducing only the RevokedAt statement to `authCode.RevokedAt);` (the IsConcurrencyToken deletion) fails both.
- **T1 C15** · met · injected defect: deleting the catch-block `_stagedAuthorizationCodeRevocations.Clear();` (one of two occurrences) fails it (Failed 1 / Passed 10).
- **T1 C18** · met · red step: has-pending-model-changes before `migrations add` reports pending changes, exit 1; the reviewer's run after it exits 0.
- **T1 R3** (revision round 1) · met · reviewer-reproduced: deleting only the two Clear lines in the CommitAsync catch (:176-177) gave "Failed: 1, Passed: 0"; restored from backup, `cmp` identical, test passed again.
- **T2 C1** · met · injected defect: D1 deleted the `RevokeUnusedByUserAsync` call and turned it red.
- **T2 C2** · met · injected defect: D2 moved the call below the save, red.
- **T2 C3, C4** · met · injected defect: D3 moved the call above `if (!passwordHasher.Verify(...))`, red.
- **T2 C5** · met · injected defect: D4 deleted the revoked branch, red.
- **T2 C6** · met · injected defect: D5 replaced the return with `RejectReusedCodeAsync`, red with ReceivedCallsException.
- **T2 C7** · met · injected defect: D6 moved the branch above `if (authCode.UsedAt.HasValue)`, red.
- **T2 C8** · met · injected defect: D7 moved the branch above the expiry check, red.
- **T3 C1** · met · reviewer-reproduced: deleting the `RevokeUnusedByUserAsync(...)` statement in ChangeUserPasswordHandler.cs gave Failed 2, Passed 8.
- **T3 C2** · met · reviewer-reproduced: removing `authCode.UserId == userId &&` in AuthorizationCodeRepository.cs gave Failed 1, Passed 9.
- **T3 C3** · met · reviewer-reproduced: the two `await` lines inserted before `return Result.Unauthorized("Current password is incorrect.");` gave Failed 1, Passed 9.
- **T3 C4** · met · reviewer-reproduced: `authCode.RevokedAt)\n.IsConcurrencyToken();` → `authCode.RevokedAt);` gave Failed 1, Passed 9.

Amended:

- **T2 C10** · met · amended (A1): "asserts with FluentAssertions only" became "asserts values with FluentAssertions (never xUnit `Assert.*`) and verifies calls with NSubstitute `Received` / `DidNotReceive`". It is met under the amended text; `grep -n 'Assert\.'` over both test files printed nothing.

Every criterion's verdict is in `reviews/T1.md`, `reviews/T2.md` and `reviews/T3.md`.

**Coverage**, as mapped at Gate 2 and checked at Gate 3: all 10 definition-of-done items are met. All 5 contract operations are reached. O1, O2 and O3 are `called`, and all three predictions are confirmed. O4 and O5 are `applied`. There are no exceptions.

**Limits:** none — every verification command ran in the worktree.

**Human checks:** this session asked for none, the same as Gate 1 (zero). One check from an earlier session is still open in `.sir/backlog.md`:

- **20261207-1907-swa-security-headers: check the SPA's security headers after that session's PR deploys.** It runs against the deployed host (`main` after merge #40), not this worktree:
  1. Run `curl -sI https://<swa host>/` and `curl -sI https://<swa host>/consent`. Pass: both list `Content-Security-Policy` (ending `frame-ancestors 'none'`), `X-Frame-Options: DENY`, `X-Content-Type-Options: nosniff` and `Referrer-Policy: strict-origin-when-cross-origin`.
  2. Open the DevTools Console, sign in on the deployed SPA, and open the Clients and Profile pages. Pass: no `Refused to ... Content Security Policy` message, and calls to `app-dmauth-api.azurewebsites.net` succeed.
  3. Run an authorization-code flow from a registered client through the deployed consent screen, once with Allow and once with Deny. Pass: Allow lands with `code=` and `state`, Deny lands with `error=access_denied`, and there is no CSP violation.
  4. Load the deployed `/consent` inside an `<iframe>` on another origin. Pass: the browser refuses to render it.

## 3. What ran

- **T1** · sir-database-engineer, then sir-reviewer · database · opus / opus · 2 reviews · 1 round · 0 redispatches · 56b88b5, then 97a3de0 (revision round 1, the Gate 3 fix-now)
- **T2** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · 394cd3c
- **T3** · sir-test-engineer, then sir-reviewer · test · opus / opus · 1 review · 0 rounds · 0 redispatches · 30c7982

Other dispatches: sir-architect (decomposition, opus), and sir-git (init-session, commit-T1, amend-message-T1, commit-T2, commit-T3 and commit-T1 for revision round 1, haiku). T1 was first committed as fa0f9a7. Its message claimed a failed save discards the staged revocation, so the message was amended to 56b88b5 with the tree unchanged.

Amendments: 1.

- **A1** · `manifest.json` · authorised by E2: T2 acceptance[9] "asserts with FluentAssertions only" became "asserts values with FluentAssertions (never xUnit `Assert.*`) and verifies calls with NSubstitute Received / DidNotReceive", with the Substitutes discipline cited.

Change surface: `46e3218..97a3de0`, 4 commits, 19 files changed, 1529 insertions, 26 deletions. `git diff 46e3218..97a3de0` shows it in full. Under PR mode GitHub performs the merge after this gate, so there is no local merged tree to compare.

## 4. Advisory findings

Contract gaps: 1

- `src/DMAuth.Domain/Interfaces/IAuthorizationCodeRepository.cs:27-28`: this doc comment says a failed save discards the staged revocation. On the in-memory provider only, `CommitWithoutTransactionAsync` has already turned the staged revocations into tracked `Revoke()` changes (`DmAuthDbContext.cs:242`, `:261`) before `base.SaveChangesAsync` (`:263`). If that save throws, those tracked revocations stay in the change tracker, and a later save on the same context would persist them. The `CommitAsync` summary states this; the interface comment does not. The refresh-token path behaves the same way, and the relational path is unaffected (T1 revision round 1 review).

The earlier contract gap, a failed `SaveChangesAsync` keeping the staged lists, was fixed in revision round 1 (97a3de0).

Test and CI concerns: 3. See `reviews/T1.md`, `reviews/T2.md` and `reviews/T3.md`.

Cosmetics: 2. See `reviews/T1.md` and `reviews/T3.md`.

## 5. Metrics

- **userInteractions:** 4. That is Gate 1, Gate 2, the E2 escalation and this Gate 3, which stays one interaction across its re-presentation after the fix. The closeout question rides inside this gate. Log lines from before 1.0.42 counted the push question separately.
- **escalationsRaised:** 2
- **reviewRounds:** 1 (T1's revision round 1, the Gate 3 fix)
