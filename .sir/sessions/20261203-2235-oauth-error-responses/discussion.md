# OAuth error responses

Make `POST /connect/token` and `POST /connect/revoke` answer every failure in the RFC 6749 section 5.2 / RFC 7009 section 2.2.1 error shape, so an external OAuth client handles one error format across the OAuth endpoints.

## Context

PR mode · gh ready (from `closeout.mjs preflight` at base `77a42e7`; no CLAUDE.md or auto-memory override lines).

The previous session, 20261203-1803-token-single-use, made `/connect/token` answer handler failures with section 5.2 bodies and routed two follow-ups out of its scope into `.sir/backlog.md`:

- Backlog row 150 (line 150 of `.sir/backlog.md` at `77a42e7`): `/connect/revoke` still answers `{"message": ...}` bodies from `MapClientAuthenticationError` (`src/DMAuth.Web/Auth/AuthController.cs:471` at `77a42e7`; revoke action at `:398`/`:403`, calls at `:411` and `:425`). Wanted: 401 `{"error":"invalid_client"}` keeping the Basic challenge rule, 400 `{"error":"invalid_request"}`, and the `message` assertions in `tests/DMAuth.Tests.Integration/Auth/RevokeTokenTests.cs` updated. Verify: a RevokeTokenTests case with a wrong client secret asserts exactly `{"error":"invalid_client"}`.
- Backlog row 151 (line 151): FluentValidation failures at `/connect/token` (token action at `AuthController.cs:321`/`:327`) still reach `ExceptionHandlingMiddleware`'s `catch (ValidationException ex)` (`src/DMAuth.Web/Common/Middleware/ExceptionHandlingMiddleware.cs:33`) and answer `{"message","errors"}`. Wanted: 400 `{"error":"invalid_request","error_description":...}` at the token endpoint only. Verify: an ExchangeTokenTests case posting a 42-character `code_verifier` asserts 400 with `error` "invalid_request" and an `error_description`.

Two validator rows ride along (Gate 1 default, accepted):

- Backlog row 139 (line 139): client-id rule chains lack `.Cascade(CascadeMode.Stop)`, so a null client id reaches `StartsWith` and throws NullReferenceException (reachable only by a non-HTTP mediator caller). Verify: a DenyConsentValidator unit test with a null `OAuthClientId` expects a validation error and no exception.
- Backlog row 144 (line 144): `RevokeTokenValidator` (`src/DMAuth.Application/Features/Auth/RevokeToken/RevokeTokenValidator.cs:26`, lambda parameter `clientId`) has the same gap, so an empty `client_id` at `/connect/revoke` answers 400 with two messages. Verify: a RevokeTokenValidator unit test with an empty ClientId expects exactly one error on `ClientId`.

Census at `77a42e7`: `grep -rn 'StartsWith(prefix' src/DMAuth.Application` prints 8 sites — AuthorizeValidator.cs:25, DenyConsentValidator.cs:25, ExchangeTokenValidator.cs:34, GetAuthorizationDetailsValidator.cs:29, GetConsentClientValidator.cs:26, GrantConsentValidator.cs:25, RevokeTokenValidator.cs:26, RotateTokenValidator.cs:25 (all under `Features/Auth/`); a Grep for `Cascade` over `src/DMAuth.Application` matches none of them (0 lines).

## Decisions

- Track: Standard (Gate 1, approved).
- Branch: `fix/oauth-error-responses`, branch type `fix`.
- Scope: backlog rows 150, 151, 139 and 144; the 8 client-id prefix validator sites all get the cascade fix, not only the two the rows name.
- The section 5.2 mapping of validation failures applies to the token and revoke actions only (a catch or endpoint filter in the Web layer); `ExceptionHandlingMiddleware`'s `{"message","errors"}` body stays for every other endpoint.
- `/connect/revoke` keeps its Basic challenge rule (`WWW-Authenticate` on 401 when the client authenticated with the Basic header), changing only the body.
- Every behaviour change gets a test shown red at the base before the fix.
- No human checks expected: the integration suite drives both endpoints over HTTP.
- Out of scope: other backlog rows touching `AuthController.cs` (145 ReadAsync CancellationToken, 147 shared IsClientAuthenticated) and `ExceptionHandlingMiddleware.cs` (row 17 HasStarted) — not chosen at Gate 1.
