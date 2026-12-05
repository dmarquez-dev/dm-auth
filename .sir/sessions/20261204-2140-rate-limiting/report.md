sir-sdlc 1.0.62 — Gate 3 report — 20261204-2140-rate-limiting

## 1. Decisions needed

**D1:** E2 was answered at Gate 2 by deferring the question of what production `Connection.RemoteIpAddress` holds behind the App Service front end. Which of E2's options goes to the backlog?

- **Measure it before external clients integrate** ← *recommended*: the row this gate adds is a measurement, not a guess. It ships the limiter as Gate 1 decided, and whether the platform enables forwarded headers itself could not be confirmed (Microsoft Learn: Configure ASP.NET Core to work with proxy servers and load balancers; Configure an ASP.NET Core app for Azure App Service (Linux)).
- **Set `ASPNETCORE_FORWARDEDHEADERS_ENABLED=true` on the App Service**: a deployment change with no code. It makes `RemoteIpAddress` the client address from `X-Forwarded-For`, but the flag trusts every proxy, so a client could spoof its partition.
- **Add `UseForwardedHeaders` in code, limited to `X-Forwarded-For` and the App Service networks**: the precise fix, but it reverses a Gate 1 decision and is work for a new session.

## 2. Acceptance criteria

- **T1** · backend · 15 criteria · 15 met
- **T2** · test · 16 criteria · 16 met

Rows resting on a demonstration: 14 criteria across 13 demonstrations.

- **T1-2, T1-5** · met · injected defect: in the implementer's injection, setting `IntegrationTestFactory.cs:64` Login PermitLimit to `"1"` made 6 LoginUserTests return 429, and the file was reverted byte-identical (`cmp`). For T1-5, the line-64 injection shows the `UseSetting` value is the value enforced.
- **T2-1** · met · reviewer-reproduced: with `[EnableRateLimiting(Login)]` removed at `UserController.cs:73`, `LoginAsync_WithThreeRequestsAndPermitLimitOfTwo_RejectsOnlyTheThirdWith429` failed: "statusCodes[2] … found Unauthorized 401". Reverted.
- **T2-2** · met · reviewer-reproduced: with the Register attribute removed at `UserController.cs:38`, the test failed: "… found Created 201". Reverted.
- **T2-3** · met · reviewer-reproduced: with the Token attribute removed at `AuthController.cs:326`, it failed: "… found BadRequest 400" (exact filter, Total 1). Reverted.
- **T2-4** · met · reviewer-reproduced: with the Revoke attribute removed at `AuthController.cs:411`, it failed: "… found BadRequest 400". Reverted.
- **T2-5** · met · reviewer-reproduced: with `Headers.RetryAfter = …` deleted at `RateLimiterOptionsExtensions.cs:93`, it failed: "TryGetValues("Retry-After" …) to be True, but found False". Reverted.
- **T2-6** · met · reviewer-reproduced: with the partition key at `RateLimiterOptionsExtensions.cs:45` made `"constant"`, the test failed: "secondAddressFirstStatus not to be 429, but it is". Reverted.
- **T2-7** · met · reviewer-reproduced: with a null-address `GetNoLimiter` branch added at `RateLimiterOptionsExtensions.cs:44`, it failed: "secondStatus … found Unauthorized 401". Reverted.
- **T2-8** · met · reviewer-reproduced: with `.RequireRateLimiting(RateLimitingPolicyNames.Login)` added to `app.MapControllers()` at `Program.cs:255`, all five discovery requests returned 429. Reverted.
- **T2-9** · met · reviewer-reproduced: with `UseRateLimiter` moved before `UseCors("AllowSpa")` at `Program.cs:251-252`, the test failed: "TryGetValues("Access-Control-Allow-Origin" …) … found False". Reverted.
- **T2-10** · met · reviewer-reproduced: with Token PermitLimit set to 31 at `appsettings.json:40`, it failed: "Token.PermitLimit to be 30, but found 31". Reverted.
- **T2-11** · met · reviewer-reproduced: with `&& WindowSeconds >= 1` dropped at `Program.cs:118`, the four WindowSeconds rows failed and the four PermitLimit rows passed. Reverted.
- **T2-12** · met · reviewer-reproduced: with the Token `UseSetting` deleted at `IntegrationTestFactory.cs:66`, the test failed: "Token.PermitLimit to be 1000000, but found 30". Reverted.

Every row is in `reviews/T1.md` and `reviews/T2.md`.

**Coverage, as mapped at Gate 2, amended where an amendment changed a contract, and checked at Gate 3:** D1 to D12 are met, and all 8 contract rows are `called` or `applied`. One exception:

