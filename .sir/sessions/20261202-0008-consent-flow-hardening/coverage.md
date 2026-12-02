# Coverage

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| 1. Unauthenticated authorize → `<BaseUrl>/login?returnUrl=` | T2 | covered | met (T2 38/38 met) |
| 2. Consent-required authorize → `<BaseUrl>/consent?...` | T2 | covered | met (T2 38/38 met) |
| 3. `Client:BaseUrl` declared, empty keeps relative, no doubled slash, malformed fails startup | T2 | covered | met (T2 38/38 met) |
| 4. SPA Deny is a form POST to `/connect/consent/deny`; no `new URL`, no `window.location.href` | T3 | covered | met (T3 22/22 met) |
| 5. Deny to a registered URI → 302 with `error=access_denied` and `state`, query kept | T1, T2 | covered | met (T1 15/15 met, T2 38/38 met) |
| 6. Unregistered or malformed URI → 400, unknown client → 404, no `Location` | T1, T2 | covered | met (T1 15/15 met, T2 38/38 met) |
| 7. Consent and deny POSTs without a valid token → 400, no `Location` | T2 | covered | met (T2 38/38 met) |
| 8. SPA fetches the token, posts it with Approve and Deny, buttons disabled while loading or failed, alert on failure | T3 (client), T2 (endpoint) | covered | met (T3 22/22 met, T2 38/38 met) |
| 9. `dm_auth_antiforgery` cookie HttpOnly, Secure, SameSite=None | T2 | covered | met (T2 38/38 met) |
| 10. antiforgery grep prints registration and validation sites | T2 | covered | met (T2 38/38 met) |
| 11. Every `TokenAsync` response has no-store and Pragma; NoStore grep prints a line | T2 | covered | met (T2 38/38 met) |
| 12. Each fix has a test that fails before and passes after | T1, T2, T3 | covered | met (T1 15/15 met, T2 38/38 met, T3 22/22 met) |
| 13. Build, unit, integration, client test and client build pass at the tip | T1, T2, T3 | covered | met (T1 15/15 met, T2 38/38 met, T3 22/22 met; client test and build re-probed at c60ba72 at Gate 3: 152 passed, build exit 0) |
| 14. Browser check of the `:146` and `:12` Verify steps | human check | uncovered; D1: human check at Gate 3, run locally (API dev profile + SPA on 5173, dev `Client:BaseUrl`), signed out authorize at `https://localhost:7259/connect/authorize` for a dev-registered client reaches the SPA consent page, and Deny on `/consent?client_id=x&redirect_uri=https://example.org/&...` does not reach example.org | met, decided by human check H1 (with H2): the user ran both from the session worktree at c60ba72 with `dotnet run --project <worktree>/src/DMAuth.Web --launch-profile https` and `$env:VITE_API_BASE_URL='https://localhost:7259'; npm --prefix <worktree>/src/DMAuth.Client run dev`, after E3 applied migration 20260506171955_AddDataProtectionKeys to the dev database; both passed |
| 15. The four rows removed from `.sir/backlog.md` at Gate 3, nothing else removed | orchestrator (a task has no git and the edit is Gate 3's) | uncovered; D2: orchestrator, evidence `git diff 15a5790 <records commit> -- .sir/backlog.md` removes exactly the FE-001, FE-002/IW-002, IW-003 and external-sso-readiness F1 rows and adds only rows Gate 3 carries | met, applied after approval: `git diff 15a5790 -- .sir/backlog.md` in the main checkout before the records commit removes exactly the FE-001, FE-002/IW-002, IW-003 and F1 rows, adds the 4 rows Gate 3 carried, and rewrites the FE-023 row in place to drop its `types/oauth.ts` "never imported" clause, which this session's `consentApi.ts` import made false (5 insertions, 5 deletions) |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| `DenyConsentCommand` | T1 | T2 | covered; predicted `called` | called: `src/DMAuth.Web/Auth/AuthController.cs:233` (absent at 15a5790); prediction confirmed |
| `authorize` | T2 | external (browsers and SPA `/login`, `/consent` routes); T2 tests | covered; predicted `called` | called (pre-existing): `src/DMAuth.Web/Discovery/DiscoveryController.cs:30` advertises it and `src/DMAuth.Client/src/api/client.ts:27` matches it, both present at 15a5790; an OpenAPI operationId has no code spelling, so the route path `/connect/authorize` was searched (definition `AuthController.cs:67`); prediction confirmed |
| `getConsentAntiforgeryToken` | T2 | T3 | covered; predicted `called` | called: `src/DMAuth.Client/src/api/consentApi.ts:6` (absent at 15a5790), searched by route path `/connect/consent/antiforgery` (definition `AuthController.cs:136`); prediction confirmed |
| `grantConsent` | T2 | T3 | covered; predicted `called` | called (pre-existing): `src/DMAuth.Client/src/pages/ConsentPage.tsx:131` (`:123` at 15a5790), searched by route path `/connect/consent` (definition `AuthController.cs:162`); prediction confirmed |
| `denyConsent` | T2 | T3 | covered; predicted `called` | called: `src/DMAuth.Client/src/pages/ConsentPage.tsx:155` (absent at 15a5790), searched by route path `/connect/consent/deny` (definition `AuthController.cs:218`); prediction confirmed |
