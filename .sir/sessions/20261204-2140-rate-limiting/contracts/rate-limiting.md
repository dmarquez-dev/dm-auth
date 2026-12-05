<!-- frozen: 20261204-2140-rate-limiting, Gate 2 -->

# Rate limiting contract

Producer: T1. Consumer: T2 (tests through every item below). Types: `RateLimitingSettings.cs` and `FixedWindowPolicySettings.cs` in this directory, whose source homes T1 owns.

## 1. Configuration keys

Section `RateLimiting` (`RateLimitingSettings.SectionName`). Eight keys, each an `int`:

| Key | Default declared in `src/DMAuth.Web/appsettings.json` |
|---|---|
| `RateLimiting:Login:PermitLimit` | `10` |
| `RateLimiting:Login:WindowSeconds` | `60` |
| `RateLimiting:Register:PermitLimit` | `10` |
| `RateLimiting:Register:WindowSeconds` | `60` |
| `RateLimiting:Token:PermitLimit` | `30` |
| `RateLimiting:Token:WindowSeconds` | `60` |
| `RateLimiting:Revoke:PermitLimit` | `30` |
| `RateLimiting:Revoke:WindowSeconds` | `60` |

- The defaults live in `appsettings.json` only. `FixedWindowPolicySettings` has no property initializers, so a key no configuration source supplies binds to `0`.
- `appsettings.Development.json` and `appsettings.Production.json` declare no `RateLimiting` key. Production tunes a limit through an App Service setting (`RateLimiting__Login__PermitLimit`) or Key Vault secret (`RateLimiting--Login--PermitLimit`).

## 2. Binding and validation

- Bound once with `AddOptions<RateLimitingSettings>().Bind(<the RateLimiting section>).Validate(...).ValidateOnStart()`, as `ClientSettings` is at `src/DMAuth.Web/Program.cs:96-103` (at 04ba0b7).
- Valid when every one of the eight values is `>= 1`. No upper bound.
- Error case: any value `< 1` (including a missing key, which binds to `0`) fails host start-up with `Microsoft.Extensions.Options.OptionsValidationException`, thrown from `WebApplicationFactory<Program>.CreateClient()` in a test host. No request is ever served with an invalid limit.
- A value that is not an integer fails binding at start-up with `InvalidOperationException` (the configuration binder's own error). Not a tested case in this session.
- The limiter reads its limits from the bound `RateLimitingSettings`, never from `IConfiguration` directly, so a value supplied through any configuration source (including `UseSetting` in a test host) is the value enforced.

## 3. Endpoints and policies

| Endpoint | Action (at 04ba0b7) | Settings property |
|---|---|---|
| `POST /api/users/login` | `src/DMAuth.Web/Users/UserController.cs:69` | `Login` |
| `POST /api/users/register` | `src/DMAuth.Web/Users/UserController.cs:35` | `Register` |
| `POST /connect/token` | `src/DMAuth.Web/Auth/AuthController.cs:323` | `Token` |
| `POST /connect/revoke` | `src/DMAuth.Web/Auth/AuthController.cs:407` | `Revoke` |

- Each endpoint has its own named policy and its own counters. Exhausting one endpoint's limit does not affect another's.
- Algorithm: fixed window, `PermitLimit` and `Window = TimeSpan.FromSeconds(WindowSeconds)` from the settings property, `QueueLimit = 0` (no queueing).
- Every request that reaches a limited endpoint consumes a permit, whatever status the action would return (400, 401, 409 included). The limiter runs before model binding and before the action.
- No global limiter. No endpoint other than these four carries a policy, so every other endpoint (for example `GET /.well-known/openid-configuration`) is never answered 429.
- Policy names are internal to T1 (declared and used only in T1's files) and are not part of this contract.

## 4. Partition key

- Partition: `HttpContext.Connection.RemoteIpAddress`, as its `ToString()` form. No forwarded-headers middleware is registered; `X-Forwarded-For` is ignored.
- Fallback: when `RemoteIpAddress` is `null`, the request falls into one shared partition for all such requests, per policy. A null address never throws and never bypasses the limit.
- Two distinct non-null addresses never share a partition.

## 5. Rejection response

- Status: `429 Too Many Requests` (`RateLimiterOptions.RejectionStatusCode`; the framework default would be 503).
- Header `Retry-After`: always present on a 429. Value: the lease's `MetadataName.RetryAfter`, as whole delta-seconds rounded up, minimum `1`, written as invariant-culture digits only (`"60"`, never a date, never a fraction). For a fixed window it is never greater than the policy's `WindowSeconds`.
- Body: empty.
- The action does not run; nothing is written to the database.

## 6. Pipeline position

`UseRateLimiter()` runs after `UseCors("AllowSpa")` and before `UseAuthentication()` (pipeline at `src/DMAuth.Web/Program.cs:210-214`, at 04ba0b7). Consequence a consumer may rely on: a rejected request from an origin listed in `Cors:AllowedOrigins` carries `Access-Control-Allow-Origin` for that origin, so the SPA can read the 429.

## 7. Normal integration test host

`tests/DMAuth.Tests.Integration/Common/IntegrationTestFactory.cs` (T1) sets each of the four `PermitLimit` keys to `1000000` with `builder.UseSetting(...)`, beside its existing `UseSetting` calls. `WindowSeconds` keeps the `appsettings.json` value. A host derived from it with `WithWebHostBuilder(builder => builder.UseSetting(key, value))` overrides a key, as `ProgramTests.Startup_WithMalformedClientBaseUrl_ThrowsOptionsValidationException` overrides `Client:BaseUrl` (`tests/DMAuth.Tests.Integration/Common/ProgramTests.cs:71-72`, at 04ba0b7).
