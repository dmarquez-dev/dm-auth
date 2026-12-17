sir-sdlc 1.0.62 — Gate 3 report — 20261217-1859-integration-readiness

**Decisions needed:** none blocking — Gate 3 asks a disposition on 4 findings in section 4; both escalations resolved with no deferred action.

## 2. Acceptance criteria

42 criteria across 5 tasks, all met (counted by `validate.mjs criteria`).

- **T1** · backend · 9 criteria · 9 met
- **T2** · backend · 9 criteria · 9 met
- **T3** · backend · 7 criteria · 7 met
- **T4** · frontend · 5 criteria · 5 met
- **T5** · backend · 12 criteria · 12 met

**Not met:** none.

Demonstrated criteria: 41 of the 42 carry a demonstration tag, rendered below as 29 rows; T1 c7 carries none.

- **T1 c1** · met · reviewer-reproduced: `grep -n 'ITokenService, TokenService' src/DMAuth.Infrastructure/DependencyInjection.cs` printed one line, `78:		services.AddSingleton<ITokenService, TokenService>();`, when the reviewer ran it.
- **T1 c2** · met · red step: the test at `DependencyInjectionTests.cs:196-222` resolves `ITokenService` from two scopes and asserts `BeSameAs`; the implementer's c2-red.log shows it failing with "Expected secondTokenService to refer to ... but found ..." (Failed: 1).
- **T1 c3** · met · reviewer-reproduced: `grep -rnoE '\.ImportFromPem\(' src --include=*.cs` printed one line, `src/DMAuth.Infrastructure/Security/RsaSigningKey.cs:31:.ImportFromPem(`; the control printed one line, `132:.ImportFromPem(`.
- **T1 c4** · met · injected defect: an empty Dispose at `RsaSigningKey.cs:67-68` failed with "Expected a <System.ObjectDisposedException> to be thrown, but no exception was thrown"; the revert was checked with cmp.
- **T1 c5** · met · injected defect: removing the factory initializer at `RsaSigningKey.cs:38-40` failed with `ObjectDisposedException ... RSABCrypt.GetKey()`; the revert was checked with cmp, and the report names the injection window.
- **T1 c6** · met · reviewer-reproduced: `JwksTests.Jwks_KeyId_MatchesKidHeaderInIssuedAccessTokens` passed in a filtered `--no-build` run (Passed: 1) and in the reviewer's full run.
- **T1 c8, c9** · met · reviewer-reproduced: `dotnet build src/DM-Auth.sln`, also with `--no-incremental`, reported 0 Warning(s) and 0 Error(s); `dotnet test src/DM-Auth.sln --no-build` after that build: exit 0, Unit 406/406, Integration 314/314.
- **T2 c1, c2** · met · red step: `DeleteAccount_WithCorrectPassword_RejectsOtherSessionWith401AndExpiresItsCookie` was red at startRef with `Expected ... Unauthorized {value: 401}, but found ... NotFound {value: 404}`, and its expired-cookie half was red on an empty collection; green in the reviewer's full run.
- **T2 c3** · met · reviewer-reproduced: `grep -rln 'Repository' src/DMAuth.Web --include=*.cs` printed nothing (exit 1); the positive control over `Features/Users/Exists` matched `UserExistsHandler.cs`.
- **T2 c4** · met · reviewer-reproduced: `grep -rn 'RequestServices' src/DMAuth.Web --include=*.cs` printed nothing (exit 1); the positive control matched `SessionCookieEventsTests.cs:102`.
- **T2 c5** · met · injected defect: with the `RedirectToAccessDenied` override at `SessionCookieEvents.cs:81-95` removed, the test failed with `Expected httpContext.Response.StatusCode to be 403, but found 302`; the revert was checked with `cmp`.
- **T2 c6** · met · reviewer-reproduced: both tests pass in the reviewer's full run (Integration Failed 0, Passed 319).
- **T2 c7, c8** · met · reviewer-reproduced: `dotnet build src/DM-Auth.sln`: 0 Warning(s), 0 Error(s); `dotnet test src/DM-Auth.sln --no-build` after that build exited 0 (Unit Passed 408, Integration Passed 319).
- **T2 c9** · met · amended (A2: criterion added; the lookup is a `UserExistsQuery` over `ExistsByIdAsync` with `AnyAsync`) · red step; reviewer-reproduced: the reviewer replaced the `AnyAsync` body with `DbContext.Users.FindAsync([id], cancellationToken) is not null`, the two ChangeUserPasswordTests gave Failed: 2, and after the restore (`cmp` IDENTICAL) Passed: 2.
- **T3 c1** · met · reviewer-reproduced: `grep -n '\[RequireXRequestedWithHeader\]'` on UserController.cs prints exactly `111:	[RequireXRequestedWithHeader]`; over `git show 3b7e0d0:` it prints nothing (exit 1); the ClientController.cs control prints 156 and 186.
- **T3 c2, c3** · met · red step: in one run at startRef, `Logout_WithoutRequestedWithHeader_Returns400WithMessage` was red with `Expected ... BadRequest {value: 400}, but found ... NoContent {value: 204}` and `Logout_WithoutRequestedWithHeader_LeavesSessionValid` with `Expected ... OK {value: 200}, but found ... Unauthorized {value: 401}`.
- **T3 c4** · met · injected defect: `return NoContent();` changed to `return Ok();` at line 120 only; the test went red with "expected 204, got 200"; the revert was checked with `cmp`.
- **T3 c5** · met · injected defect: `[Authorize]` deleted at line 109 only; the test went red with "expected 401, got 400"; the revert was checked with `cmp`.
- **T3 c6, c7** · met · reviewer-reproduced: `dotnet build src/DM-Auth.sln`, and again with `--no-incremental`: 0 Warning(s), 0 Error(s); `dotnet test src/DM-Auth.sln --no-build` after the rebuild exited 0: Unit 408/408, Integration 321/321.
- **T4 c1, c3, c4, c5** · met · reviewer-reproduced: the reviewer ran all three npm scripts in the worktree; test: Test Files 19 passed (19), Tests 198 passed (198); lint: `✖ 8 problems (0 errors, 8 warnings)`, exit 0, against 8 before the edit; build: `✓ built in 218ms`, exit 0.
- **T4 c2** · met · red step: `npm --prefix …/src/DMAuth.Client run test -- src/api/authApi.test.ts` exited 1 with `AssertionError: expected "vi.fn()" to be called with arguments: [ Array(3) ]` against the pre-edit authApi.ts; the reviewer confirmed the swapped-in baseline is the startRef blob.
- **T5 c1** · met · reviewer-reproduced: `grep -n 'HasStarted'` prints `35:		catch (Exception ex) when (context.Response.HasStarted)`.
- **T5 c2, c3, c4** · met · red step: at startRef the escaping exception was InvalidOperationException at middleware line 53 (Validation), 70 (Domain) and 86 (other) (red-startRef.txt).
- **T5 c5, c6** · met · red step: at startRef the logged exception was `{<null>}` for the Validation and Domain cases.
- **T5 c7** · met · injected defect: the test fails with `ex,` deleted at middleware:40, the started-response LogError.
- **T5 c8** · met · injected defect: failed under 8a (message changed at :72) and 8b (PropertyName lowercased at :57).
- **T5 c9** · met · injected defect: failed with `message = ex.Message` replaced at :89.
- **T5 c10** · met · injected defect: failed with 500 changed to 502 at :100.
- **T5 c11, c12** · met · reviewer-reproduced: `dotnet build src/DM-Auth.sln`, incrementally and with `--no-incremental`: 0 Warning(s), 0 Error(s); `dotnet test src/DM-Auth.sln --no-build` after that build exited 0: Unit 408/408, Integration 330/330.

