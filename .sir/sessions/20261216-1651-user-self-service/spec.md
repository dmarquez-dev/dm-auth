# User self-service controls and a site version

A signed-in user can see and revoke their consents, deactivate, reactivate and permanently delete their own clients, and delete their own account with everything it owns; every deployed build shows a version that rises with each deployment.

## Context

Measured at base `4902a3a` (`main`) unless a session id is named. Decisions D1–D11 are in `discussion.md`.

- **Consents.** `IConsentRepository` has one method, `FindByUserAndClientAsync` (`src/DMAuth.Domain/Interfaces/IConsentRepository.cs:14`), and no endpoint lists or deletes a consent. `.sir/backlog.md` line 114 (20261202-0008-consent-flow-hardening) asks for exactly this. The refresh-token and authorization-code repositories already revoke per user through staged revocations (`RevokeByUserAsync`, `RevokeUnusedByUserAsync`; `DmAuthDbContext.StageRefreshTokenRevocation` and `StageAuthorizationCodeRevocation`), which `ChangeUserPasswordHandler` calls.
- **Clients.** `DELETE /api/clients/{id}` (`ClientController.cs:151`) only calls `client.Deactivate()` (`DeleteClientHandler.cs:35`), which throws `DomainException` on an inactive client (`ClientMethods.cs:41-43`), while the SPA's delete modal says the client "will be permanently deleted" (`ClientDetailPage.tsx:38`). Backlog line 7 (FE-008, no error state in the delete modal) and line 29 (DA-011, a repeat delete throws) are defects in this code. `GetClientsByOwnerQuery` returns inactive clients too: `ClientRepository.cs` applies no `IsActive` filter.
- **Account.** `UserController` (`api/users`) has register, login, logout, `me`, `PUT me` and `POST me/change-password`, and no delete. Client→User is `Restrict` (`ClientConfiguration.cs:77`); Consent, RefreshToken and AuthorizationCode cascade from both User and Client. `IRepository<T>` declares `FindByIdAsync`, `Add` and `Update` and no removal.
- **Version.** No git tags; `src/DMAuth.Client/package.json` reads `0.0.0`; `Directory.Build.props` sets only `TargetFramework`, `Nullable` and `ImplicitUsings`. `.github/workflows/ci-cd.yml` publishes the API in `package-api` (`dotnet publish`, line 80) and builds the SPA in `package-spa` with `VITE_API_BASE_URL` in its environment (lines 233-235), and stamps no version. `git rev-list --count --first-parent 4902a3a` prints 57.

## Definition of done

Consents (item 1, D4, D5):

1. `GET /api/consents` for a signed-in user returns 200 with that user's consents only, each carrying the consent id, the client's name, the granted scopes and the granted date; with no session cookie it returns 401.
2. `DELETE /api/consents/{id}` deletes a consent the signed-in user owns and returns 204; for another user's consent or an unknown id it returns 404 and the consent row is unchanged.
3. Deleting a consent revokes that user's live refresh tokens and unused authorization codes for that client in the same save, and leaves the same user's tokens and codes for other clients, and other users' tokens and codes for that client, unrevoked.
4. After a consent is deleted, the next `GET /connect/authorize` by that user for that client answers with the consent step rather than issuing a code.
5. A "Connected apps" SPA page shows one card per consent with the client name, the granted scopes, the granted date and a Revoke action; a successful revoke removes the card, a failed one shows an error on the page, and a user with no consents sees an empty state.
6. The Connected apps page is linked from the signed-in sidebar in `AppLayout` and from a shortcut on the dashboard.

Clients (item 2, D6, D3):

7. `POST /api/clients/{id}/deactivate` on the owner's active client returns 204 and leaves it inactive; on an already inactive client it returns a 409 problem response rather than a 500 (DA-011).
8. `POST /api/clients/{id}/reactivate` on the owner's inactive client returns 204 and leaves it active; on an active client it returns 409.
9. `DELETE /api/clients/{id}` on the owner's inactive client returns 204 and removes the client row together with every consent, authorization code and refresh token that references it.
10. `DELETE /api/clients/{id}` on an active client returns 409 and removes nothing; on another user's client the deactivate, reactivate and delete endpoints each return 403 and change nothing, as `GET` and `PUT /api/clients/{id}` already do (Gate 2 D2), and on an unknown id each returns 404.
11. The client detail page offers Deactivate on an active client and Reactivate on an inactive one, and offers Delete permanently only on an inactive client; the delete confirmation states that the deletion is permanent and removes the client's consents and tokens.
12. The delete confirmation modal shows an error message and stays open when the delete request fails (FE-008).

Account (item 3, D7):

