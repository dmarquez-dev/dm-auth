sir-sdlc 1.0.62 — Gate 3 report — 20261209-0041-email-canonical-key

**Decisions needed:** none blocking — no escalation was raised and no review found a blocking finding; Gate 3 asks a disposition on 1 item the spec routed out of scope.

## 2. Acceptance criteria

32 criteria across 3 tasks, 32 met, counted by `validate.mjs criteria` over `manifest.json`.

- **T1** · backend · 14 criteria · 14 met
- **T2** · backend · 12 criteria · 12 met
- **T3** · database · 6 criteria · 6 met

Criteria resting on a demonstration, in the review files' own words (10 criteria, 11 demonstrations):

- **T1-1** · met · red step: EmailPolicyTests.cs:81-87 holds exactly the seven inputs (U+200B, U+00A0, U+FEFF, U+FF55, U+0001, U+1F600 as `😀`, a plain space), each inside the address; all 7 cases red at base with the scoped filter (Failed 10/28 overall).
- **T1-3** · met · injected defect: the single `trimmedValue.AsSpan()` changed to `value.AsSpan()`; the test failed (3/39 failed).
- **T1-4** · met · red step: at base the actual value was `"  user@example.com "`.
- **T1-5** · met · red step: base accepts the zero-width space.
- **T1-6** · met · injected defect: the `TryCreate` occurrence of `ToCanonicalForm(value),` replaced with `value.ToLowerInvariant(),`; the `"  User@Example.com "` case failed.
- **T1-7** · met · injected defect: `_ = new Email(value!);` inserted as the first statement of `TryCreate`; all 5 cases failed.
- **T1-8** · met · injected defect: `Validate` plus `throw new DomainException(...)` inserted in `Rehydrate` after `ThrowIfNull`; the test failed with `DomainException`.
- **T2-6** · met · red step; injected defect: at startRef `secondStatus` was 429 where 400 was expected; injecting a raw-email acquisition at line 62 (the first of two `await next();` sites) failed with 429, reverted with a byte comparison.
- **T2-7** · met · reviewer-reproduced: deleting the printable-ASCII block in `EmailPolicy.cs` (lines 45-48 and the blank line after) failed the test with `Expected variantStatus to be HttpStatusCode.BadRequest {value: 400}, but found HttpStatusCode.Unauthorized {value: 401}.`; restored, `git diff --quiet` printed CLEAN, rebuilt, test passed.
- **T3-3** · met · red step: red at startRef, failed with `DomainException: Email must contain only printable ASCII characters` at Email.cs:36, `Failed: 1`; the test file was edited after (escape repair, LF to CRLF) and shown red again against the startRef converter.

Every row lives in `reviews/T1.md`, `reviews/T2.md` and `reviews/T3.md`. T3-6 (`dotnet test` exits 0 on the final tree) is met on the reading "a run after that build reports no failure": the first of two review runs failed 3 of 240 integration tests, all `RateLimitingSettingsTests.Startup_WithRateLimitingValueOfZero_ThrowsOptionsValidationException` cases, and the second passed 382/382 unit and 240/240 integration.

**Coverage, as mapped at Gate 2 and checked at Gate 3:** 8 of 9 definition-of-done rows met and 3 of 3 contract operations called (O1 `called (pre-existing)` through `LoginUserHandler.cs:28`, O2 and O3 `called`), every Gate 2 prediction confirmed. A `called` row means something calls the operation, not that a user can reach it. Exception: DoD9 (remove the backlog row "Give one account one rate-limit key") was uncovered at Gate 2 as the orchestrator's own row; its end state is `applied after approval`, settled by this gate's backlog edit.

**Limits:** none — every verification command ran in the worktree.

**Human checks:** none from this session (Gate 1 listed none). One still open in `.sir/backlog.md`, from 20261207-1907-swa-security-headers, the row that opens "After this session's PR deploys, check the SPA's security headers": it needs the deployed Static Web Apps host, so it is made after a deploy, not from this worktree:

1. Run `curl -sI https://<swa host>/` and `curl -sI https://<swa host>/consent`. Pass: both list `Content-Security-Policy` ending `frame-ancestors 'none'`, `X-Frame-Options: DENY`, `X-Content-Type-Options: nosniff` and `Referrer-Policy: strict-origin-when-cross-origin`.
2. With the DevTools Console open, sign in on the deployed SPA and open the Clients and Profile pages. Pass: no `Refused to ... Content Security Policy` message, and calls to the API succeed.
3. Run an authorization-code flow from a registered client through the deployed consent screen, once with Allow and once with Deny. Pass: `code=` and `state` on Allow, `error=access_denied` on Deny, no CSP violation.
4. Load the deployed `/consent` inside an `<iframe>` on another origin. Pass: the browser refuses to render it.

## 3. What ran

- **T1** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · eaf307d
- **T2** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · f007d71
- **T3** · sir-database-engineer, then sir-reviewer · database · opus / opus · 1 review · 0 rounds · 0 redispatches · c81c492

Also dispatched: sir-git (haiku) for `init-session` and the three task commits, and sir-architect (opus) for the decomposition.

**Change surface:** `4fcc9cc..c81c492` (merge-base of `main` and `fix/email-canonical-key` to the branch tip), 3 commits, 8 files changed, 388 insertions, 20 deletions. `git diff 4fcc9cc..c81c492` shows it in full. Under PR mode GitHub performs the merge after this gate, so there is no local merged tree to compare.

## 4. Advisory findings

- **Test and CI concerns:** 3, in `reviews/T1.md`, `reviews/T2.md` and `reviews/T3.md`.
- **Cosmetics:** 2, in `reviews/T1.md`.

## 5. Metrics

- **userInteractions:** 3 (Gate 1, Gate 2, Gate 3; the closeout question is part of Gate 3)
- **escalationsRaised:** 0
- **reviewRounds:** 0