Every row lives in `.sir/sessions/20261217-1859-integration-readiness/reviews/T1.md` through `T5.md`.

**Coverage**, as mapped at Gate 2, amended where an amendment changed a contract, and checked at Gate 3: 18 of the 20 definition-of-done rows are met through their covering tasks; rows 6 and 20 (row :121 closed on the 8.16.0 source, and the five closed rows removed from `.sir/backlog.md`) are the orchestrator's and read `applied after approval`, because their evidence is the backlog edit this gate's approval triggers. The one contract operation, C1 O1 `POST /api/users/logout`, reads `called (pre-existing)` at `src/DMAuth.Client/src/api/authApi.ts:12`, as predicted. A call site shows something calls it, not that a user can reach it.

**Limits:** none — every verification command ran in the worktree.

**Human checks:** this session planned none (Gate 1 D9: 0), and none was added. Four checks from earlier sessions are still open in `.sir/backlog.md`. Each runs after a merge, from the main checkout at `main` on GitHub and on vm-shared, with its numbered steps written in its own row:

- **20261210-1908-azure-infra-bicep**: what remains of the runbook walkthrough after the next deploy re-runs both Run Commands, beginning "re-running the shared deployment exits 0 and `bootstrap-host` reports each step already installed".
- **20261214-1744-vm-deploy-cicd**: the GitHub and Azure setup in `docs/deployment.md` section 15, then the `CI/CD` run observations, beginning "`Sign in to Azure` gets an OIDC token for the `production` environment".
- **20261215-2015-ci-cd-migrations**: the first `CI/CD` push run on `main`, beginning "in job `Package the API`, `Restore the .NET local tools` and `Generate the migrations script` pass".
- **20261216-1651-user-self-service**: the first `CI/CD` push run on `main` after its merge, beginning "the `Compute the version` job logs `Version: 1.0.<N>+<sha7>`".