13. `POST /api/users/me/delete` with the signed-in user's correct current password returns 204, removes the user and every client the user owns, removes every consent, authorization code and refresh token that references the user or any of those clients, and clears the authentication cookie.
14. The same request with a wrong password returns a 400 problem response and removes nothing; without a session cookie it returns 401.
15. The account deletion runs in one transaction: a failure part way through leaves the user, their clients and every dependent row in place.
16. The Profile page has a Danger zone whose Delete account action asks for the current password and for the account email typed exactly, keeps its confirm button disabled until the typed email matches, shows the API's error on failure, and on success leaves the user signed out on a public page.

Version (item 4, D8, D9):

17. `Directory.Build.props` declares the version's MAJOR.MINOR as `1.0`, and a build with no version properties passed in reports `1.0.0-dev`.
18. `GET /api/version` answers anonymously with 200 and a JSON body carrying the running assembly's informational version: `1.0.0-dev` on a local build.
19. The CI/CD workflow computes the version once per run as `<MAJOR.MINOR from Directory.Build.props>.<git rev-list --count --first-parent HEAD>+<7-character short sha>` from a checkout with full history, and passes that one value to the API publish and the SPA build.
20. The SPA shows the version as small muted text in the footer of the signed-in sidebar (`AppLayout`) and of `PublicLayout`, reading `1.0.0-dev` on a local build.
21. The deployment runbook says how the version is computed and where MAJOR.MINOR is bumped.

Cross-cutting:

22. No EF Core migration is added: `src/DMAuth.Infrastructure/Migrations` holds the same files at the session tip as at `4902a3a`.
23. On the final tree, `dotnet build src/DM-Auth.sln` and `dotnet test src/DM-Auth.sln` succeed, and `npm --prefix src/DMAuth.Client run lint`, `run test` and `run build` succeed.

Human check at Gate 3 (D10), one local-stack walk-through with migrations applied and a redirect-receiving localhost client (lessons lines 10 and 22), observing each of:

24. A consent revoked on the Connected apps page is followed, on that client's next sign-in, by the consent screen.
25. A client deactivated, reactivated, deactivated again and permanently deleted disappears from the client list.
26. An account deleted from the Profile page cannot sign in again, and its clients are gone.

## Scope

All four items of D2: consent listing and revocation (API and SPA), client deactivate, reactivate and permanent delete (API and SPA), account self-deletion (API and SPA), and a build version stamped by CI/CD and shown by the API and the SPA. Backlog line 114 and lines 7 (FE-008) and 29 (DA-011) are delivered here and removed at Gate 3 (D3).

### Not in scope

- Seeing the version on the deployed site: it needs the merge and the deploy, so it becomes a backlog row at Gate 3 (D10, lesson line 34).
- Recovering a deleted account or client: both deletions are hard deletes (D6, D7).
- Administrator management of other users' accounts, clients or consents.
- Notifying a user, or a client's owner, by email when a consent, client or account is removed.
- Git tags, release notes or a changelog for the version.
- Ending a deleted account's other signed-in sessions: nothing validates the cookie against the database (no `OnValidatePrincipal` in `src/` at `4902a3a`), so another session of a deleted user stays valid until it expires, and a write from it such as `POST /api/clients` fails on a foreign key with a 500. This is carried to `.sir/backlog.md` at Gate 3 as a row citing `Where (at 4902a3a)` (Gate 2 D4).

