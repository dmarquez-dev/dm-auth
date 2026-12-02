sir-sdlc 1.0.62 — Gate 3 report — 20261202-1809-token-client-auth

**Decisions needed:** none blocking — Gate 3 asks a disposition on 5 findings in section 4; both escalations resolved with no deferred action.

## 2. Acceptance criteria

- **T1** · test · 23 criteria · 23 met
- **T2** · backend · 12 criteria · 12 met
- **T3** · backend · 11 criteria · 11 met
- **T4** · backend · 5 criteria · 5 met
- **T5** · backend · 23 criteria · 23 met

Not met: none.

Demonstrations (10 demonstrations over 27 criteria):

- **T1 red step** · criteria 2, 3, 4, 5, 6, 7, 9, 11, 12, 14, 15, 16, 17, 18, 20 · red step, reviewer-reproduced: Reviewer re-ran the criterion's filtered serial command: `Failed! - Failed: 14, Passed: 38, Skipped: 0, Total: 52`; the failing names are exactly the criterion's 14, each failing on a status-code or discovery assertion, not setup.
- **T2 inactive-user guard** · criteria 2, 5, 6 · red step, reviewer-reproduced: RotateTokenHandler.cs:95 `if (user is null || !user.IsActive)` → `if (user is null)`; ExchangeTokenHandler.cs:122–125 `if (!user.IsActive)` block removed: Failed 3, Passed 1, Total 4 (the 3 new inactive-user tests failed with "Expected result.IsSuccess to be False, but found True."); revert read back identical.
- **T3 criterion 4** · red step, injected defect: red before the call existed, then (after a whitespace-only test edit) red again with the call at :48-50 deleted — ReceivedCallsException, "Failed: 1, Passed: 7"; revert read back IDENTICAL by `cmp`.
- **T3 criterion 6** · injected defect: Both negatives failed under the original criterion-8 injection ("Failed: 2, Passed: 6").
- **T3 criterion 8** · injected defect · amended (A1: the injection moves the RevokeByUserAsync call together with an `await unitOfWork.SaveChangesAsync` before the current-password check): the named `FullyQualifiedName=` filter failed with rotate 401 instead of 200, "Failed: 1, Total: 1"; revert read back IDENTICAL by `cmp`.
- **T4 discovery** · criteria 2, 3 · red step, reviewer-reproduced green: red runs failed at OidcDiscoveryTests.cs:101 against base `["none"]` and at line 125 on the missing property; both pass in the reviewer's filtered run.
- **T5 criterion 9** · injected defect: removed `&& token.ClientId == client.Id` at RevokeTokenHandler.cs:67: "Did not expect token.RevokedAt to have a value", Failed 1 of 13; revert `cmp` rc=0.
- **T5 criterion 17** · injected defect: `token.Revoke();` removed at RevokeTokenHandler.cs:69: rotate returned 200 instead of 401; revert `cmp` rc=0.
- **T5 criterion 18** · injected defect: ClientCredentialReader.cs:48 header argument replaced by `StringValues.Empty` (forces R5): 400 instead of 200; revert `cmp` rc=0.
- **T5 criterion 19** · injected defect: the file's only two `WebUtility.UrlDecode` calls replaced with the raw halves: 400 instead of 200; revert `cmp` rc=0.

Every row lives in `reviews/T1.md` to `reviews/T5.md`.

**Coverage** (as mapped at Gate 2, amended where an amendment changed a contract, and checked at Gate 3): all 16 definition-of-done rows met, and all 7 contract rows applied (they declare HTTP rules, not callable operations); no exceptions.

**Limits:**

- `npm --prefix src/DMAuth.Client run test` · not runnable: re-probed at 0e504eb in the worktree: 'vitest' is not recognized as an internal or external command, exit=1 (no node_modules).

## 3. What ran

- **T1** · sir-test-engineer, then sir-reviewer · test · opus / opus · 1 review · 0 rounds · 0 redispatches · 548b4f4
- **T2** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · 48e7571
- **T3** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · 038e98a
- **T4** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · ec7a1a4
- **T5** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · 0e504eb

Also dispatched: sir-architect (decomposition, opus) and sir-git (init-session and five task commits, haiku).

Amendments (1):

- **A1** · `manifest.json` · authorized by E2: T3 criterion 8's injection was "the RevokeByUserAsync call temporarily moved to before the current-password check"; it is now "the RevokeByUserAsync call followed by an await unitOfWork.SaveChangesAsync moved to before the current-password check".

Change surface: `229f014..0e504eb` (merge-base with `main` to the tip of `fix/token-client-auth`), 5 commits, 25 files changed, 1508 insertions, 49 deletions. `git diff 229f014..0e504eb` shows it in full. Under PR mode GitHub performs the merge after this gate, so there is no local merged tree to compare.

## 4. Advisory findings

Correctness risks: 3

- src/DMAuth.Application/Features/Users/ChangePassword/ChangeUserPasswordHandler.cs:48: a password change revokes refresh tokens only; the user's unused authorization codes and already-issued access tokens stay valid (post-commit security review, MEDIUM).
- src/DMAuth.Infrastructure/Persistence/Repositories/RefreshTokenRepository.cs:39: `RevokeByUserAsync` reads then revokes tracked entities, so a rotation committing concurrently with the password change can create a token the revocation misses; same family as backlog DB-001 (post-commit security review, MEDIUM).
- src/DMAuth.Application/Features/Auth/RevokeToken/RevokeTokenValidator.cs:22: the `Must(StartsWith)` rule also fires when ClientId is empty, so an empty client id yields two validation messages; the outcome is still the V1 400.

Session conduct: 2

- T5, src/DMAuth.Web/Auth/ClientAuthentication/ClientCredentialReader.cs:39: `ReadAsync` takes no CancellationToken and uses `request.HttpContext.RequestAborted`, against the backend discipline's "every async method accepts one", forced by the frozen criterion's "HttpRequest as its only parameter".
- T3, `manifest.json` criterion 9 refers to a "// Assert section", but ChangeUserPasswordHandlerTests.cs has no `// Assert` comments.

Test and CI concerns: 3, in `reviews/T1.md` and `reviews/T2.md`.

Cosmetics: 1, in `reviews/T1.md`.

## 5. Metrics

- **userInteractions** · 4: Gate 1, Gate 2, the E2 escalation, and this gate.
- **escalationsRaised** · 2
- **reviewRounds** · 0
