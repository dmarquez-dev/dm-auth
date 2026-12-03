# OAuth error responses

`POST /connect/token` and `POST /connect/revoke` answer every failure in the RFC 6749 section 5.2 / RFC 7009 section 2.2.1 error shape.

## Context

At `77a42e7` the token endpoint already answers credential and handler failures with `TokenErrorResponse` bodies (session 20261203-1803-token-single-use), but two failure paths still answer the API's own shapes:

- `/connect/revoke` maps client-authentication failures through `MapClientAuthenticationError` (`src/DMAuth.Web/Auth/AuthController.cs:471`, called at `:411` and `:425`), which answers `{"message":"invalid_client"}` / `{"message":"invalid_request"}`.
- FluentValidation failures thrown by `ValidationBehavior` reach `ExceptionHandlingMiddleware`'s `catch (ValidationException ex)` (`src/DMAuth.Web/Common/Middleware/ExceptionHandlingMiddleware.cs:33`) and answer `{"message","errors"}` at both OAuth endpoints.

Separately, the client-id rule chain in eight `Features/Auth` validators (`grep -rn 'StartsWith(prefix' src/DMAuth.Application` prints 8 sites) has no cascade stop, so a null client id reaches `StartsWith` and throws `NullReferenceException`, and an empty one yields two messages.

## Definition of done

1. `/connect/revoke` answers its client-authentication failures as 401 `{"error":"invalid_client"}` and its malformed-credential failures as 400 `{"error":"invalid_request"}`, keeping the Basic challenge only when the client authenticated with the Basic header; a wrong-secret case asserts exactly `{"error":"invalid_client"}`.
2. A FluentValidation failure at `/connect/token` or `/connect/revoke` answers 400 `{"error":"invalid_request","error_description":<messages joined by one space>}`; a 42-character `code_verifier` at the token endpoint is one such case.
3. Every other endpoint, including every other `AuthController` action, keeps `ExceptionHandlingMiddleware`'s `{"message","errors"}` validation body, and the middleware file is unchanged.
4. In each of the eight client-id validators, a null or empty client id produces exactly one `NotEmptyValidator` failure on that property and no exception; the prefix rule still rejects a wrong prefix.
5. Every behaviour change in items 1, 2 and 4 is pinned by a test shown red at the task's startRef before the production change.
6. `dotnet build src/DM-Auth.sln` reports 0 warnings and 0 errors, and the unit and integration suites report 0 failed.
7. Backlog rows 150, 151, 139 and 144 (the revoke `message` bodies, token-endpoint validation bodies, the DenyConsent null client id, and the RevokeTokenValidator double message) are removed from `.sir/backlog.md` at Gate 3.

## Scope

- T1: the eight client-id rule chains in `src/DMAuth.Application/Features/Auth/*/*Validator.cs`, with a unit test per validator.
- T2: the token and revoke actions in `AuthController.cs`, `TokenErrorResponse` under `src/DMAuth.Web/Auth/TokenEndpoint/`, and the integration tests that pin both endpoints' bodies and the unchanged middleware body elsewhere.

### Not in scope

- Backlog row 145 (`ClientCredentialReader.ReadAsync` CancellationToken), row 147 (shared `IsClientAuthenticated`), and row 17 (`ExceptionHandlingMiddleware` `HasStarted`): not chosen at Gate 1, and they stay open in the backlog.
- Any change to `ExceptionHandlingMiddleware`'s behaviour for other endpoints, or to its `DomainException` and unhandled-exception bodies (carried by T2's criterion that the file is unchanged).
- A global or class-level FluentValidation cascade setting (carried by T1's `ValidatorOptions|ClassLevelCascadeMode|RuleLevelCascadeMode` criterion).

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| Can T1 and T2 build at once in one worktree? | No: every project writes its own `obj/` and `bin/`, so T2 depends on T1 | repo + judgment | `src/DMAuth.Web/obj/Debug/net10.0` exists in the worktree |
| Which task injects defects, and does anything run beside it? | Only T2 injects (four injections), and it runs alone after T1 | repo | manifest T2 criteria 2, 12, 13, 14 |
| What is `error_description` when there are several failures? | Every failure message in `ValidationException.Errors` order, joined by one space | judgment | contracts §2.2; T2 criterion 11 pins it |
| Do the validation messages fit RFC 6749's `error_description` character set? | Yes for every message measured: ASCII with no `"` or `\`; no criterion enforces it | repo (measured) | architect probe at `77a42e7` |
| Where does the validation mapping live? | In the Web layer, at the token and revoke actions only; T2 chooses a catch or a filter | discussion | discussion.md Decisions; contracts §2.3 row 6, §2.4 row 3 |
| What does a `DomainException` at token or revoke answer? | The middleware's body, unchanged | discussion | contracts §2.5 |
| Does revoke gain a Cache-Control header? | No; measured none at base and none added | repo (measured) | contracts §2.4 |
| Does a first-party client parse revoke or token error bodies? | No: `grep -rn "connect/revoke\|connect/token" src/DMAuth.Client/src` prints 0 | repo | architect census at `77a42e7` |
| Do all eight validators get a pinning test, or only the two the rows name? | All eight: each is a behaviour change and DoD item 5 asks for a red test per change | discussion | discussion.md Decisions (all 8 sites get the fix) |
| Which non-OAuth endpoint proves the middleware body is kept? | `POST /api/clients` with an empty `clientName`, plus `GET /connect/consent/client?client_id=bad_x` to catch a mapping applied to the whole controller | repo (measured) | `RegisterClientTests.cs:92`; architect probe at `77a42e7` |
| Does T1's single-message change break any integration test? | No: no test under `tests/` asserts either client-id message | repo | `grep -rn "must begin with\|must not be empty" tests --include=*.cs` prints nothing at `77a42e7` |

## Contracts

- [contracts/oauth-error-responses.md](contracts/oauth-error-responses.md): §1 the client-id rule guarantee (T1 defines, T2 relies on its single message); §2 the response tables for both endpoints (T2).

## Open questions

None.
