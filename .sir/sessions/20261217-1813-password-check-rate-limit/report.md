sir-sdlc 1.0.62 — Gate 3 report — Small

**Decisions needed:** none open — escalation E1 was answered at this gate with no deferred action.

- **D1** (E1), answered: C5(b) expected 401, 401, then 429 from `POST /api/users/me/delete`, but that endpoint answers a wrong current password with 400 (`DeleteUserAccountHandler.cs:63`, pinned by `DeleteUserAccountTests.cs:143`). Options presented: amend C5(b) to 400, 400, then 429 with Retry-After (recommended); amend C5(b) to name no status; make delete answer 401. Chosen: amend C5(b) to 400, 400, then 429 with Retry-After, recorded as amendment A1, with no code change.

This is the second render of this report: the first presented D1 open and C5 as "not met as written, on (b) only: (b) says "the same" as (a), which is 401, 401, 429, but the test asserts 400, 400, 429, the only status the endpoint gives (D1)." in the reviewer's words; A1 supersedes that verdict, and every other row is unchanged.

## 2. Acceptance criteria

- **C1** · met: `RateLimitingSettings.PasswordCheck` added with the per-account documentation and a reworded class summary; appsettings.json carries `PasswordCheck` 10/900; `settings.PasswordCheck` is in the at-least-1 check at Program.cs:122; IntegrationTestFactory sets `RateLimiting:PasswordCheck:PermitLimit` to 1000000, sixth in the block.
- **C2** · met: `PasswordCheck = "password-check"` and `AddUserFixedWindowPolicy` in the layout of `AddIpFixedWindowPolicy`, QueueLimit 0, partitioned by `FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown-user"` (RateLimiterOptionsExtensions.cs:186-188, with the constant documented); Program.cs chains it from `rateLimitingSettings.PasswordCheck`; `RejectWithRetryAfter` untouched.
- **C3** · met: `UseRateLimiter` is called only at Program.cs:287, between `UseAuthorization` (:286) and `MapControllers` (:288); the comment at :133 names the per-account policy and why the limiter runs after authentication.
- **C4** · met: the attribute is at UserController.cs:178 and :211, no other attribute line changed, and `grep -c EnableRateLimiting src/DMAuth.Web/Users/UserController.cs` prints 4.
- **C5** · met · amended (A1: (b) now reads "400, 400, then 429 with a Retry-After header" in place of "the same"): the test asserts 400, 400, 429 with Retry-After, the reviewer's own evidence for (b). The rest holds: four three-segment names, each host built through `RateLimitingTestHost.Create` with 2/3600, register 201 and login 200 asserted in `CreateSignedInClientAsync`; (a), (c) and (d) match their text.
- **C5 demonstrations** · injected defect (a): the attribute at UserController.cs:178 removed turned test (a) red, 429 expected, 401 found. Reviewer-reproduced (b), (c), (d): in a scratch copy the attribute at :211 removed and the `GetUserPartitionKey` body replaced with the constant failed exactly those three tests, (b) and (c) with 400 where 429 was expected and (d) with 429 where "not 429" was expected; the other 6 tests in the class passed.
- **C6** · met: the defaults test asserts PasswordCheck 10/900, the theory gains the two `RateLimiting:PasswordCheck:*` rows, and the one-million test asserts `PasswordCheck.PermitLimit` 1000000.
- **C7** · met: a scratch script over `git diff 3862f58` found 0 of 139 added `///` lines that are neither a bare tag line nor two tabs plus text, and no single-letter lambda parameter.
- **C8** · met · reviewer-reproduced: `dotnet build src/DM-Auth.sln` 0 warnings, 0 errors; `dotnet test src/DM-Auth.sln --no-build` Unit 406/406 and Integration 311/311 passed, with no flake, on a copy of the tree; `git diff --name-only 3862f58` lists exactly the nine handed files.
- **C9** · applied after approval: backlog row 131 is deleted in this gate's backlog edit.

**Human checks:** none for this session; the 429s are shown by integration tests, as Gate 1 listed. Four human checks are still open in `.sir/backlog.md`, all post-merge or post-deploy observations whose numbered steps are in their rows; tell me if you have performed any and its row goes in this gate's backlog edit:

- 20261210-1908-azure-infra-bicep: the remainder of the runbook walkthrough on vm-shared after a redeploy that re-runs both Run Commands.
- 20261214-1744-vm-deploy-cicd: the GitHub and Azure setup of `docs/deployment.md` section 15 and the 21 observations of the first `CI/CD` runs and the ruleset.
- 20261215-2015-ci-cd-migrations: the first `CI/CD` push run's migrations script and its application on vm-shared, and the `setup.ps1` tool restore.
- 20261216-1651-user-self-service: the `Compute the version` job's version matching `/api/version` and the deployed SPA.

## 3. What ran

- **T1** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · not yet committed

Amendments: 1. A1 changed C5 (b) from "the same for POST /api/users/me/delete" to "three wrong-current-password requests to POST /api/users/me/delete answer 400, 400, then 429 with a Retry-After header", authorised by E1 at this gate.

Change surface: nothing is committed yet; the working tree against `HEAD` on `fix/password-check-rate-limit` (cut from `3862f58`) is the whole change. `git diff --stat HEAD -- <the nine handed files>`: 9 files changed, 373 insertions, 19 deletions; `git status --short -- <the same files>` shows all nine modified and no new file. The full diff is `git diff HEAD -- <the same files>`. Under PR mode the pull request merges on GitHub after this gate, so there is no local merged-tree comparison.

## 4. Advisory findings

- cosmetics: 1
  - `tests/DMAuth.Tests.Integration/RateLimiting/EndpointRateLimitingTests.cs:34-35`: the new `NewPassword` constant runs straight into the first `[Fact]` with no blank line between them.
