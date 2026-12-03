sir-sdlc 1.0.62 — Gate 3 report — 20261203-1803-token-single-use

**Decisions needed:** none blocking — Gate 3 asks a disposition on 3 findings in section 4, on the 2 items the spec routed to the backlog, and on 1 backlog citation this session's diff moved; T1's one blocking finding was closed in revision round 1.

## 2. Acceptance criteria

77 criteria across 6 tasks, 77 met (`validate.mjs criteria` on `manifest.json`).

- **T1** · backend · 14 criteria · 14 met
- **T2** · test · 18 criteria · 18 met
- **T3** · database · 8 criteria · 8 met
- **T4** · backend · 16 criteria · 16 met
- **T5** · backend · 11 criteria · 11 met
- **T6** · backend · 10 criteria · 10 met

Amended criteria:

- **T2-9** · met · amended (A2, from E6): the criterion now excepts `ChangeUserPasswordTests.cs:94`, where criterion 16 limits the edit to the status; under the amended text the reviewer's round-1 evidence shows the other eight sites carry the new status plus the body or `error`.

Criteria resting on a demonstration, in the review files' words (54 criteria, 39 demonstrations):

- **T1-1** · red step: `Validate_With44CharacterBase64UrlChallenge_ReturnsNonCompliant` red at startRef ("found True"), passes in reviewer's 291/0 run.
- **T1-2** · red step: `Validate_With43CharacterChallengeContainingPeriod_ReturnsNonCompliant` red at startRef, passes now.
- **T1-4** · red step: `Validate_WithInvalidBase64UrlChars_ReturnsViolationNotListingPeriod` asserts NotContain("'.'"), red at startRef.
- **T1-9** · red step: the 42-character test asserts PropertyName CodeVerifier, red at startRef.
- **T1-7** · injected defect: injection `MinimumLength = 43` -> 42 at the single site :10 failed the 42-character test; revert checked with cmp, read back at :10.
- **T1-13** · injected defect: an injection at the single site CodeChallengePolicy.cs:33 ("exactly" -> "precisely"; :6 excluded as an XML doc line) failed both tests 2/8; revert confirmed by cmp.
- **T1-11** · reviewer-reproduced: reviewer's filtered integration run 43/0.
- **T1-12** · reviewer-reproduced: reviewer's unit run: Failed 0, Passed 291.
- **T2-3, T2-4, T2-5, T2-7, T2-8, T2-11, T2-12, T2-13, T2-14, T2-15** · red step (T2-3, -5, -7, -8, -11, -14, -15 also reviewer-reproduced): implementer: three identical runs of 17 failed / 36 passed, plus a re-red after renaming the helpers (run 4 identical); reviewer re-run matches; each of the 17 failures maps to a criterion site.
- **T3-1** · reviewer-reproduced: `grep -rnE "IsRowVersion|IsConcurrencyToken"` over Configurations prints 2 lines; the same pattern at f525a6f over src/DMAuth.Infrastructure finds nothing.
- **T3-4** · reviewer-reproduced: `ls .../Migrations | grep -v Designer | grep -vc Snapshot` prints 5.
- **T3-5** · reviewer-reproduced: `grep -c IsConcurrencyToken` on the snapshot prints 2.
- **T3-6** · reviewer-reproduced: `has-pending-model-changes` printed "No changes have been made to the model since the last migration." with the migration in place.
- **T3-8** · reviewer-reproduced: the build reported 0 warnings and 0 errors; the unit suite reported Failed 0, Passed 291.
- **T4-5** · red step: RevokeByUserAsync_WhenRotationCommitsBeforeSaveOnSqlite_LeavesNoLiveTokenOfUser was red at startRef with DbUpdateConcurrencyException.
- **T4-6** · red step: in-memory twin, red at startRef with "Conflicts were detected ... {'RevokedAt'}".
- **T4-7** · red step: RevokeByTokenFamilyAsync_WhenRotationCommitsBeforeSaveOnSqlite_LeavesNoLiveTokenInFamily was red at startRef.
- **T4-3** · injected defect: replacing the single `ExecuteAsync` site (:125) with a bare call raised "does not support user-initiated transactions"; the site was reverted and read back.
- **T4-4** · injected defect: moving the staged loop above `BeginTransactionAsync` (:143) failed the test; it was reverted and read back.
- **T4-8, T4-9** · injected defect: changing the catch at :79 to InvalidOperationException turned each test red.
- **T4-10** · injected defect: removing `ChangeTracker.Clear()` at :83 turned the SQLite recovery test red.
- **T4-1** · reviewer-reproduced: build has 0 errors; both interfaces match the frozen contracts, with comments and CR stripped.
- **T4-11** · reviewer-reproduced: 10/10 passed; the csproj adds only Microsoft.EntityFrameworkCore.Sqlite 10.0.15.
- **T4-12** · reviewer-reproduced: the handler diff against f525a6f is empty, and the filter reports 4 passed / 0 failed.
- **T4-13** · reviewer-reproduced: unit suite: 291 passed / 0 failed.
- **T4-16** · reviewer-reproduced: `grep -rn "Racing"` over Persistence prints nothing.
- **T5-1** · injected defect: a fall-through-to-success injection at the single site, ExchangeTokenHandler.cs:162, failed the test; reverted with cmp IDENTICAL.
- **T5-2** · injected defect: injected at the single site, RotateTokenHandler.cs:116; failed, then reverted.
- **T5-4** · injected defect, reviewer-reproduced: swapping in SaveChangesAsync at RevokeTokenHandler.cs:74 made the rotation-first Racing test fail with 500.
- **T5-3** · red step: Handle_WhenRevocationLosesRaceToRotation_ReturnsSuccess red at startRef with ReceivedCallsException.
- **T5-7, T5-9** · red step: every cited site's test is red in the one filtered run (21 failed / 23 passed / 44).
- **T5-6** · reviewer-reproduced: both of the criterion's greps print nothing.
- **T5-8** · reviewer-reproduced: `grep -cE "Returns(NotFound|Forbidden|Unauthorized)\(\)"` prints :0 for both files.
- **T5-10** · reviewer-reproduced: unit suite: 294 passed, 0 failed.
- **T6-2** · red step: startRef run 16 failed / 37 passed.
- **T6-4** · injected defect: at the single InvalidGrant site (AuthController.cs:529), the `message` body injection turned ExchangeTokenTests red, 2/22 (WhenCodeNotFound, Racing); reverted (cmp exit 0) and read back.
- **T6-1** · reviewer-reproduced: filtered run 0 failed / 53 passed.
- **T6-3** · reviewer-reproduced: implementer three runs of 5/5; reviewer rerun 5/5.
- **T6-5, T6-6, T6-7, T6-8, T6-9** · reviewer-reproduced: ApiControllerBase.cs and ExceptionHandlingMiddleware.cs have empty diffs against f525a6f; RevokeTokenTests, the two validator tests and the three no-store tests are green; `git diff --stat 70fab17` shows only AuthController.cs; build 0 errors; unit suite 294 passed / 0 failed.

