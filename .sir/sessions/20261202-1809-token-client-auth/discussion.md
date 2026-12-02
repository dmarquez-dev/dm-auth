# Token client authentication

Make DM Auth's token and revocation endpoints authenticate an external client the way standard
OIDC client libraries expect (HTTP Basic as well as form credentials, advertised in discovery),
bind revocation to the client a token was issued to, and stop refresh tokens outliving a
deactivated user or a changed password.

## Context

- The user is clearing backlog items toward DM Auth readiness for external application
  integrations (an external .NET API + React SPA such as DM Fitness signing in through DM Auth).
  The previous two sessions, `20261124-0129-external-sso-readiness` and
  `20261202-0008-consent-flow-hardening`, cleared the authorize, sign-in and consent leg; their
  discussions deferred the token-side rows this session takes.
- Confirmed at base `229f014` in this phase:
  - `grep -n 'Basic|client_secret|ClientSecret' src/DMAuth.Web/Auth/AuthController.cs` prints only
    `:281` and `:299`, both `request.ClientSecret` form reads: no HTTP Basic handling (`.sir/backlog.md:143`).
  - `src/DMAuth.Web/Discovery/DiscoveryController.cs:40` — `TokenEndpointAuthMethodsSupported = ["none"]`,
    although `client_secret_post` is accepted since `20261124-0129-external-sso-readiness`.
  - `src/DMAuth.Application/Features/Auth/RevokeToken/RevokeTokenCommand.cs:13` —
    `public record RevokeTokenCommand(string Token)`; `RevokeTokenHandler` revokes any token found by
    hash, whoever presents it; `AuthController.cs:329` builds the command from `request.Token` alone (DA-004, `.sir/backlog.md:6`).
  - `user.IsActive` is checked in Application only at
    `src/DMAuth.Application/Features/Users/Login/LoginUserHandler.cs:36` (Grep of `IsActive` over
    `src/DMAuth.Application`); `ChangeUserPasswordHandler.cs:44` changes the password and nothing in
    that file mentions `Revoke` (DA-003, `.sir/backlog.md:5`).
- PR mode, `gh` ready, no `CLAUDE.md` or auto-memory line overrides the PR closeout (preflight output).

## Decisions

- D1. Track: Standard (Gate 1).
- D2. Scope (Gate 1, E1, answered "3 rows"): exactly these backlog rows — `:143`
  (client_secret_basic), `:6` (DA-004 client-bound revocation), `:5` (DA-003 inactive users and
  password-change revocation). Each row's own Verify step is its acceptance criterion's basis.
- D3. `POST /connect/token` accepts `client_secret_basic`: `client_id` and `client_secret` from an
  `Authorization: Basic` header, each URL-decoded per RFC 6749 §2.3.1; a request carrying client
  credentials both in the header and the form is rejected (`invalid_request` or `invalid_client`,
  spec settles which); a wrong Basic secret gets 401 `invalid_client`. `client_secret_post` and
  public clients (client_id only, PKCE) keep working unchanged.
- D4. Discovery's `token_endpoint_auth_methods_supported` lists `none`, `client_secret_post` and
  `client_secret_basic` (Gate 1 default).
- D5. `POST /connect/revoke` authenticates the client with the same methods as the token endpoint
  (Gate 1 default): a confidential client presents its secret by form or Basic, a public client
  identifies itself with `client_id` alone. A token is revoked only when it was issued to that
  client (`token.ClientId == client.Id`); otherwise the endpoint still answers success and the
  token stays valid (RFC 7009). Failed client authentication answers 401 `invalid_client`. One
  client-credential reading path is shared by the token and revocation endpoints.
- D6. Refresh-token rotation and code exchange load the user and refuse a user whose `IsActive` is
  false with `invalid_grant` (Unauthorized), not only when `openid` is granted.
- D7. `ChangeUserPasswordHandler` revokes the user's outstanding refresh tokens after the change.
- D8. Each fix gets a test that fails before it and passes after.
- D9. Out of scope, left in the backlog: `:11` DB-001 atomic single use, `:10` DA-008 PKCE format,
  `:24` RP-003 CI test gate, `:12` FE-003 deployed human check, `:146` production `Client__BaseUrl`,
  `:144` validator null cascade, `:145` consent query retry, `:147` consent revocation feature.
- D10. Closed rows are removed from `.sir/backlog.md` at Gate 3.
- D11. Branch `fix/token-client-auth`, branch type `fix`.

## Escalations

- E1 (asked inside Gate 1, reason `ambiguous`): "How wide should this unit be?" Options:
  (1) 3 rows, `:143`, `:6`, `:5` — recommended; (2) 2 rows, `:143` and `:6`; (3) 5 rows, + `:11`
  and `:10`. Answer: 3 rows. To be recorded in `state.json`'s `escalations` at spec setup.
