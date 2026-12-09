sir-sdlc 1.0.62 — Gate 3 report — 20261208-2002-login-hardening

## 1. Decisions needed

Both come from the automated security review run on T2's commit 17a6f12 and recorded in `reviews/T2.md`. Neither is a criterion failure: all 14 of T2's criteria hold.

**D1:** S1 (tool rated HIGH), a normalization differential. The account filter keys on `Email.Trim().ToLowerInvariant()` (`LoginAccountRateLimitFilter.cs:62-64`), while the account lookup compares in SQL Server under the column's collation. `EmailPolicy.Validate` checks only emptiness, length and `@`, and `UserConfiguration.cs` sets no collation on `Email` (re-read at 52481f0). So an email variant with characters the collation ignores, such as zero-width characters, could reach the same account row under a fresh partition key. This is plausible but was not demonstrated. What should happen to it?

- **Defer to the backlog** ← *recommended*: canonicalize and restrict email characters in `Email` or `EmailPolicy`, so that one account row has one key. This is a domain change beyond this session's contract. Evidence: repo (`EmailPolicy.cs`, `UserConfiguration.cs`).
- **Amend C1 O2 now**: the filter would also reject or strip format and zero-width characters before keying. This is partial, because it does not cover collation equalities. Evidence: judgment.
- **Accept as is**: the per-IP limit still bounds each address. Evidence: judgment.

**D2:** S2 (tool rated MEDIUM), a third party can lock an account out. Every attempt counts, so anyone who knows an email can spend that account's 10 attempts per 900 s and deny the owner a login for the window. This is the Gate 1 default ("every attempt counts"), also stated in C1 O2. What should happen to it?

- **Keep it as an accepted tradeoff** ← *recommended*: Gate 1 accepted it, and contracts/login-account-rate-limit.md O2 states it.
- **Defer to the backlog**: count only failed attempts, or add a separate per-(account, IP) partition. Evidence: judgment.

## 2. Acceptance criteria

46 criteria, 46 met (`validate.mjs criteria` on `manifest.json`). Every row lives in `reviews/T1.md`, `reviews/T2.md` and `reviews/T3.md`.

- **T1** · backend · 15 criteria · 15 met
- **T2** · backend · 14 criteria · 14 met
- **T3** · test · 17 criteria · 17 met

These 18 demonstration rows cover 19 criteria. T3-10 and T3-11 share one row:

- **T1-2** · met · injected defect: injecting the work-factor-4 replacement at line 23 failed `DummyHash_ComparedWithHashOfAPassword_HasTheSameWorkFactor` (`$2a$04$` against `$2a$12$`). Reverted and checked with `cmp`. Re-shown red after the CRLF conversion.
- **T1-3** · met · injected defect: the expression-bodied rewrite at lines 21-27 failed `DummyHash_ReadTwice_ReturnsTheSameValue`. Reverted and checked with `cmp`. Re-shown red after the CRLF conversion.
- **T1-5** · met · injected defect: deleting the call (lines 34-36) failed the test with `ReceivedCallsException`.
- **T1-6** · met · injected defect: injecting `_ = passwordHasher.Hash(request.Password);` at line 33 failed it.
- **T1-7** · met · injected defect: removing the return (lines 37-38) failed it, but with `NullReferenceException` (see advisory A1).
- **T1-8** · met · injected defect: injecting a dummy `Verify` after `FindByEmailAsync` (new line 30) failed it with "Actually received 2 matching calls".
- **T2-7** · met · injected defect (supporting): replacing `EmptyResult` at filter:132 with `StatusCodeResult` gave a ProblemDetails body (implementer, reverted, checked with `cmp`). The criterion itself rests on the grep and a code read.
- **T3-1** · met · reviewer-reproduced: with `[ServiceFilter<LoginAccountRateLimitFilter>]` removed at UserController.cs:74, the LoginAccountRateLimitFilterTests filter gave Failed: 7, Passed: 1. The cited test failed with `Expected thirdStatus to be ... 429, but found ... 401`.
- **T3-2** · met · reviewer-reproduced: with `.ToLowerInvariant()` deleted at filter.cs:64, only the case-folding test failed (401 where 429 was expected).
- **T3-3** · met · reviewer-reproduced: with `.Trim()` deleted at filter.cs:63, only the whitespace test failed (401 where 429 was expected).
- **T3-4** · met · reviewer-reproduced: with the key at filter.cs:62-64 replaced by `"login"`, only `LoginAsync_WithTwoEmailsTwiceEachAndAccountPermitLimitOfTwo_RejectsNone` failed.
- **T3-5** · met · injected defect: with the acquisition moved after `next()` (filter.cs:66-76) and skipped on OkObjectResult, the test failed with `Expected thirdStatus ... 429, but found ... OK {value: 200}`. It was shown red again after the const-to-var edit.
- **T3-6** · met · injected defect: with the Retry-After statement at filter.cs:127 deleted, the test failed with `TryGetValues("Retry-After"...) to be True, but found False`.
- **T3-7** · met · injected defect: with the ObjectResult injection at filter.cs:132, the test failed with `Expected body to be empty, but found "{"message":"Too many requests."}"`.
- **T3-8** · met · amended by A1 · reviewer-reproduced: with `app.UseCors("AllowSpa");` deleted at Program.cs:263, the cited test failed on `Access-Control-Allow-Origin`. The per-IP CORS test failed with it, as the amended criterion states. A1 changed the injection from `Response.Clear()` in the filter to deleting `UseCors`.
- **T3-9** · met · injected defect: with 901 at appsettings.json:37, the test failed with `Expected settings.LoginAccount.WindowSeconds to be 900, but found 901`.
- **T3-10, T3-11** · met · reviewer-reproduced: with `settings.LoginAccount,` removed at Program.cs:118, the `(key: "RateLimiting:LoginAccount:PermitLimit")` and `(key: "RateLimiting:LoginAccount:WindowSeconds")` cases failed: no OptionsValidationException was thrown.
- **T3-12** · met · reviewer-reproduced: with IntegrationTestFactory.cs:65 deleted, `Startup_WithIntegrationTestFactory_BindsEveryPermitLimitToOneMillion` failed with `Expected settings.LoginAccount.PermitLimit to be 1000000, but found 10`.

