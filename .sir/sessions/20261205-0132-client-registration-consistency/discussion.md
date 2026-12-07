# Client registration consistency

Make what client registration stores agree with what the authorize, consent and token flow accepts, so an externally registered client can always complete authorize → consent → token: issue client ids with the configured `OAuth:ClientIdPrefix` (audit DA-006, `.sir/backlog.md` line 6) and normalize registered scopes to lowercase and compare them one way everywhere (audit DA-007, `.sir/backlog.md` line 7).

## Context

- Session goal set by the user: clear backlog items to get DM Auth ready for external integration. These two audit `[correctness/security risk]` rows were chosen because both decide whether a newly registered external client can finish the flow; DA-005 (line 5, login timing) is older but does not block integration.
- Measured at base `95f35be`:
  - `src/DMAuth.Application/Features/Clients/Register/RegisterClientHandler.cs:82` builds the id as `"dmauth_" + Base64Url...`; the handler's constructor (`:17-20`) takes no settings.
  - `ClientIdPrefix` is read by 8 validators: `grep -n ClientIdPrefix` over `src/DMAuth.Application/Features` prints Authorize, DenyConsent, ExchangeToken, GetAuthorizationDetails, GetConsentClient, GrantConsent, RevokeToken and RotateToken validators, each taking `OAuthSettings oauthSettings` directly in its constructor (e.g. `AuthorizeValidator.cs:18`). The backlog row's "five validators" is drift since the audit at 5b7d9a6.
  - `OAuthSettings.ClientIdPrefix` defaults to `"dmauth_"` (`src/DMAuth.Application/Common/Settings/OAuthSettings.cs:12`); `src/DMAuth.Web/appsettings.json:19` sets the same.
  - `ScopePolicy.Validate` accepts any casing (`src/DMAuth.Domain/Policies/ScopePolicy.cs:38`, `value.ToLowerInvariant()`); the `Scope` value object lowercases after the policy (`src/DMAuth.Domain/ValueObjects/Scope.cs:34`) but `grep -rn "new Scope(" src` prints nothing.
  - RegisterClientHandler (`:37-44`, `:63`) and UpdateClientRegistrationHandler (`:46`, `:58`) validate scopes with the policy and store the raw strings.
  - Scope comparisons: AuthorizeHandler `:54` (`client.AllowedScopes.Contains(requestedScope)`, ordinal), GrantConsentHandler `:56` (ordinal), GetAuthorizationDetailsHandler `:44` (`ToHashSet(StringComparer.OrdinalIgnoreCase)`), ExchangeTokenHandler `:133`, `:140-147` (`scopes.Contains("openid")` etc., ordinal against lowercase literals).
- PR mode, `gh` ready; preflight found no CLAUDE.md or auto-memory lines overriding the closeout.

## Decisions

- Track: Standard (Gate 1).
- Branch: `fix/client-registration-consistency` (branch type `fix`).
- DA-006: RegisterClientHandler takes `OAuthSettings` the way the validators do and builds the id from `ClientIdPrefix`; the validators are unchanged.
- DA-007: Register and UpdateRegistration store each allowed scope as `new Scope(value).Value` (lowercase); every scope comparison in the four flow handlers uses one rule.
- E1 (asked at Gate 1, reason `ambiguous`): registrations already stored with a non-lowercase scope are handled by normalizing both sides at comparison time, with no data change and no migration. Answer: "Normalize at compare (Recommended)". The spec phase records E1 in `state.json`'s `escalations`.
- No API contract change: request and response shapes of `/api/clients` and `/connect/*` stay as they are.
- No EF migration: column types and lengths unchanged.
- Tests follow the backlog rows' Verify lines: a handler test with a non-default prefix asserts the generated id starts with it; registering `OpenID` stores `openid`; `grep -rn "new Scope(" src/DMAuth.Application` prints at least one line; an authorize request for `openid` succeeds against a client stored with mixed case.
- Human checks: none expected.
- Models: engineers and reviewer on opus, sir-git on haiku, per `.sir/config.json`.
