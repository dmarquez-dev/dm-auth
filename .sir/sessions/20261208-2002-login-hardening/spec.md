# Login hardening

Make an unknown email cost the same password verification as a known one, and limit login attempts per account as well as per client IP.

## Context

- `LoginUserHandler` returns on `user is null` without hashing (`src/DMAuth.Application/Features/Users/Login/LoginUserHandler.cs:29` at f0ff5f8), so response time tells a registered email from an unregistered one although the message is the same (backlog, audit DA-005).
- `POST /api/users/login` is limited per client IP only, by the `Login` fixed-window policy (`src/DMAuth.Web/Program.cs:133-135`, `src/DMAuth.Web/Users/UserController.cs:73` at f0ff5f8). A brute force spread over many addresses against one account is unbounded (backlog, 20261204-2140-rate-limiting T1 advisory A6).
- The login body is JSON bound by `[FromBody] LoginRequest`, so the rate-limiter middleware, which runs before model binding, does not have the email.

## Definition of done

- [ ] D1 An unknown-email login runs exactly one `IPasswordHasher.Verify`, against a dummy hash computed once by the stored-password hasher at the same work factor; the response is unchanged (401, `Invalid email or password.`).
- [ ] D2 A known-email login still runs exactly one `Verify`, against the stored hash.
- [ ] D3 Logins for one email are limited per fixed window across client addresses: with an account limit of 2, the third login from a third address is 429.
- [ ] D4 The account key folds case and surrounding white space; different emails keep separate windows.
- [ ] D5 Every login attempt counts against the account window, successful or not.
- [ ] D6 The account 429 has a whole-seconds `Retry-After` computed as the per-IP 429's, an empty body, and the CORS header for an allowed origin.
- [ ] D7 Limit and window are `RateLimiting:LoginAccount` settings (defaults 10 and 900), and start-up fails when either is below 1.
- [ ] D8 The per-IP `Login` policy and the other endpoints' limits are unchanged.
- [ ] D9 `dotnet build src/DM-Auth.sln` reports 0 warnings and 0 errors; the unit and integration suites report Failed: 0, with a known intermittent failure rerun alone and both runs reported.

## Scope

The two backlog rows above: the dummy-hash verification in `LoginUserHandler` (with `IPasswordHasher.DummyHash` on the hasher) and a per-account limit on `POST /api/users/login`, applied by an action filter after model binding, with its setting, validation and tests.

### Not in scope

- Measuring production `RemoteIpAddress` behind the App Service front end (backlog row from 20261204-2140-rate-limiting); it stays open in the backlog.
- Rate-limit counters shared across scale-out instances (backlog row from 20261204-2140-rate-limiting); the per-account counters are in memory and per process, as the per-IP ones are, and that row stays open.

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| Where is the per-account limit applied? | An MVC action filter, `LoginAccountRateLimitFilter`, on `UserController.LoginAsync`, after model binding and after `[ApiController]`'s automatic 400 | 1 | C1 O2 placement reasoning; `UserController.cs:73-78`, `ApiControllerBase.cs:11`, `ApiControllerBase.cs:28-41`, `Program.cs:251-255` at f0ff5f8 |
| How is the account key normalized? | `Trim()` then `ToLowerInvariant()`; the `Email` value object lowercases but does not trim | 1, 3 | `Email.cs:35`, `EmailPolicy.cs:19-40` at f0ff5f8; Microsoft Learn, "= (String comparison or assignment)", Remarks: SQL Server ignores trailing spaces in `=` |
| What are the account limit defaults? | `PermitLimit` 10, `WindowSeconds` 900 (Gate 2 decision D1) | 4 | Architect's judgment; the per-IP `Login` default is 10 per 60 s (`appsettings.json:31-34`). The e2e setup logs in one shared user per run (`src/DMAuth.Client/tests/e2e/auth.setup.ts:21`), so more than 10 local e2e runs in 15 minutes would hit the limit |
| Do requests rejected by the per-IP limit or by a 400 count against the account? | No: only requests that reach the action filter consume a permit | 1 | `Program.cs:252` (`UseRateLimiter`) runs before `Program.cs:255` (`MapControllers`); `[ApiController]` automatic 400 runs before action filters |
| What body does the account 429 have? | Empty, as the per-IP 429's | 1 | `RateLimiterOptionsExtensions.cs:82`, `:146-156` at f0ff5f8 |
| Where does the dummy hash live? | `IPasswordHasher.DummyHash`, built by `BcryptPasswordHasher` through its own `Hash` and cached per instance; the hasher stays a singleton | 1 | `BcryptPasswordHasher.cs:12-18`, `DependencyInjection.cs:57` at f0ff5f8 |
| Where does the hasher's own test go? | `tests/DMAuth.Tests.Integration/Security/BcryptPasswordHasherTests.cs`, because the unit project does not reference Infrastructure (Gate 2 decision D2) | 1 | `tests/DMAuth.Tests.Unit/DMAuth.Tests.Unit.csproj:28-29`; `tests/DMAuth.Tests.Integration/DMAuth.Tests.Integration.csproj:33` |
| Can tasks build concurrently? | No: one worktree's `bin/` and `obj/` are shared, so the tasks run as a chain T1 → T2 → T3 | 1 | `manifest.json` `dependsOn`; 20261208-1819-password-changed-stamp spec Assumptions |
| Who injects defects where? | T1 into its own production files; T3's reviewer into T2's committed files; the chain leaves no concurrent peer | 1 | `manifest.json` criteria and `dependsOn` |
| Is the flaky zero-value theory extended? | Yes, by two `LoginAccount` cases, with a failing run rerun alone and both runs reported | 1 | `.sir/backlog.md` row on `Startup_WithRateLimitingValueOfZero_ThrowsOptionsValidationException` (20261205-0132-client-registration-consistency) |

## Contracts

- [C1 — per-account login rate limit](contracts/login-account-rate-limit.md): O1 `RateLimitingSettings.LoginAccount`, O2 `LoginAccountRateLimitFilter` on `POST /api/users/login`.

T1's change has no boundary with another task and so no contract.

## Open questions

None.