Gate 3 preparation (Gate 2 D5): before Gate 3 the orchestrator prepares the local stack for items 24–26: it runs `dotnet ef migrations list` and has the user apply any pending migration, registers a test client with redirect URI `http://localhost:<port>/callback` and a Node receiver (lessons line 22), and gives the start commands. It records the migrations list output and the client id in `coverage.md`.

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| Where do the consent endpoints live? | A new cookie-authenticated `api/consents` controller beside `api/users` and `api/clients`, not on the OAuth `AuthController` | 1 | `src/DMAuth.Web/Users/UserController.cs:22`, `src/DMAuth.Web/Clients/ClientController.cs:19` |
| How does a consent revoke revoke the client's tokens and codes? | Through the existing staged-revocation path, scoped to one user and one client, saved with the consent deletion | 1 | `src/DMAuth.Infrastructure/Persistence/DmAuthDbContext.cs:113`, `:135`; `src/DMAuth.Application/Features/Users/ChangePassword/ChangeUserPasswordHandler.cs:50-54` |
| What request deletes an account? | `POST /api/users/me/delete` with the current password in the body, after `POST me/change-password`; the typed email is a client-side guard and is not sent | 1 and 4 | `src/DMAuth.Web/Users/UserController.cs:176` |
| Do inactive clients stay in the owner's list? | Yes, already: the owner query applies no `IsActive` filter, so a deactivated client can be reactivated or deleted from the list | 1 | `src/DMAuth.Infrastructure/Persistence/Repositories/ClientRepository.cs` (no `IsActive` reference) |
| Where can cascade deletes be tested on a relational provider? | The persistence test database runs SQLite as well as the in-memory provider | 1 | `tests/DMAuth.Tests.Integration/Persistence/PersistenceTestDatabase.cs:72`, `:77` |
| How does the SPA receive the version? | A Vite build-time environment variable set by the `package-spa` job, as `VITE_API_BASE_URL` is, falling back to `1.0.0-dev` | 1 | `src/DMAuth.Client/src/api/client.ts:5`; `.github/workflows/ci-cd.yml:233-235` |
| Can tasks build concurrently in one worktree? | Not within a stack: the .NET projects share `obj/` and `bin/`, and the client has one `node_modules`, its tsbuildinfo under it and one `dist/`. So T1–T5 form one serial chain and T6–T9 another. The two chains share no build output and run in parallel | 1 | `src/DMAuth.Client/tsconfig.app.json:3`; `src/DM-Auth.sln` lists only .NET projects |
| Which tasks inject defects into production files, and does that order anything? | Every task injects into files it owns to show its tests can fail. Within a chain the serial order keeps injections apart; across chains `dotnet build`/`test` read no client file and the client's lint, test and build read no .NET file. So nothing is ordered beyond the two chains | 1 | `manifest.json` injection criteria of T1–T9 |
| Where are cascade and transaction behaviours tested? | On SQLite only: the in-memory provider of the HTTP tests does not cascade to untracked rows, and failed-save behaviour differs by provider (lessons line 25) | 1 | `tests/DMAuth.Tests.Integration/Common/IntegrationTestFactory.cs:86-87`; `PersistenceTestDatabase.cs:38` |
| Does SQLite enforce the Restrict between Client and User in those tests? | Yes, Microsoft.Data.Sqlite turns foreign keys on by default; T1's Restrict test is the control that would show otherwise | 3 | Microsoft Learn, Microsoft.Data.Sqlite connection strings, `Foreign Keys`; `ClientConfiguration.cs:77` |
| Does one save delete the user's clients before the user? | EF Core orders the `Clients` delete before the `Users` delete within one save; T4's interceptor test asserts it as a precondition and stops rather than weaken if it does not hold | 4 | Judgment, checked by T4's test |
| What does a wrong password on account deletion answer? | 400, not 401, because the SPA's interceptor redirects every 401 to `/login` and the error must show in place | 1 | `src/DMAuth.Client/src/api/client.ts:46` |
| Does the .NET SDK change the informational version? | Yes: it appends `+<SourceRevisionId>` by default, so `Directory.Build.props` sets `IncludeSourceRevisionInInformationalVersion` to false | 1 | `C:/Program Files/dotnet/sdk/10.0.403/Sdks/Microsoft.NET.Sdk/targets/Microsoft.NET.GenerateAssemblyInfo.targets:39`, `:62-73` |
| Can the consent list be ordered by the database? | No: SQLite cannot ORDER BY a DateTimeOffset, so the API list is unordered and the SPA shows newest first | 3 | Microsoft Learn, SQLite EF Core provider limitations; `contracts/persistence.cs` |
| What does the client lint report at base? | Exit 0, 0 errors and 8 warnings: six in the tracked `coverage/` directory, one at `ClientCreatePage.tsx:114` and one at `ClientDetailPage.tsx:95` (`react-hooks/incompatible-library`) | 1 | `npm run lint --prefix src/DMAuth.Client` in the main checkout at `4902a3a` |
| Does the model need a migration at base? | No | 1 | `dotnet ef migrations has-pending-model-changes --no-build` in the main checkout at `4902a3a` (build output newer than the last data-layer change): "No changes have been made to the model since the last migration.", exit 0 |
| Does anything besides T3's and T7's files send DELETE to a client? | No: `GetConsentClientTests.cs`, `DeleteClientTests.cs` (T3) and `tests/e2e/consent.spec.ts` (T7) are the only senders | 1 | `grep -rn -A1 "DeleteAsync(" tests` and `grep -rn "request.delete" src/DMAuth.Client` at `4902a3a` |

## Contracts

- [`contracts/self-service.openapi.yaml`](contracts/self-service.openapi.yaml): the six HTTP operations (listConsents, revokeConsent, deactivateClient, reactivateClient, deleteClient, deleteAccount) between the API tasks and the SPA tasks.
- [`contracts/persistence.cs`](contracts/persistence.cs): the repository members T1 adds (`Remove`, `FindByUserIdAsync`, `FindByIdsAsync`, the two per-client revocations) and the persistence test seam.
- [`contracts/version.md`](contracts/version.md): `VITE_APP_VERSION` and the version string format.
- [`contracts/spa-modules.ts`](contracts/spa-modules.ts): the `ConnectedAppsPage` export T9 routes.

## Open questions

None.
