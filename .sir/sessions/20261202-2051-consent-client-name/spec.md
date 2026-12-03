# Consent screen shows the client name

Label the requesting OAuth client on the consent screen with its registered name (`Client.ClientName`) instead of its raw `client_id`.

## Context

DM Fitness ran its OIDC sign-in against a local DM Auth instance, and the consent page labelled the requester `dmauth_JU2S1OG0e58NvC-v8ULsFQ`. `ConsentPage.tsx:88` renders `clientId`, read from the `client_id` query parameter at `:32`. The page's only API call is `consentApi.getAntiforgeryToken` (`consentApi.ts:5-6`), so it has no source for the name. The name exists server-side (`Client.cs:20`), and `IClientRepository.FindByClientIdAsync` resolves a client by its public id, but no endpoint exposes it to the SPA. This is part of clearing backlog items so DM Auth is ready for external integrations.

## Definition of done

- [ ] D1 An authenticated `GET /connect/consent/client?client_id=<id>` returns 200 with `{ "clientName": <Client.ClientName> }` for an active registered client.
- [ ] D2 The same GET returns 404 for a correctly prefixed `client_id` that no client has.
- [ ] D3 The same GET returns 401 without an authenticated session.
- [ ] D4 A new Application query handler (`GetConsentClientHandler`) returns the client's name for a known active `client_id`, and a not-found result for an unknown or inactive one, with a unit test for each of the three cases.
- [ ] D5 `consentApi.getConsentClient(clientId)` calls `GET /connect/consent/client` with `client_id` as a query parameter, and has a unit test.
- [ ] D6 Once the name has loaded, `ConsentPage` shows the client name as the requester label, and the `client_id` stays visible as secondary detail reading `Client ID: <client_id>`.
- [ ] D7 While the name is loading, or after its fetch fails (404, any other HTTP error, or a network error), `ConsentPage` shows the `client_id` as the requester label, shows no secondary detail and no error for the name, and Allow/Deny enablement depends only on the antiforgery token.
- [ ] D8 Vitest tests cover D6 and D7: name shown; 404 fallback; failed-fetch fallback; Allow/Deny not blocked while the name is pending or after it fails; an unauthenticated user is redirected without the name being requested.
- [ ] D9 Web integration tests cover D1, D2, D3, D11 and D12.
- [ ] D10 At the tip: `dotnet build src/DM-Auth.sln` exits 0; the unit suite passes; the five consent-flow integration classes pass by filter; `npm run build` and `npm run test` in `src/DMAuth.Client` exit 0; and `npm run lint` reports no problem in a file this session touches, with its summary unchanged from base (6 problems: 4 errors, 2 warnings, all in files this session does not touch).
- [ ] D11 The same GET returns 404 for an inactive client, with the same message as an unknown one.
- [ ] D12 The same GET returns 400 for a missing `client_id`, or for one that does not begin with `OAuth:ClientIdPrefix`.

## Scope

- T1 (backend): the `GetConsentClient` Application feature, the new `AuthController` action, and their unit and integration tests.
- T2 (frontend): the `ConsentClient` type, `consentApi.getConsentClient`, the `ConsentPage` label and its fallback, and their Vitest tests.
- Human check, carried to Gate 3: start the DM Auth API and the SPA locally, first running `dotnet ef migrations list --project src/DMAuth.Infrastructure --startup-project src/DMAuth.Web` and applying any pending migration with the user's say-so (project lessons). Then run DM Fitness against that instance, sign in, and reach the consent screen. The predicted appearance: the sentence above "Requested permissions" begins with DM Fitness's registered client name, and below it a smaller line reads `Client ID: dmauth_…`.

### Not in scope

- Wrapping `/consent` in `ProtectedRoute`, and `retry: false` on the antiforgery query (two existing backlog rows that touch the same page).
- The 6 lint problems present at base in `ClientCreatePage.tsx`, `ClientDetailPage.tsx`, `tests/e2e/auth.spec.ts`, `tests/e2e/fixtures/auth.ts` and `tests/e2e/profile.spec.ts`.
- The integration test classes outside the consent flow. Their token tests were intermittent in the prior session's verification record, though this session's probe passed all 153 at `a6b9efc`.
- Showing anything beyond the name (logo, URI, owner).

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| Route, parameter and body of the new read | `GET /connect/consent/client?client_id=<id>`, `[Authorize]` with no scheme, returning `{ "clientName": string }` | 1 Repo evidence | `AuthController.cs:140-141` (sibling `consent/antiforgery`); `AuthorizeRequest.cs:13` (`client_id` query name); `Program.cs:108-110` (default camelCase JSON) |
| How is an inactive client treated? | As unknown: 404 with the same message | 1 Repo evidence | `AuthorizeHandler.cs:37`, `GrantConsentHandler.cs:42`, `DenyConsentHandler.cs:34` all refuse an inactive client; `ClientRepository.cs:15-22` has no `IsActive` filter, so the handler checks it |
| How is a missing or malformed `client_id` treated? | 400, the same prefix rule as the sibling validator | 1 Repo evidence | `GetAuthorizationDetailsValidator.cs:26-30`; prefix `dmauth_` at `appsettings.json:19` |
| What are the Application types named? | `GetConsentClientQuery`, `GetConsentClientHandler`, `GetConsentClientValidator` and `GetConsentClientResponse`, in `Features/Auth/GetConsentClient/` | 1 Repo evidence | The backend discipline's CQRS and layers rules; sibling folders under `src/DMAuth.Application/Features/Auth/` |
| What form does the secondary `client_id` detail take? | A separate element whose whole text is `Client ID: <client_id>`, rendered only once the name has loaded | 4 Documented assumption | Keeps the label distinguishable by text in tests without a `data-testid`; in the fallback the label already is the `client_id` |
| How does the name query behave? | Its own `useQuery`, keyed with `clientId`, `staleTime: Infinity`, enabled only when authenticated with a non-empty `client_id`, issued alongside the antiforgery query | 1 Repo evidence | React discipline (query keys, static data, parallel requests); sibling query at `ConsentPage.tsx:42-46` |
| Can T1 and T2 run at once? | Yes. Only T1 runs `dotnet` and only T2 runs `npm`, and their outputs do not overlap | 1 Repo evidence | `src/DM-Auth.sln` lists 4 src and 2 test `.csproj` and no client project; `DMAuth.Web.csproj` has no npm hook |
| Can one task's injected defects be seen by the other? | No. Each task injects only into production files it owns, and neither task's commands read the other's files | 1 Repo evidence | Ownership sets in `manifest.json`; the two toolchains above |
| How is the integration suite gated? | By a filter over the five consent-flow classes (30 tests at base, plus the new class) | 1 Repo evidence | Prior session's `state.json` verification record (intermittent token tests); filter run at `a6b9efc` printed Passed 30, Total 30 |
| How are client dependencies installed in the worktree? | `npm ci --legacy-peer-deps --prefix src/DMAuth.Client`, as T2's first step | 1 Repo evidence | `.sir/lessons.md` (npm 11.6.2 and the optional wasm32 peers) |

## Contracts

- [`contracts/consent-client.openapi.yaml`](contracts/consent-client.openapi.yaml): `GET /connect/consent/client` (`getConsentClient`), its 200/400/401/404 responses, and the `GetConsentClientResponse` (C#) and `ConsentClient` (TypeScript) declarations.

## Open questions

None.
