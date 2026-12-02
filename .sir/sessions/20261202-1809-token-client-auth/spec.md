# Token client authentication

Authenticate external clients at `/connect/token` and `/connect/revoke` the way standard OIDC client libraries expect, bind revocation to the issuing client, and stop refresh tokens outliving a deactivated user or a changed password.

## Context

At base `229f014`:

- `/connect/token` reads client credentials only from form fields (`AuthController.cs:281`, `:299`), so `client_secret_basic`, the default of many client libraries, is not supported. Discovery advertises `token_endpoint_auth_methods_supported: ["none"]` (`DiscoveryController.cs:40`) although `client_secret_post` is accepted.
- `RevokeTokenCommand(string Token)` (`RevokeTokenCommand.cs:13`) carries no client, and `RevokeTokenHandler.cs:32` revokes any active token found by hash, whoever presents it (audit DA-004).
- Only `LoginUserHandler` checks `user.IsActive`. Refresh rotation never loads the user, code exchange loads it only when `openid` is granted, and `ChangeUserPasswordHandler` leaves every issued refresh token valid (audit DA-003).

The work clears three backlog rows on the path to external application integration (an external API + SPA signing in through DM Auth).

## Definition of done

- [ ] D3a `POST /connect/token` with `grant_type=authorization_code` and correct `Authorization: Basic` credentials for a confidential client, with no form `client_id` or `client_secret`, answers 200 with an `access_token`.
- [ ] D3b The same with `grant_type=refresh_token` answers 200 with an `access_token` and a `refresh_token`.
- [ ] D3c The Basic client id and secret are each form-URL-decoded after splitting at the first `:` (RFC 6749 §2.3.1): percent-encoded credentials authenticate.
- [ ] D3d Credentials in both the Basic header and a form `client_secret` answer 400 `{ "message": "invalid_request" }`.
- [ ] D3e A wrong Basic secret, or a malformed Basic header, answers 401 `{ "message": "invalid_client" }` with a `WWW-Authenticate` header whose scheme is `Basic`, never a 500.
- [ ] D3f `client_secret_post` and public-client (client_id + PKCE) requests behave as at base: the five session test classes' pre-existing tests still pass.
- [ ] D4a Discovery's `token_endpoint_auth_methods_supported` is the set `none`, `client_secret_post`, `client_secret_basic`.
- [ ] D4b Discovery advertises `revocation_endpoint_auth_methods_supported` as the same set.
- [ ] D5a `POST /connect/revoke` authenticates the client by form or Basic credentials; a public client identifies itself with `client_id` alone.
- [ ] D5b A token is revoked only when it was issued to the authenticated client; another client's token answers 200 and stays usable.
- [ ] D5c Failed client authentication at revoke (unknown client, inactive client, wrong or missing confidential secret) answers 401 `{ "message": "invalid_client" }`.
- [ ] D5d One client-credential reading path, `ClientCredentialReader`, is called by both endpoints and nothing else in `AuthController` reads the `Authorization` header or the form secret.
- [ ] D6a Refresh rotation refuses an inactive user with `Unauthorized("invalid_grant")`.
- [ ] D6b Code exchange refuses an inactive user with `Unauthorized("invalid_grant")` whether or not `openid` is granted, before the code is consumed.
- [ ] D7 A successful password change revokes the user's outstanding refresh tokens, and a refused change revokes nothing.
- [ ] D8 Each fix has a test shown failing without it (red at the task's startRef, or under a named injected defect) and passing with it.

## Scope

Backlog rows for `client_secret_basic` (20261124-0129-external-sso-readiness), DA-004 client-bound revocation and DA-003 inactive users and password-change revocation (20261123-0703-codebase-audit). Server-side only: Web, Application, Domain interface, Infrastructure repository, and their unit and integration tests. The three rows are removed from `.sir/backlog.md` at Gate 3.

### Not in scope

- DB-001 atomic single-use of codes and refresh tokens; DA-008 PKCE format; RP-003 CI test gate; FE-003 deployed consent check; the production `Client__BaseUrl` setting; the validator null cascade; the consent query retry; the consent revocation feature. These stay in the backlog.
- The intermittent `/connect/token` 500 seen in the integration suite at base (see Assumptions). It is not fixed here, and is carried to the backlog.
- Deduplicating the private `IsClientAuthenticated` checks in the exchange, rotate and revoke handlers.
- Any SPA change: nothing in `src/DMAuth.Client/src` calls `/connect/token` or `/connect/revoke`.

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| Where are client credentials read? | A static `ClientCredentialReader` in the Web layer resolves them, and the existing commands receive the resolved id and secret. `ExchangeTokenValidator` needs no relaxation. | repo | `ExchangeTokenCommand` and `RotateTokenCommand` already take ClientId and ClientSecret (`AuthController.cs:278-299`) |
| Why must `ExchangeTokenRequest.ClientId` become nullable? | `[ApiController]` with nullable reference types would otherwise reject a request whose only client id is in the Basic header. | repo | `ApiControllerBase`; the 2026-12-02 backlog row on validator null cascades records the implicit `[Required]` |
| Basic header plus form secret? | 400 `invalid_request` | external | RFC 6749 §2.3 and §5.2, cited from memory |
| `WWW-Authenticate` on 401? | Required whenever the request carried a Basic header | external | RFC 6749 §5.2, cited from memory |
| Advertise revocation auth methods? | Yes, the same three values | external | RFC 8414 §2: if omitted, the default is `client_secret_basic` alone |
| Revoke with no `client_id`? | 400 from the validator, as for the token endpoint | judgment | consistency with `/connect/token` |
| Revoke with an unknown or inactive client? | 401 `invalid_client`. The token endpoint keeps its 404 and 403. | judgment | D5: failed client auth answers 401 |
| Basic header plus a form `client_id`? | Accepted when equal to the Basic id, 400 `invalid_request` when different | judgment | common client-library behaviour |
| User missing on rotation or exchange? | Rotation answers 401 `invalid_grant`. Exchange keeps `NotFound`, now regardless of scope. | judgment | preserves `Handle_WhenOpenIdScopeGranted_AndUserNotFound_ReturnsNotFound` |
| When does exchange check the user? | Before `MarkAsUsed`, so a refused code is not consumed | judgment | `ExchangeTokenHandler.cs:111` |
| How is password-change revocation persisted? | In the handler's single SaveChanges, mirroring `RevokeByTokenFamilyAsync` | repo | `RefreshTokenRepository.cs:22-36` |
| Is a migration needed? | No: the `(UserId, ClientId)` index leads with UserId | repo | `RefreshTokenConfiguration.cs:71-72` |
| Can builds run concurrently? | No: one worktree's obj/bin is shared, so tasks run as a chain T1→T5 | repo | every task runs `dotnet build` or `dotnet test` |
| Can an injected defect be seen by a peer? | No: T2, T3 and T5 inject only inside the linear chain | repo | `manifest.json` dependsOn |
| Can the whole integration suite be a criterion? | No. It is flaky at base: full runs failed 3, 1, and 1 (serial) of 137, as a 500 or missing `access_token` from `/connect/token` when JwksTests or UserInfoTests run with ExchangeTokenTests. Criteria use the five session classes (stable: 36/36 serial, 37/37 parallel at base) and exclude `ExchangeToken_WithValidRequest_ReturnsNoStoreCacheHeaders` from the chained run, checking it alone. | repo | verification record in `state.json` |
| Do commits between T1 and T5 stay green? | No: 14 T1 integration tests stay red until T3–T5 land, and T4 advertises Basic before T5 implements it. No intermediate criterion runs them. | judgment | the PR merges only the finished branch |

## Contracts

- [contracts/token-revoke-client-auth.md](contracts/token-revoke-client-auth.md): the HTTP behaviour of credential resolution, `/connect/token`, `/connect/revoke`, discovery, and the change-password effect, between T1's tests and T3–T5.

## Open questions

None.
