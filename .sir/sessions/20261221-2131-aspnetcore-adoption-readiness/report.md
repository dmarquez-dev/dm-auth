sir-sdlc 1.0.62 — Gate 3 report — 20261221-2131-aspnetcore-adoption-readiness

**Decisions needed:** none — you answered all 13 at this gate: seven fixed (one of them E3, the sign-out gap) and six dropped.

## 2. Acceptance criteria

74 criteria across 3 tasks, 74 met (`validate.mjs criteria` on `manifest.json`).

- **T1** · backend · 50 criteria · 50 met
- **T2** · backend · 10 criteria · 10 met
- **T3** · backend · 14 criteria · 14 met

Criteria resting on a demonstration: 33 criteria, all T1's, in 18 rows. R1, R3 and R4 are defects the reviewer put into a scratch copy of the fixed code. START and INJ are the first review's: the tests run against the startRef package source, and the defect the criterion names; the fixes did not touch what those rest on.

- **T1-50** · met · amended, A2: added at this gate for the sign-out fix · reviewer-reproduced: R1, the `EndReuse` call removed, both cases answered 200. The test stops there, so its "one grant" half was not printed
- **T1-1, 2, 4, 5, 12, 13, 14, 15, 17, 21, 49** · met · reviewer-reproduced: R4 (never shared, and unavailable returned as refused), 17 of 99 red
- **T1-3, 6, 7, 18** · met · reviewer-reproduced: R3 (the window never ends, refused outcomes are held, 401 and malformed bodies are misclassified, the token is logged), 10 of 35 red
- **T1-16** · met · reviewer-reproduced: R3 and R4, both cases 302 instead of 503
- **T1-9, 10, 11** · met · reviewer-reproduced: START, 0 grants instead of 1 (9 and 10), `expires_at` is null (11)
- **T1-20** · met · reviewer-reproduced: INJ (400 dropped from refused), 503 instead of 401
- **T1-22** · met · reviewer-reproduced: INJ, 302 instead of 401
- **T1-23** · met · reviewer-reproduced: INJ, 302 instead of 403
- **T1-24** · met · reviewer-reproduced: INJ, 401 instead of 302
- **T1-26** · met · reviewer-reproduced: INJ, the callback sets the default name and not `Test.Session`
- **T1-27** · met · reviewer-reproduced: INJ, red through the cookie builder's `ArgumentException`
- **T1-29** · met · reviewer-reproduced: INJ, 4 of 4 cases red
- **T1-30** · met · reviewer-reproduced: each cookie injected alone and each turned the test red
- **T1-31** · met · reviewer-reproduced: INJ, `SameAsRequest` instead of `Always`
- **T1-32** · met · reviewer-reproduced: INJ, 500 instead of 302
- **T1-33** · met · reviewer-reproduced: INJ, 500 instead of 302
- **T1-34** · met · reviewer-reproduced: INJ, 302; the test passes at startRef and after with its 500 assertion
- **T1-35** · met · reviewer-reproduced: INJ, 4 of 4 cases red

Every row: `reviews/T1.md`, `reviews/T2.md`, `reviews/T3.md`.

**Coverage**, as mapped at Gate 2, amended where an amendment changed a contract, and checked at Gate 3: definition-of-done items 1 to 56 and 59 are met by their tasks' criteria. C1 O1-O4 are `called` from `DmAuthServiceCollectionExtensions.cs`, each as predicted, and C1 O5-O10 are rules, `applied` in the package source. The exceptions:

- **C1 O9** Shared refresh · amended by A1, which adds that a sign-out ends the reuse · applied at `Internal/DmAuthCookieEvents.cs:89` and `Internal/DmAuthSignOut.cs:56`
- **DoD57** the sample stays signed in past access-token expiry · uncovered at Gate 2, a Gate 3 human check (Gate 2 D3) · met by human check H1
- **DoD58** the backlog edits · uncovered at Gate 2, the orchestrator's row (Gate 2 D4) · applied after approval: the concurrent-refresh and license rows are removed and the DM Fitness adoption row is reworded to name 0.3.0

**Limits:** none — every verification command ran in the worktree.

**Human checks.** Gate 1 listed one, H1. H2 was added because T3's reviewer asked for the README's rendering to be looked at. Both are made, and the servers started for them are stopped.

- **H1** The session survives access-token expiry · passed twice, at `404c7e4` and again at `30fcde7` after the shared refresh changed, the second time with a sign-out at the end. The only later commit changes the READMEs.
- **H2** The README renders · passed at `404c7e4`. The later README changes are sentences, one table cell and two links to the Session Refresh heading you had already seen work; nobody has looked at those lines rendered.

