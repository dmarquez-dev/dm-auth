# Coverage

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| D1 Authenticated GET returns 200 with `clientName` | T1 | covered | met (T1 19/19 met) |
| D2 Unknown prefixed `client_id` returns 404 | T1 | covered | met (T1 19/19 met) |
| D3 Unauthenticated GET returns 401 | T1 | covered | met (T1 19/19 met) |
| D4 Handler: found, unknown and inactive, with unit tests | T1 | covered | met (T1 19/19 met) |
| D5 `consentApi.getConsentClient` and its unit test | T2 | covered | met (T2 21/21 met) |
| D6 Name shown as label, `Client ID: <id>` as secondary detail | T2 | covered | met (T2 21/21 met) |
| D7 `client_id` fallback while pending or failed; buttons depend on antiforgery only | T2 | covered | met (T2 21/21 met) |
| D8 Vitest tests for D6 and D7 | T2 | covered | met (T2 21/21 met) |
| D9 Integration tests for D1, D2, D3, D11 and D12 | T1 | covered | met (T1 19/19 met) |
| D10 Build, unit suite, consent-flow integration filter, client build, test and lint (session files, summary unchanged) | T1 (.NET), T2 (client) | covered | met (T1 19/19 met; T2 21/21 met, criterion 21's summary figure amended to 12 problems (4 errors, 8 warnings) by A1 under E1) |
| D11 Inactive client returns 404 | T1 | covered | met (T1 19/19 met) |
| D12 Missing or malformed `client_id` returns 400 | T1 | covered | met (T1 19/19 met) |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| `getConsentClient` (`GET /connect/consent/client`) | T2 (definition site `src/DMAuth.Client/src/api/consentApi.ts:8`; the endpoint it calls is T1's `AuthController.GetConsentClientAsync`) | T2 (`consentApi.getConsentClient`, called by `ConsentPage`); T1 integration tests | covered; predicted `called` | called: `src/DMAuth.Client/src/pages/ConsentPage.tsx:53`, found by the whole-repository search at `d3620a3` after the owns-scoped search discarded it as the defining task's own file; absent at base `a6b9efc` (`git grep -c -w getConsentClient a6b9efc -- src tests` prints nothing). Prediction confirmed |