## 3. What ran

- **T1** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · ad24121
- **T2** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · 3b7e0d0 (dispatched twice: the first dispatch ended by raising E2, and the second resumed on amendments A1 and A2, not after a crash)
- **T3** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · f153f46
- **T4** · sir-frontend-engineer, then sir-reviewer · frontend · opus / opus · 1 review · 0 rounds · 0 redispatches · 9c2020a
- **T5** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · b86cdd2

Also dispatched: sir-architect (decomposition, opus), and sir-git for `init-session` and the five task commits (haiku).

**Amendments (2)**, both authorised by E2:

- **A1** · `manifest.json` · before: T2 owns Program.cs, SessionCookieEvents.cs, DeleteUserAccountTests.cs, SessionCookieEventsTests.cs · after: T2 also owns IUserRepository.cs, UserRepository.cs, `src/DMAuth.Application/Features/Users/Exists/*.cs`, UserExistsHandlerTests.cs and UserRepositoryTests.cs.
- **A2** · `manifest.json` · before: T2 had 8 criteria and the lookup's tracking behaviour was unspecified · after: T2 criterion 9, the lookup is a `UserExistsQuery` over `IUserRepository.ExistsByIdAsync` (`AnyAsync`), the two ChangeUserPasswordTests stamp-race tests pass, and `ExistsByIdAsync` is tested in UserRepositoryTests.

**Change surface:** `d0e5cf6..b86cdd2` (`git merge-base main fix/integration-readiness` to the branch tip), 5 commits, 25 files changed, 1284 insertions, 96 deletions; `git diff d0e5cf6..b86cdd2` gives the full diff. Under PR mode GitHub performs the merge after this gate, so no local merged tree exists to compare.

## 4. Advisory findings

Correctness risks: 2

- `src/DMAuth.Infrastructure/Security/RsaSigningKey.cs:30`: every request now signs through the one singleton `RSA` instance (also `TokenService.cs:31`, `SigningKeyProvider.cs:33`), where each scoped `TokenService` used to have its own; that one instance safely serves concurrent signings is unmeasured, and no criterion covers concurrency (T1 A1).
- `src/DMAuth.Web/Common/Middleware/ExceptionHandlingMiddleware.cs:35-46`: once the response has started, the single filtered catch logs `ValidationException` and `DomainException` at Error rather than Information or Warning, and the host then logs them a second time as unhandled (T5 A1).

Session conduct: 2

- T2, amendment A2: the name `UserExistsQuery` (`src/DMAuth.Application/Features/Users/Exists/UserExistsQuery.cs:12`), which this session's own amendment froze into T2 criterion 9, departs from the dotnet discipline's rule that a query is named `Get` + what it reads; 7 of the 8 query types under `src/DMAuth.Application/Features` follow it (T2 A2).
- T5: a disclosed deviation from the brief; after each injection was reverted, its test was not re-run green on its own. All 9 tests were re-run green together after the last revert, and each restore was checked with `cmp` (T5 A3).

Test and CI concerns: 3, in `reviews/T2.md`, `reviews/T3.md` and `reviews/T5.md`.

Cosmetics: 1, in `reviews/T1.md`.

## 5. Metrics

- **userInteractions** · 4: Gate 1, Gate 2, the E2 escalation, and this gate (the closeout question is part of it)
- **escalationsRaised** · 2: E1 (asked inside Gate 1) and E2 (raised by T2)
- **reviewRounds** · 0: the sum of section 3's rounds column