**Coverage** (as mapped at Gate 2, and checked at Gate 3): all 9 definition-of-done rows are met, and both C1 operations are `called`, each prediction confirmed. O1 is called at `Program.cs:118` and `LoginAccountRateLimitFilter.cs:31`. O2 is called at `UserController.cs:74`.

**Limits:** none — every verification command ran in the worktree.

**Human checks:** this session has none. Gate 1 also listed none. One check is still open in `.sir/backlog.md`: the row from 20261207-1907-swa-security-headers that opens "After this session's PR deploys, check the SPA's security headers". It runs against the deployed Static Web Apps host, not a local stack:

1. Run `curl -sI https://<swa host>/` and `curl -sI https://<swa host>/consent`. Pass: both list `Content-Security-Policy` (ending `frame-ancestors 'none'`), `X-Frame-Options: DENY`, `X-Content-Type-Options: nosniff` and `Referrer-Policy: strict-origin-when-cross-origin`.
2. With the DevTools Console open, sign in on the deployed SPA and open the Clients and Profile pages. Pass: no `Refused to ... Content Security Policy` message appears, and calls to `app-dmauth-api.azurewebsites.net` succeed.
3. Run an authorization-code flow from a registered client through the deployed consent screen, once with Allow and once with Deny. Pass: Allow lands on the redirect URI with `code=` and `state`, Deny lands there with `error=access_denied`, and no CSP violation appears.
4. Load the deployed `/consent` inside an `<iframe>` on another origin. Pass: the browser refuses to render it.

## 3. What ran

- **T1** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · ed9a9c1
- **T2** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · 17a6f12 (message amended from e209f3a, tree unchanged)
- **T3** · sir-test-engineer, then sir-reviewer · test · opus / opus · 1 review · 0 rounds · 0 redispatches · 52481f0
- **Operations** · sir-architect (decomposition, opus) · sir-git (init-session, commit-T1, commit-T2, amend-message-T2, commit-T3, haiku)

Change surface: `f0ff5f8..52481f0` on `fix/login-hardening`, 3 commits, 16 files changed, 662 insertions(+), 16 deletions(-). `git diff f0ff5f8..52481f0` shows the full diff. Under PR mode GitHub performs the merge after this gate, so there is no local merged tree to compare.

Amendments: 1.

- **A1** · `manifest.json` · authorized by E1 · T3 criterion 8's reviewer injection changed from `context.HttpContext.Response.Clear();` in the filter's rejection branch to deleting `app.UseCors("AllowSpa");` from Program.cs (line 263 at 17a6f12). The old injection could not fail, because CORS adds its headers when the response starts.

## 4. Advisory findings

- session conduct: 1
  - T1 (`reviews/T1.md` A2): the implementer ran one forbidden git command, a read-only `git show`, which failed with `cannot change to` before reaching the repository. It wrote nothing.
- test and CI concerns: 4, in `reviews/T1.md` (A1), `reviews/T2.md` (A1) and `reviews/T3.md` (A1, A2).
- cosmetics: 1, in `reviews/T2.md` (A2).

## 5. Metrics

- **userInteractions** · 4: Gate 1, Gate 2, escalation E1 and this Gate 3. The closeout question is part of this gate.
- **escalationsRaised** · 1 (E1, which T3 raised over criterion 8).
- **reviewRounds** · 0
