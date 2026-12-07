# Client registration consistency

Make what client registration stores agree with what authorize, consent, token and userinfo accept, so an externally registered client can always complete the flow.

## Context

- Audit DA-006: `RegisterClientHandler` builds every client id from the literal `"dmauth_"` (`RegisterClientHandler.cs:82` at 95f35be), while eight validators check ids against the configured `OAuth:ClientIdPrefix` (e.g. `AuthorizeValidator.cs:18`). A deployment that changes the prefix issues ids its own flow rejects.
- Audit DA-007: registration validates scopes with the case-insensitive `ScopePolicy` but stores the raw strings (`RegisterClientHandler.cs:63`, `UpdateClientRegistrationHandler.cs:58`). The flow then compares them in different ways: ordinal at `AuthorizeHandler.cs:54` and `GrantConsentHandler.cs:56`/`:78-83`, `OrdinalIgnoreCase` at `GetAuthorizationDetailsHandler.cs:44`, and ordinal against lowercase literals at `ExchangeTokenHandler.cs:122-147` and `GetUserInfoHandler.cs:30-35`. A client registered with `OpenID` cannot authorize for `openid`, and a request for `OpenID` gets no id_token.
- Gate 1 decided E1: rows already stored in mixed case are handled by normalizing both sides at comparison time, with no data change.

## Definition of done

- [ ] D1. Registering a client generates a client id that starts with the configured `OAuth:ClientIdPrefix`; a handler test with a non-default prefix asserts it (and would go red against the hard-coded "dmauth_").
- [ ] D2. Registering a client with allowed scope `OpenID` stores `openid` (RegisterClientHandler).
- [ ] D3. Updating a client registration with allowed scope `OpenID` stores `openid` (UpdateClientRegistrationHandler).
- [ ] D4. `grep -rn "new Scope(" src/DMAuth.Application` prints at least one line.
- [ ] D5. An authorize request for `openid` succeeds against a client whose stored allowed scopes are mixed case (e.g. `OpenID`), with no data change.
- [ ] D6. Granting consent for `openid` succeeds against a client whose stored allowed scopes are mixed case.
- [ ] D7. A request for scope `OpenID` (mixed case) completes authorize → consent → token, and the token response includes an id_token (the openid-gated branch of ExchangeTokenHandler is reached).
- [ ] D8. Every scope comparison in the flow handlers — the six sites S1–S6 listed in contracts/scope-matching.md (AuthorizeHandler; GrantConsentHandler twice; GetAuthorizationDetailsHandler; ExchangeTokenHandler; GetUserInfoHandler) — matches through `Scope.Comparer`, and each site's use of it is visible to `grep -F "Scope.Comparer"` in its file.
- [ ] D9. No file under src/DMAuth.Infrastructure/Migrations changes, and no request/response type under src/DMAuth.Web or src/DMAuth.Application/Features changes shape.
- [ ] D10. `dotnet build src/DM-Auth.sln` reports 0 warnings 0 errors and `dotnet test src/DM-Auth.sln --no-build` passes every test.
- [ ] D11. A userinfo request whose access token carries mixed-case `Profile` / `Email` scopes returns the profile and email claims (GetUserInfoHandler).

## Scope

- `RegisterClientHandler` takes `OAuthSettings` and builds ids from `ClientIdPrefix`.
- Register and UpdateRegistration store `new Scope(value).Value`.
- `Scope.Comparer` (`StringComparer.OrdinalIgnoreCase`) declared on the `Scope` record and used at the six comparison sites in contracts/scope-matching.md.
- Unit tests per handler; one integration test class covering the mixed-case flow end to end, including a pre-existing mixed-case row.

### Not in scope

- Rewriting stored client rows or any EF migration (E1).
- Changing the casing of scopes the flow passes through: the code's, consent's and refresh token's scope string, the access token's `scope` claim and the token response's `scope` keep the request's casing.
- The eight validators that read `ClientIdPrefix`, and any request/response shape.
- Audit DA-005 (login timing) and other backlog rows.

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| What is the one comparison rule? | `Scope.Comparer` = `StringComparer.OrdinalIgnoreCase`; for the four ASCII scope names the policy allows it equals comparing both sides' `ToLowerInvariant()` forms (E1). | repo + judgment | `ScopePolicy.cs:10-18`; `GetAuthorizationDetailsHandler.cs:44` already uses `OrdinalIgnoreCase` |
| Where does the comparer live? | On the `Scope` record, not on `ScopePolicy`. | repo (discipline) | backend discipline: a policy is a static class with a single Validate method |
| Do flowing scope strings change casing? | No; only comparisons change, as at 95f35be. | judgment | keeps the API and token contents unchanged |
| Does registration still return Invalid for a bad scope? | Yes: the `ScopePolicy.Validate` loop stays before `new Scope(...)`, so no `DomainException` escapes. | repo | `RegisterClientHandler.cs:37-44`; `UpdateClientRegistrationHandler.cs:46-53`; existing `Handle_WhenScopeIsInvalid_ReturnsInvalid` tests |
| How is the prefix tested? | Handler unit test with `ClientIdPrefix = "acme_"`; a hosted test is masked by `appsettings.json:19` equalling the default. | repo | `appsettings.json:19`; `OAuthSettings.cs:12`; lessons 2026-11-25, 2026-12-04 |
| Does `OAuthSettings` need a DI change? | No; it is registered as a singleton. | repo | `src/DMAuth.Infrastructure/DependencyInjection.cs:64-66` |
| Can T3 seed a mixed-case client row? | Yes, through `DmAuthDbContext` on the factory's in-memory database. | repo | `IntegrationTestFactory.cs:81` (`UseInMemoryDatabase`); `Client.cs:99` stores the list it is given |
| Are concurrent builds safe? | No: one shared `bin/`/`obj/` tree per project, and every task builds the solution, so T1 → T2 → T3 run in order. | repo | `src/*/obj/Debug/net10.0` in the worktree |
| Which files take injected defects? | T1: its own `RegisterClientHandler.cs`, `UpdateClientRegistrationHandler.cs`, `Scope.cs`. T2: its own `GetAuthorizationDetailsHandler.cs`. T3: none; its reviewer reproduces by restoring 95f35be text at S1, S2, S5 (T2's files). | repo | manifest T1 C1/C3/C4/C7, T2 C5, T3 C1/C2 |
| Is GrantConsent's existing-consent check a site? | Yes, S3. | repo | `GrantConsentHandler.cs:78-83` ordinal `.ToHashSet()` |
| Is GetUserInfo in scope (S6, D11)? | Yes; kept by the user at Gate 2 (decision D1). | user (Gate 2) | `GetUserInfoHandler.cs:34-35`; a mixed-case token scope claim would drop profile/email |
| Who proves D9 across the whole session? | The orchestrator at Gate 3, by the user's Gate 2 decision D2: `git diff --name-only 95f35be..<session tip>` in the worktree, filtered for `src/DMAuth.Infrastructure/Migrations/` and `*Command.cs`, `*Query.cs`, `*Request.cs`, `*Response.cs`, recorded in coverage.md's D9 End state. | user (Gate 2) | no task has git |

## Contracts

- [contracts/scope-matching.md](contracts/scope-matching.md) — `Scope.Comparer` declaration, the stored form, and sites S1–S6.

## Open questions

None.