- **D13** Backlog row 15 deleted · uncovered at Gate 2; Gate 2 D4 made it the orchestrator's, checked by `grep -c "IW-005" .sir/backlog.md` printing `0` over the records commit · applied after approval: its evidence is the backlog edit that approval triggers.

**Limits:** none — every verification command ran in the worktree.

**Human checks:** this session asked for none, as at Gate 1, which listed none. Two from earlier sessions are still open in `.sir/backlog.md`. Each stays open unless you tell me it has been done:

- **Consent form posts to the API** (asked by 20261123-0703-codebase-audit, audit FE-003). It needs the deployed app, after the next deploy:
  1. Sign in on the deployed SPA.
  2. Open `/consent?client_id=<registered client>&redirect_uri=<its registered redirect URI>&scope=openid&state=s&code_challenge=<43-char S256 challenge>&code_challenge_method=S256` directly.
  3. Click Allow.
  Pass: the browser lands on the redirect URI with `code=` and `state=s` in its query, after a 302 from the API host. Fail: a 404 or 405 from the Static Web Apps host.
- **README section 3 link renders on GitHub** (asked by 20261204-0008-local-sql-dev). It needs GitHub, with `main` pushed:
  1. Open `README.md` on `main` on GitHub.
  2. Under `## Configuration`, find the Key Vault Secrets paragraph.
  3. Click its `§ 3` link.
  Pass: the page scrolls to "3. Set Up the Development Environment". Fail: the page does not move or lands elsewhere.

## 3. What ran

- **T1** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · 6b63ea6
- **T2** · sir-test-engineer, then sir-reviewer · test · opus / opus · 1 review · 0 rounds · 0 redispatches · 229b402

Plus `sir-architect` (opus) for the decomposition, and `sir-git` (haiku) for `init-session`, `commit-T1` and `commit-T2`.

Change surface: `04ba0b7..229b402` (`git merge-base main feat/rate-limiting` to the tip of `feat/rate-limiting`), 2 commits: 15 files changed, 843 insertions, 0 deletions. `git diff 04ba0b7..229b402` shows the full diff. Under PR mode GitHub performs the merge after this gate, so there is no local merged tree to compare.

## 4. Advisory findings

Contract gaps: 1

- `src/DMAuth.Web/Common/RateLimiting/RateLimiterOptionsExtensions.cs:91`: `WriteRetryAfterAsync` sets `Retry-After` only when the lease carries `RetryAfter` metadata, but contract §5 says the header is "always present on a 429". It holds because the .NET 10 `FixedWindowRateLimiter` with `QueueLimit` 0 always attaches the metadata, and T2's Retry-After test confirms it (T1 A1).

Correctness risks: 4

- `src/DMAuth.Web/Common/RateLimiting/RateLimiterOptionsExtensions.cs:75`: an IPv6 client can move across its delegated /64 prefix and get a fresh window at each address, and IPv4-mapped IPv6 addresses are not normalized. Contract §4 freezes the key as `RemoteIpAddress.ToString()`, so a fix needs a contract amendment (T1 A3, automated security review, flagged HIGH).
- `src/DMAuth.Web/Program.cs:252`: the limiter is unaware of proxies. Gate 1 already decided against forwarded-headers middleware, and E2's deferred row, D1 above, already holds the work (T1 A4, automated security review, flagged MEDIUM).
- `src/DMAuth.Web/Program.cs:124`: counters live in one process, so under App Service scale-out the effective limit is the configured limit times the instance count (T1 A5, automated security review, flagged MEDIUM).
- `src/DMAuth.Web/Users/UserController.cs:73`: login has no per-account limit, so a distributed brute force against one account is not capped (T1 A6, automated security review, flagged MEDIUM).

Session conduct: 2

- T1 (`reviews/T1.md` A2): the implementer's report does not say where it kept its pre-injection snapshot and its appsettings copy. Nothing was found outside T1's own scratch directory, and `git status --short` lists only owned paths.
- T2 (`reviews/T2.md` A2): the implementer was barred from git reads, so it checked its reverts with `cmp` against scratch baselines. Before the review, the orchestrator's `git diff --exit-code --stat 6b63ea6 -- src tests/DMAuth.Tests.Integration/Common` exited 0.

Test and CI concerns: 1, in `reviews/T2.md`.

## 5. Metrics

These count this session's interactions, and the closeout question is one of them. Log lines from before 1.0.42 counted the push question separately.

- userInteractions: 3
- escalationsRaised: 2
- reviewRounds: 0
