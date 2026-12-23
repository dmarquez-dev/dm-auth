sir-sdlc 1.0.62 — Gate 3 report — Small

**Decisions needed:** none.

## 2. Acceptance criteria

- **C1** · met · injected defect, reviewer-reproduced: `IntegrationTestFactory.CreateAuthenticatedClientAsync` calls `EnsureSuccessStatusCode()` on both responses. With the login sent a wrong password, `ChangePassword_WithWrongCurrentPassword_Returns401Unauthorized` fails with an `HttpRequestException` 401 at `IntegrationTestFactory.cs:186`; with a bad register call it fails with a 400 at `:180`.
- **C2** · met · injected defect, reviewer-reproduced: both copies make the same check. In `RaceGateHost`, a test using it fails at `RaceGateHost.cs:96` (bad login) and `:90` (bad register). In `AuthorizeTests`, the 3 tests that use the private helper fail at `AuthorizeTests.cs:292` (bad login) and `:286` (bad register).
- **C3** · met · injected defect, reviewer-reproduced: with `SignOutAsync` removed from `UserController.LogoutAsync`, only the new `Logout_WhenAuthenticated_EndsClientSession` fails, at `LogoutUserTests.cs:86` (expected 401, found 200). The other 4 tests in the class pass, so none of them would have caught it.
- **C4** · met · injected defect, reviewer-reproduced: with the handler keeping the old password hash, only the new `ChangePassword_WithValidCredentials_OnlyNewPasswordLogsIn` fails, at `ChangeUserPasswordTests.cs:86` (the old password got 200). With the handler storing a different password, the same test fails at `:87` (the new password got 401), so each half of the check works on its own.
- **C5** · met · injected defect, reviewer-reproduced: with the `GrantedAt` assignment deleted, only `UpdateGrantedScopes_UpdatesGrantedAt` fails, at `ConsentTests.cs:63`. The test first waits, for at most 1 second, until the clock has passed the construction time, so the two times can never be equal.
- **C6** · met: `git diff --stat 5be30af` lists 6 files, all under `tests/` and all on the Gate 1 card. No other test file needed fixing.
- **C7** · met · reviewer-reproduced: `dotnet build src/DM-Auth.sln --no-incremental` reports 0 warnings and 0 errors, as it did before the change. `dotnet test src/DM-Auth.sln --no-build` exits 0 with 408 unit and 472 integration tests passed. The implementer measured 408 and 470 before the change; the 2 extra are the new tests.

**Human checks.** None for this session, as Gate 1 listed.

Still open in `.sir/backlog.md`, each made from the main checkout at `main` by the steps its own row gives:

- 20261210-1908-azure-infra-bicep: the rest of the runbook walkthrough after a redeploy re-runs both Run Commands.
- 20261214-1744-vm-deploy-cicd: the GitHub and Azure setup in `docs/deployment.md` section 15 and the 21 observations of the `CI/CD` workflow, the ruleset and vm-shared.
- 20261215-2015-ci-cd-migrations: the migrations steps of the first `CI/CD` push run after its merge, the `__EFMigrationsHistory` listing on vm-shared, and `setup.ps1`'s tool-restore banner.
- 20261216-1651-user-self-service: the computed version in the `CI/CD` run, `GET /api/version`, and the version in the deployed SPA.
- 20261218-2331-aspnetcore-auto-publish: the first re-run of a `Publish DMAuth.AspNetCore` run.

## 3. What ran

- **T1** · sir-test-engineer, then sir-reviewer · test · opus / opus · 1 review · 0 rounds · uncommitted
- Change surface, against `HEAD` (5be30af): `git diff --stat HEAD -- tests/DMAuth.Tests.Integration/Common/IntegrationTestFactory.cs tests/DMAuth.Tests.Integration/Common/RaceGateHost.cs tests/DMAuth.Tests.Integration/Auth/AuthorizeTests.cs tests/DMAuth.Tests.Integration/Users/LogoutUserTests.cs tests/DMAuth.Tests.Integration/Users/ChangeUserPasswordTests.cs tests/DMAuth.Tests.Unit/Domain/Entities/ConsentTests.cs` reports 6 files changed, 108 insertions, 9 deletions. `git status --short` over the same paths shows them modified and no new file. The full diff is `git diff HEAD --` over the same paths.
- Backlog, on approval: rows NT-002, NT-003 and NT-004 are removed and none is added. NT-003's other two parts were already done before this session: `RevokeToken_WhenTokenIssuedToSameClient_RevokesToken` revokes a token and sees it refused, and `UpdateProfile_WithValidDisplayName_PersistsChange` reads the new name back.
- Nothing is committed yet: the one commit comes after approval, on `test/auth-test-false-passes`. Under PR mode GitHub performs the merge, so there is no local merged-tree comparison.

## 4. Advisory findings

- test and CI concerns: 1
  - `tests/DMAuth.Tests.Integration/Auth/ConsentAntiforgeryTests.cs:67` and `:72`, `tests/DMAuth.Tests.Integration/Auth/UserInfoTests.cs:114`: two test classes outside this session's scope still ignore a register or login response. From reading them, a failed sign-in there should show up later as an unrelated failure, not as a false pass; no defect was injected to confirm it.
- cosmetics: 1
  - `tests/DMAuth.Tests.Unit/Domain/Entities/ConsentTests.cs:53` and `:57`: the test reads the real clock, which the test conventions discourage. Avoiding it needs a change under `src/`; the backlog's NT-020 row already asks for that time source. The remaining risk is a rare failure if the system clock steps backwards during the test.
