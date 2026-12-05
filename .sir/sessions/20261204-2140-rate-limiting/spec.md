# Rate limiting on the anonymous credential endpoints

Requests from one client past a per-endpoint limit on login, register, token and revoke are answered 429 with `Retry-After`.

## Context

At 04ba0b7 the API registers no rate limiter: `src/DMAuth.Web/Program.cs` has no `AddRateLimiter` or `UseRateLimiter`, and its pipeline is `UseMiddleware<ExceptionHandlingMiddleware>`, `UseCors("AllowSpa")`, `UseAuthentication`, `UseAuthorization`, `MapControllers` (`Program.cs:210-214`). The four anonymous credential endpoints (`UserController.cs:35` register, `:69` login; `AuthController.cs:323` token, `:407` revoke) accept unlimited attempts from any client. That is audit finding IW-005 (backlog row 15), and it must close before external clients integrate.

## Definition of done

- [ ] D1. Requests from one client to `POST /api/users/login` past its configured limit within one window are answered 429.
- [ ] D2. Requests from one client to `POST /api/users/register` past its configured limit within one window are answered 429.
- [ ] D3. Requests from one client to `POST /connect/token` past its configured limit within one window are answered 429.
- [ ] D4. Requests from one client to `POST /connect/revoke` past its configured limit within one window are answered 429.
- [ ] D5. Every 429 carries a `Retry-After` header in whole delta-seconds, at least 1.
- [ ] D6. Limits are counted per client IP (`Connection.RemoteIpAddress`); a request with a null address falls into one shared fallback partition without error and without bypassing the limit.
- [ ] D7. An endpoint with no policy, such as `GET /.well-known/openid-configuration`, is never answered 429.
- [ ] D8. Every limit is configuration bound to a typed settings class validated on start; a value below 1 fails start-up; the defaults (login 10, register 10, token 30, revoke 30 per 60 s) are declared in `appsettings.json`.
- [ ] D9. The existing suite (318 unit, 179 integration at 04ba0b7) passes on the normal integration host, which never trips a limit.
- [ ] D10. A 429 sent to an allowed SPA origin carries `Access-Control-Allow-Origin` for that origin.
- [ ] D11. `dotnet build src/DM-Auth.sln` reports 0 warnings and 0 errors.
- [ ] D12. No forwarded-headers middleware is registered and no package reference is added.
- [ ] D13. Backlog row 15 (IW-005) is deleted from `.sir/backlog.md` at Gate 3.

## Scope

The four endpoints above, the limiter registration and its settings, the `appsettings.json` defaults, the integration test factory's limits, and integration tests of the behaviour.

### Not in scope

- Forwarded headers or any proxy-aware client address (Gate 1 decision); no task adds `UseForwardedHeaders`.
- New package references; the limiter is in the shared framework.
- How the SPA's login page presents a 429.
- Rate limiting any endpoint other than the four above, and a global limiter.
- Queueing of excess requests.

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| Which endpoints are limited? | Login, register, token and revoke. | user (Gate 1, E1) | `discussion.md`, Decisions |
| What is the partition key? | `Connection.RemoteIpAddress`; no forwarded-headers middleware. | user (Gate 1 default) | `discussion.md`, Decisions |
| Default limits for register and revoke? | Register 10/60 s like login (a human credential endpoint); revoke 30/60 s like token (a machine-client endpoint). | judgment | Gate 1 defaults for login and token |
| Where do the defaults live? | Only in `appsettings.json`; the settings class has no initializers, so a missing key binds to 0 and fails start-up. | repo | `.sir/disciplines/dotnet.md:135` safe-default rule; `.sir/lessons.md:10` |
| How does the normal test host avoid tripping limits? | `IntegrationTestFactory` sets each PermitLimit to 1000000 with `UseSetting`; 429 tests override on their own derived hosts. | repo | `IntegrationTestFactory.cs:52`, `ProgramTests.cs:71-72` |
| Does the middleware write `Retry-After` itself? | No. `OnRejected` copies the lease's `MetadataName.RetryAfter`; on net10 a fixed window supplies it, equal to the full window. | external + measured | Microsoft Learn, "Rate limiting middleware in ASP.NET Core"; architect's scratch probe |
| What status does a rejection get by default? | 503, so `RejectionStatusCode` is set to 429. | measured | architect's scratch probe |
| What happens with a null `RemoteIpAddress`? | One shared fallback partition per policy; tests set the address explicitly through a test-side startup filter. | judgment | contract §4 |
| What is the rejection body? | Empty. | judgment | contract §5 |
| Where does `UseRateLimiter` sit in the pipeline? | After `UseCors("AllowSpa")` so the cross-origin SPA can read a 429; before `UseAuthentication`. | judgment | `Program.cs:210-214`; SameSite=None cross-origin deployment |
| Is a non-integer config value tested? | No; it fails binding with `InvalidOperationException`, recorded in the contract only. | measured | architect's scratch probe |
| Can tasks build concurrently? | No: every project builds into shared `obj/` and `bin/`; T2 depends on T1. | repo | `src/DMAuth.Web/obj`, `tests/DMAuth.Tests.Integration/obj` |
| Which tasks inject defects into production files? | T2's reviewer, into T1's files, after T1 is committed; no concurrent peer. | repo | `manifest.json` |

## Contracts

- [`contracts/rate-limiting.md`](contracts/rate-limiting.md): config keys and defaults, binding and validation, endpoint policies, partition, rejection, pipeline position, normal test host.
- [`contracts/RateLimitingSettings.cs`](contracts/RateLimitingSettings.cs): the settings root, source home `src/DMAuth.Web/Common/Settings/RateLimitingSettings.cs`.
- [`contracts/FixedWindowPolicySettings.cs`](contracts/FixedWindowPolicySettings.cs): one endpoint's limit, source home `src/DMAuth.Web/Common/Settings/FixedWindowPolicySettings.cs`.

## Open questions

None. E2 (what `RemoteIpAddress` holds behind Azure App Service's front end in production) was answered at Gate 2: keep the Gate 1 decision, and Gate 3 carries a backlog row to measure it before external clients integrate.