Every row lives in `reviews/T1.md` to `reviews/T6.md`.

**Coverage, as mapped at Gate 2, amended where an amendment changed a contract, and checked at Gate 3:** all 15 definition-of-done rows met and all 4 contract operations called (3 of them by callers present at f525a6f); all 4 predictions confirmed; no exceptions.

**Limits:** none — every verification command ran in the worktree.

**Human checks:** this session asked for none, as Gate 1 listed none. One check is still open in `.sir/backlog.md`, from 20261123-0703-codebase-audit ("After the next deploy, check that the consent form posts to the API"), unchanged by this session:

1. Sign in on the deployed SPA.
2. Open `/consent?client_id=<registered client>&redirect_uri=<its registered redirect URI>&scope=openid&state=s&code_challenge=<43-char S256 challenge>&code_challenge_method=S256` directly.
3. Click Allow. Pass: the browser lands on the redirect URI with `code=` and `state=s` in its query, after a 302 from the API host. Fail: a 404 or 405 from the Static Web Apps host.

It runs against a deployment, not the session worktree, so nothing here launches the software.

## 3. What ran

- **T1** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 2 reviews · 1 round · 0 redispatches · 8885a62 (dispatched a second time after E5/A1 widened its owns, not after a crash)
- **T2** · sir-test-engineer, then sir-reviewer · test · opus / opus · 1 review · 0 rounds · 0 redispatches · 207a450 (message amended from d2b4911, content unchanged)
- **T3** · sir-database-engineer, then sir-reviewer · database · opus / opus · 1 review · 0 rounds · 0 redispatches · 3dcfab5
- **T4** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · f1d9d44
- **T5** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · 70fab17
- **T6** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · 4a2eea9

Every commit went through sir-git on haiku.

**Change surface:** `f525a6f..4a2eea9`, 6 commits, 38 files changed, 3140 insertions, 149 deletions (`git diff --stat f525a6f..4a2eea9`). The full diff is `git diff f525a6f..4a2eea9`. Under PR mode GitHub performs the merge after this gate, so there is no local merged tree to compare.

**Amendments (2):**

- **A1** · `manifest.json` · from E5: T1 owned 6 paths; it now owns 7, adding `tests/DMAuth.Tests.Unit/Domain/ValueObjects/CodeChallengeTests.cs`.
- **A2** · `manifest.json` · from E6: T2 criterion 9 now excepts `ChangeUserPasswordTests.cs:94`, where criterion 16 limits the edit to the status.

## 4. Advisory findings

Contract gaps: 1

- `src/DMAuth.Infrastructure/Persistence/DmAuthDbContext.cs:165-179` (T4): the in-memory branch revokes the loaded tokens as tracked `Revoke()` updates, which carry the `RevokedAt` check, so it does not keep the contract's "performs no concurrency token check and never causes a concurrency conflict", a sentence that also ships in `src/DMAuth.Domain/Interfaces/IRefreshTokenRepository.cs:23-24` and `:41`; affects only the in-memory test provider.

Correctness risks: 1

- `src/DMAuth.Infrastructure/Persistence/DmAuthDbContext.cs:143-148` (T4): on a relational provider, a context holding a tracked, modified RefreshToken inside the staged set conflicts on its own save, because the bulk update runs before the tracked UPDATE; T5's review found no current path that reaches it.

Session conduct: 1

- T6: for criteria 5 and 6 the implementer used `cmp` against the main checkout as a stand-in for byte identity with f525a6f; the orchestrator's and the reviewer's `git diff` both confirm the files are unchanged.

Test and CI concerns: 6, in `reviews/T1.md`, `reviews/T2.md`, `reviews/T3.md` and `reviews/T5.md`.

Cosmetics: 4, in `reviews/T1.md`, `reviews/T2.md`, `reviews/T5.md` and `reviews/T6.md`.

## 5. Metrics

- **userInteractions** · 6: the 5 stops `state.json` recorded before this gate, and this Gate 3, the closeout question among it.
- **escalationsRaised** · 6: E1 to E6, all resolved.
- **reviewRounds** · 1: T1's revision round 1, the sum of the Rounds cells above.