To look again after the merge, from any folder: `dotnet run --project C:/Users/dmarq/Development/Repos/dm-auth/src/DMAuth.Web --launch-profile https -- --Jwt:AccessTokenExpiryMinutes=1`, `VITE_API_BASE_URL=https://localhost:7259 npm --prefix C:/Users/dmarq/Development/Repos/dm-auth/src/DMAuth.Client run dev -- --port 5173 --strictPort` (Git Bash) and `dotnet run --project C:/Users/dmarq/Development/Repos/dm-auth/samples/DMAuth.AspNetCore.Sample`.

Human checks still open in `.sir/backlog.md` from earlier sessions, each made from the main checkout at `main` as its row's steps say:

- 20261210-1908-azure-infra-bicep: the rest of the runbook walkthrough after a redeploy re-runs both Run Commands.
- 20261214-1744-vm-deploy-cicd: the GitHub and Azure setup in `docs/deployment.md` section 15 and its 21 observations.
- 20261215-2015-ci-cd-migrations: the first `CI/CD` push run's migrations script, the 7 migrations on vm-shared, and `setup.ps1`'s tool restore.
- 20261216-1651-user-self-service: the computed version in the first `CI/CD` push run, on `/api/version`, and in the deployed SPA.
- 20261218-2331-aspnetcore-auto-publish: what a re-run of `Publish DMAuth.AspNetCore` does, the first time one is re-run.

## 3. What ran

- **T1** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 2 reviews · 1 round · 0 redispatches · d407a48, then 30fcde7
- **T2** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · 404c7e4
- **T3** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 3 reviews · 2 rounds · 0 redispatches · 386f3f2, then 603303e and 03328f4

All three rounds are fixes you chose at this gate. Dispatches in `log.md`: sir-architect 1 (opus), implementers 6 (opus), sir-reviewer 6 (opus), sir-git 7 (haiku: init-session and six task commits).

T2's build, test and package evidence predated the fixes, so it was taken again. On the code of `30fcde7`, the last commit to change code: 0 warnings and 0 errors, 408 unit and 429 integration tests passed. At the branch tip, `DMAuth.AspNetCore.0.3.0.nupkg` packs without a warning and carries the MIT expression and the corrected README. 0.3.0 is still not on nuget.org.

Amendments: 2, both authorised by E3.

- **A1** · `contracts/C1-package-settings-and-refresh.md` · before: O9 reused a refreshed outcome for 30 seconds with no exception for a sign-out · after: a sign-out drops every held outcome that saved the refresh token it revokes
- **A2** · `manifest.json` · before: T1 had 49 criteria, none about an old cookie after a sign-out · after: criterion 50 covers it

Change surface: `ec9216a..03328f4` (`git merge-base main feat/aspnetcore-adoption-readiness` to the branch tip), 6 commits, 41 files changed, 2515 insertions, 135 deletions. The full diff is `git diff ec9216a..03328f4`. Under PR mode GitHub performs the merge after this gate, so there is no local merged tree to compare with the branch tip.

## 4. Advisory findings

Package paths are under `src/DMAuth.AspNetCore/`.

Correctness risks: 6, all dropped by you at this gate

- `Internal/DmAuthSharedRefresh.cs:102` (T1 A7): a sign-out during an outage can miss a refresh that succeeds beside it, in the short gap between the sign-out's own failed refresh and the sign-out. C1 O9 says an old cookie gets no session after a sign-out, which does not hold in this case.
- `Internal/DmAuthSharedRefresh.cs:102` (T1 A8): with access tokens that live under 30 seconds, a sign-out drops only the latest of two refreshes. DM Auth's shortest is one minute.
- `Internal/DmAuthCookieEvents.cs:203` (T1 A9): an empty `refresh_token` in an answer leaves a sign-out nothing to revoke or drop. DM Auth never sends one.
- `DmAuthServiceCollectionExtensions.cs:135` (T1 A4): OpenID Connect operations are forwarded to the cookie scheme while a refresh is unavailable.
- `Internal/DmAuthOptionsValidator.cs:86` (T1 A5): a non-ASCII `SignInFailureRedirectUri` passes startup.
- `Internal/DmAuthCookieEvents.cs:224` (T1 A6): a reused refresh's `expires_at` can run up to 30 seconds late.

Test and CI concerns: 1, in `reviews/T1.md`.

Cosmetics: 2, in `reviews/T2.md`; both are the backlog rows DoD58 edits.

## 5. Metrics

- **userInteractions** · 3: Gate 1, Gate 2 and this Gate 3, the closeout question inside it
- **escalationsRaised** · 3: E1 and E2, asked and answered at Gate 1, and E3, this gate's own offer to fix the sign-out gap and not a stop the session hit
- **reviewRounds** · 3: one for T1 and two for T3
