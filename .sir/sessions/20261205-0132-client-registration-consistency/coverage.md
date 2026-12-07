# Coverage

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| D1 client id uses `ClientIdPrefix` | T1 (C1, C2) | covered | met (T1 C1, C2 met; reviews/T1.md) |
| D2 Register stores `openid` for `OpenID` | T1 (C3) | covered | met (T1 C3 met) |
| D3 UpdateRegistration stores `openid` for `OpenID` | T1 (C4) | covered | met (T1 C4 met) |
| D4 `new Scope(` in src/DMAuth.Application | T1 (C5) | covered | met (T1 C5 met) |
| D5 authorize `openid` vs stored mixed case | T2 (C1); T3 (C2) | covered | met (T2 C1 met; T3 C2 met) |
| D6 consent `openid` vs stored mixed case | T2 (C3); T3 (C2) | covered | met (T2 C3 met; T3 C2 met) |
| D7 `OpenID` request completes the flow with an id_token | T2 (C2, C6); T3 (C1) | covered | met (T2 C2, C6 met; T3 C1 met) |
| D8 sites S1-S6 match through `Scope.Comparer` | T2 (C11; per site C1-C10) | covered | met (T2 C1-C11 met) |
| D9 no migration, no request/response shape change | T1 (C9), T2 (C14) per task; whole session: orchestrator | covered; whole-session half is the orchestrator's (Gate 2 D2): `git diff --name-only 95f35be..<session tip>` in the worktree, filtered for `src/DMAuth.Infrastructure/Migrations/` and `*Command.cs`, `*Query.cs`, `*Request.cs`, `*Response.cs`, recorded here | met (T1 C9, T2 C14 met). Orchestrator's own row, run at Gate 3 from the main repository root: `git diff --name-only 95f35be..0c9d338 \| grep -E 'src/DMAuth.Infrastructure/Migrations/\|(Command\|Query\|Request\|Response)\.cs$'` printed nothing, grep exit 1; control `... \| grep -E 'Handler\.cs$'` over the same list printed 7 handler files, exit 0 |
| D10 build 0/0 and full suite passes | T1 (C10), T2 (C15), T3 (C4) | covered | met (T1 C10, T2 C15, T3 C4 met; T3 C4: build 0/0, unit 333, integration 203) |
| D11 userinfo with mixed-case `Profile`/`Email` | T2 (C9, C10) | covered; kept in scope at Gate 2 (D1) | met (T2 C9, C10 met) |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| `Scope.Comparer` | T1 (definition site src/DMAuth.Domain/ValueObjects/Scope.cs:16) | T2 (sites S1-S6) | covered; predicted called | called: AuthorizeHandler.cs:55, GrantConsentHandler.cs:56 and :80, GetAuthorizationDetailsHandler.cs:45, ExchangeTokenHandler.cs:124, GetUserInfoHandler.cs:35-36 (whole-word search of the session's touched files at 0c9d338; none present at 95f35be). Prediction confirmed |
