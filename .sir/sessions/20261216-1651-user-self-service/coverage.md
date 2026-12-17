# Coverage

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| 1. `GET /api/consents` lists only the signed-in user's consents; 401 without a session | T2 | covered | met (T2 20/20 met) |
| 2. `DELETE /api/consents/{id}` 204 for an owned consent; 404 for another user's or unknown | T2 | covered | met (T2 20/20 met) |
| 3. A consent revoke revokes that user's tokens and codes for that client only | T1 (SQLite and in-memory repository tests), T2 (HTTP) | covered | met (T1 23/23 met, T2 20/20 met) |
| 4. After a revoke, the next authorize answers with the consent step | T2 | covered | met (T2 20/20 met) |
| 5. Connected apps page: cards, revoke, error, empty state | T6 | covered | met (T6 18/18 met) |
| 6. Connected apps linked from the sidebar and the dashboard | T9 | covered | met (T9 17/17 met) |
| 7. Deactivate 204; repeat deactivate 409 (DA-011) | T3 | covered | met (T3 25/25 met, after A2 and A4) |
| 8. Reactivate 204; on an active client 409 | T3 | covered | met (T3 25/25 met) |
| 9. DELETE on an inactive client removes it with its consents, codes and tokens | T1 (SQLite cascade), T3 (HTTP) | covered | met (T1 23/23 met, T3 25/25 met) |
| 10. DELETE on an active client 409; another user's client or unknown id on all three endpoints | T3 | covered; another user's client answers 403 (Gate 2 D2) | met (T3 25/25 met) |
| 11. Client detail page offers Deactivate/Reactivate by state, Delete permanently only when inactive, permanent-deletion text | T7 | covered | met (T7 18/18 met) |
| 12. Delete modal error state (FE-008) | T7 | covered | met (T7 18/18 met) |
| 13. `POST /api/users/me/delete` with the right password removes the user, their clients and dependents, clears the cookie | T1 (SQLite), T4 (SQLite handler and HTTP) | covered | met (T1 23/23 met, T4 16/16 met) |
| 14. Wrong password 400 and nothing removed; 401 without a session | T4 | covered | met (T4 16/16 met) |
| 15. Account deletion in one transaction | T4 | covered | met (T4 16/16 met) |
| 16. Profile Danger zone with password and typed email | T8 | covered | met (T8 15/15 met) |
| 17. `Directory.Build.props` MAJOR.MINOR 1.0; unstamped build reads `1.0.0-dev` | T5 | covered | met (T5 29/29 met) |
| 18. Anonymous `GET /api/version` | T5 | covered | met (T5 29/29 met) |
| 19. CI computes the version once from full history and stamps the API and the SPA | T5 | covered | met (T5 29/29 met) |
| 20. SPA shows the version in the AppLayout and PublicLayout footers | T9 | covered | met (T9 17/17 met) |
| 21. Runbook describes the version | T5 | covered | met (T5 29/29 met) |
| 22. No migration added | T5 | covered | met (T5 29/29 met) |
| 23. Final .NET build and test, client lint, test and build | T5 (.NET half), T9 (client half) | covered | met (T5 29/29 met, T9 17/17 met) |
| 24. Human check: revoked consent brings back the consent screen | T2, T6, T9 (behaviour); orchestrator (stack preparation) | uncovered (stack preparation); orchestrator's (Gate 2 D5): no task has the local SQL database or a browser. Evidence before Gate 3, recorded in this row's End state: `dotnet ef migrations list --project src/DMAuth.Infrastructure --startup-project src/DMAuth.Web` output with no pending migration, and the registered test client's id with redirect URI `http://localhost:<port>/callback` | met: human check HC1 passed at Gate 3, against the worktree at 0f13139 (steps S1 to S5 and HC1 of report.md, run from the main checkout root with the worktree as the argument). Orchestrator's evidence at Gate 3: `dotnet ef migrations list --project <worktree>/src/DMAuth.Infrastructure --startup-project <worktree>/src/DMAuth.Web --no-build` at 0f13139, exit 0, listed 5 applied migrations and 2 pending on `localhost\Dev`: `20261207221124_AddRevokedAtToAuthorizationCodes (Pending)`, `20261208185525_AddPasswordChangedAtToUsers (Pending)`. Applying them needs the user's say-so (lessons line 10), and the API cannot register a client until they are applied, so the orchestrator registered no test client: HC1's steps apply the two migrations and register the test client (redirect URI `http://localhost:5180/callback`) in the SPA. |
| 25. Human check: client deactivate, reactivate, deactivate, delete | T3, T7 (behaviour); orchestrator (stack preparation) | uncovered (stack preparation); orchestrator's (Gate 2 D5), evidence as row 24 | met: human check HC2 passed at Gate 3, against the worktree at 0f13139; stack preparation as row 24 |
| 26. Human check: deleted account cannot sign in and its clients are gone | T4, T8 (behaviour); orchestrator (stack preparation) | uncovered (stack preparation); orchestrator's (Gate 2 D5), evidence as row 24 | met: human check HC4 passed at Gate 3, against the worktree at 0f13139; stack preparation as row 24 |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| listConsents (`GET /api/consents`) | T2 (`ConsentController.cs:36`) | T6 | covered | called: `src/DMAuth.Client/src/api/consentApi.ts:12`, from `ConnectedAppsPage.tsx:62` |
| revokeConsent (`DELETE /api/consents/{id}`) | T2 (`ConsentController.cs:63`) | T6 | covered | called: `consentApi.ts:15`, from `ConnectedAppsPage.tsx:66` |
| deactivateClient (`POST /api/clients/{id}/deactivate`) | T3 (`ClientController.cs:155`) | T7 | covered | called: `clientApi.ts:26`, from `ClientDetailPage.tsx:178` |
| reactivateClient (`POST /api/clients/{id}/reactivate`) | T3 (`ClientController.cs:185`) | T7 | covered | called: `clientApi.ts:29`, from `ClientDetailPage.tsx:187` |
| deleteClient (`DELETE /api/clients/{id}`) | T3 (`ClientController.cs:216`) | T7 | covered | called (pre-existing): `ClientDetailPage.tsx:169` (`clientApi.deleteClient`, at `:118` at 4902a3a) |
| deleteAccount (`POST /api/users/me/delete`) | T4 (`UserController.cs:209`) | T8 | covered | called: `userApi.ts:27`, from `ProfilePage.tsx:91` |
| `IRepository<T>.Remove` | T1 (`Repository.cs:42`) | T2, T3, T4 | covered | called: `RevokeConsentHandler.cs:58`, `DeleteClientHandler.cs:60`, `DeleteUserAccountHandler.cs:74` and `:77` |
| `IConsentRepository.FindByUserIdAsync` | T1 (`ConsentRepository.cs:26`) | T2 | covered | called: `GetConsentsByUserHandler.cs:39` |
| `IClientRepository.FindByIdsAsync` | T1 (`ClientRepository.cs:44`) | T2 | covered | called: `GetConsentsByUserHandler.cs:49` |
| `IRefreshTokenRepository.RevokeByUserAndClientAsync` | T1 (`RefreshTokenRepository.cs:85`) | T2 | covered | called: `RevokeConsentHandler.cs:60` |
| `IAuthorizationCodeRepository.RevokeUnusedByUserAndClientAsync` | T1 (`AuthorizationCodeRepository.cs:58`) | T2 | covered | called: `RevokeConsentHandler.cs:65` |
| `PersistenceTestDatabase.CreateContext(params IInterceptor[])` (test seam) | T1 (`PersistenceTestDatabase.cs`) | T4 | covered | called (test seam): `tests/DMAuth.Tests.Integration/Persistence/DeleteUserAccountHandlerTests.cs:129` |
| `PersistenceTestDatabase.SeedConsentAsync` (test seam) | T1 (`PersistenceTestDatabase.cs:229`) | T4 | covered | called (test seam): `DeleteUserAccountHandlerTests.cs:178` |
| `ConnectedAppsPage` | T6 (`ConnectedAppsPage.tsx:56`) | T9 | covered | called: `src/DMAuth.Client/src/App.tsx:15` and `:48` |
| V1 `VITE_APP_VERSION` | T5 (`ci-cd.yml:269`) | T9 | covered | applied: set at `.github/workflows/ci-cd.yml:269`, read at `src/DMAuth.Client/src/components/AppVersion.tsx:6` |
| V2 version string format | T5 (`.github/scripts/compute-version.mjs`) | T9 | covered | applied: computed by `.github/scripts/compute-version.mjs` (reviewer-reproduced `1.0.57+4902a3a`), fallback `1.0.0-dev` in `AppVersion.tsx` |
