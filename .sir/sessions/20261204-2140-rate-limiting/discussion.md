# rate-limiting

Add ASP.NET Core rate limiting to the API's anonymous credential endpoints so that requests past a per-client limit get 429 Too Many Requests with a Retry-After header. This closes backlog row 15 (audit IW-005) before external clients integrate.

## Context

- Measured at 04ba0b7: `src/DMAuth.Web/Program.cs` registers no rate limiter. A Grep for `RateLimit` over `src/DMAuth.Web` printed nothing. The pipeline is `UseMiddleware<ExceptionHandlingMiddleware>`, `UseCors("AllowSpa")`, `UseAuthentication`, `UseAuthorization`, `MapControllers` (Program.cs:210-214). No forwarded-headers middleware is registered.
- Endpoints in scope, at 04ba0b7:
  - `POST /api/users/login`: `src/DMAuth.Web/Users/UserController.cs:69`
  - `POST /api/users/register`: `src/DMAuth.Web/Users/UserController.cs:35`
  - `POST /connect/token`: `src/DMAuth.Web/Auth/AuthController.cs:323`. Backlog row 15 cites `:164` at 5b7d9a6. The line has moved since then; the row was not wrong.
  - `POST /connect/revoke`: `src/DMAuth.Web/Auth/AuthController.cs:407`
- Precedent for typed, start-validated settings: `ClientSettings` is bound with `AddOptions<ClientSettings>().Bind(...).Validate(...).ValidateOnStart()` at Program.cs:96-103.
- Lessons that bear on the tests (`.sir/lessons.md:10` and `:21`): every `WebApplicationFactory<Program>` host loads `appsettings.json`, and these hosts run in Development. A test of a configured value must account for both.
- Backlog row 135 records an intermittent failure on `/connect/token` when the integration suite runs in full. The limiter must not add to that, so the suite's normal host must never trip a limit.
- PR mode, `gh` ready (preflight at 04ba0b7). Preflight found no `CLAUDE.md` or auto-memory lines that override the closeout.

## Decisions

- Track: Standard (Gate 1).
- Branch: `feat/rate-limiting` (`branchType` `feat`).
- E1 (reason `ambiguous`, raised and answered at Gate 1). Question: which anonymous endpoints does the limiter cover? Options, ranked:
  1. Login, token, revoke and register (recommended; repo evidence `AuthController.cs:407`, `UserController.cs:35`).
  2. Login and token only, as row 15 words it.

  Answer: option 1. The limiter covers login, token, revoke and register.
- Partition key: the client IP (`HttpContext.Connection.RemoteIpAddress`). No forwarded-headers middleware is added. This was a Gate 1 default and was not corrected.
- Algorithm: a fixed-window limiter with no queueing. The default limits are login 10 and token 30 requests per minute per IP. The spec sets the defaults for revoke and register in the same spirit. Every limit is configuration, bound to a typed settings class validated on start, so production can tune it. This was a Gate 1 default and was not corrected.
- Rejected requests answer 429 with a `Retry-After` header.
- Tests: the normal integration test host runs with limits high enough that the existing suite never trips them. The 429 tests set a low limit on their own host. A further test shows that an unthrottled endpoint is not affected. This was a Gate 1 default and was not corrected.
- Gate 3 deletes backlog row 15.
- Models: opus for the architect, the implementers and the reviewer; haiku for sir-git, per `.sir/config.json`.
