# Contract C1: per-account login rate limit

Markdown fallback: most of this contract is configuration and HTTP semantics, which no C# declaration form carries. The signatures below are declarations only. Every declaration lives in the source file named under its operation, owned by T2; consumers use those files, never this one. No product or test file cites this path. Line citations are at f0ff5f8.

T1's change (the dummy hash on the unknown-email login branch) has no boundary with another task, so it has no contract: `IPasswordHasher.DummyHash`, `BcryptPasswordHasher` and `LoginUserHandler` are declared, implemented and tested by T1 alone, as T1's criteria state.

## O1. `RateLimitingSettings.LoginAccount` (owner T2; consumer T3)

File: `src/DMAuth.Web/Common/Settings/RateLimitingSettings.cs`

```csharp
public FixedWindowPolicySettings LoginAccount { get; set; } = new();
```

- Bound from configuration keys `RateLimiting:LoginAccount:PermitLimit` and `RateLimiting:LoginAccount:WindowSeconds`, through the existing `AddOptions<RateLimitingSettings>().Bind(...)` at `src/DMAuth.Web/Program.cs:110-112`.
- `src/DMAuth.Web/appsettings.json` declares `"LoginAccount": { "PermitLimit": 10, "WindowSeconds": 900 }` inside its `RateLimiting` block. No `appsettings.{Environment}.json` declares a `RateLimiting` block at f0ff5f8 (`grep -n '"RateLimiting"' src/DMAuth.Web/appsettings*.json` prints only `appsettings.json:30`), and none gains one.
- Validated on start with the other four: the `.Validate(...)` at `src/DMAuth.Web/Program.cs:113-119` includes `settings.LoginAccount` in the set it checks, so a `PermitLimit` or `WindowSeconds` below 1 fails start with `OptionsValidationException` and the existing message `RateLimiting: every PermitLimit and WindowSeconds must be at least 1.`
- `tests/DMAuth.Tests.Integration/Common/IntegrationTestFactory.cs` sets `RateLimiting:LoginAccount:PermitLimit` to `1000000` beside the four existing overrides (lines 64-67), so no test is answered 429 by the account limit unless it lowers it on a derived host. The window keeps its appsettings value.

## O2. Per-account limit on `POST /api/users/login` (owner T2; consumer T3)

File: `src/DMAuth.Web/Common/RateLimiting/LoginAccountRateLimitFilter.cs`, a `sealed` MVC action filter (`IAsyncActionFilter`) named `LoginAccountRateLimitFilter`, applied to `UserController.LoginAsync` (`src/DMAuth.Web/Users/UserController.cs:77`) and to no other action, beside the unchanged `[EnableRateLimiting(RateLimitingPolicyNames.Login)]` at line 73.

### Placement and why

- **Not in the rate-limiter middleware.** The login body is JSON bound by `[FromBody] LoginRequest` (`UserController.cs:78`); the middleware (`app.UseRateLimiter()`, `Program.cs:252`) runs before model binding and would have to read and buffer the body itself (Gate 1 default; dotnet discipline, Requests and responses).
- **Not in the Application layer.** A 429 with `Retry-After` is HTTP vocabulary: `ResultError` has no rate-limit category and `ApiControllerBase.MapError` (`src/DMAuth.Web/Common/ApiControllerBase.cs:28-41`) maps the five it has; carrying a retry delay through `TypedResult` would add a category and a field for one endpoint. The per-IP limit already lives in the Web layer (`src/DMAuth.Web/Common/RateLimiting/`).
- **Not inline in `LoginAsync`.** An action filter runs after model binding and after `[ApiController]`'s automatic 400 for an invalid model (`ApiControllerBase` carries `[ApiController]`, `ApiControllerBase.cs:11`), keeps the action body unchanged, and is opted into by attribute exactly as the per-IP policy is.

### Behaviour

- Partition key: the bound `LoginRequest.Email`, trimmed of leading and trailing white space and then lower-cased with `ToLowerInvariant()`. Lower-casing matches the `Email` value object (`src/DMAuth.Domain/ValueObjects/Email.cs:35`), which the handler uses for the lookup. Trimming is added because the value object does not trim (`Email.cs:26-35`; `EmailPolicy.Validate` does not reject surrounding white space, `src/DMAuth.Domain/Policies/EmailPolicy.cs:19-40`) and SQL Server's `=` treats `'abc'` and `'abc '` as equal (Microsoft Learn, "= (String comparison or assignment)", Remarks), so without trimming a trailing-space variant would reach the same account under a fresh window.
- If the action argument is absent, or its `Email` is null or white space, the filter acquires nothing and calls the next delegate.
- Limiter: a fixed window per partition key, `PermitLimit` and `Window` from O1 (`WindowSeconds` as seconds), `QueueLimit` 0. Counters are held for the process lifetime of the application (one limiter instance shared by every request), in memory and per process, as the per-IP counters are (backlog row on scale-out counters, out of scope).
- Every request that reaches the filter consumes one permit for its key before the action runs, whatever the action then answers: a correct password, a wrong password, an unknown or inactive account (Gate 1 default: every attempt counts). A request that never reaches the filter consumes nothing: one the per-IP `Login` policy answers 429 (the middleware runs first, `Program.cs:252` before `MapControllers` at 255), and one answered 400 by model validation.
- Rejection, when no permit is available: the action does not run (no handler, no sign-in), and the response is status 429 with an empty body and a `Retry-After` header. The header value comes from the rejected lease's `MetadataName.RetryAfter` through the one delta-seconds conversion the per-IP rejection uses (`RateLimiterOptionsExtensions.ToDeltaSeconds`, `RateLimiterOptionsExtensions.cs:158-160`: `Math.Max(1, ceiling of the total seconds)`, invariant culture), and is omitted when the lease carries no such metadata, as `WriteRetryAfterAsync` (`RateLimiterOptionsExtensions.cs:146-156`) omits it. That conversion stays defined once in `src/DMAuth.Web`; T2 may move it to a shared location in `src/DMAuth.Web/Common/RateLimiting/`, and both rejection paths call it. Measured against the per-IP path at f0ff5f8: status from `RejectionStatusCode = 429` (`RateLimiterOptionsExtensions.cs:82`), body empty because `WriteRetryAfterAsync` writes none.
- CORS: `app.UseCors("AllowSpa")` (`Program.cs:251`) runs before the filter, so a 429 to an allowed origin carries `Access-Control-Allow-Origin` for that origin, as the per-IP 429 does; the filter does not clear response headers.
- The per-IP `Login` policy is unchanged and independent: a request must pass both.
