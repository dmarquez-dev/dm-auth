sir-sdlc 1.0.62 — Gate 3 report — 20261222-1826-dev-server-sign-in

**Decisions needed:** none — you answered all 5 findings at this gate: two fixed and three dropped. The session's one escalation was resolved with no deferred action.

## 2. Acceptance criteria

43 criteria across 4 tasks, 43 met (`validate.mjs criteria` on `manifest.json`).

- **T1** · frontend · 10 criteria · 10 met
- **T2** · backend · 5 criteria · 5 met
- **T3** · backend · 18 criteria · 18 met
- **T4** · backend · 10 criteria · 10 met

Criteria resting on a demonstration: 26 criteria, in 22 rows. The letters are the defects T3's reviewer injected.

- **T1-1, 2, 4, 7** · met · red step: the new rows fail on the original source, as the implementer reported; the reviewer did not re-run the reds
- **T1-5** · met · reviewer-reproduced: with the slash check and the origin check both removed, both `evil` rows failed
- **T1-6** · met · reviewer-reproduced: with `client.ts:25` accepting any leading slash, the `/\example.org` row failed
- **T1-8** · met · red step for the changed expectation: `/connect/authorize` is now expected to be `true`, and the four named rejections are kept
- **T2-1** · met · red step: the start-state failure is quoted, `http%3A%2F%2Flocalhost...`
- **T2-2** · met · red step: the start-state failure is at index 0, with `http://localhost/...`
- **T2-3** · met · red step: the start-state failure is at index 41
- **T3-2, 4** · met · reviewer-reproduced: both fail with local-only behaviour (B)
- **T3-3** · met · reviewer-reproduced: both rows fail under a raw-prefix comparison (C)
- **T3-5** · met · reviewer-reproduced: both rows fail when the URL is sent as given (F)
- **T3-6** · met · reviewer-reproduced: all 7 fail under honour-all (A), rows 1-3 under host-only (D), rows 4-5 under raw prefix (C)
- **T3-7** · met · reviewer-reproduced: all 6 fail under honour-all (A), the last 5 with only the character check removed (E)
- **T3-8** · met · injected defect: the report's injection P fails it (not re-run by the reviewer)
- **T3-9** · met · reviewer-reproduced: the first test fails when sent as given (G), the second when `%` is encoded again (H)
- **T3-11** · met · reviewer-reproduced: all 14 rows fail with first-entry-only checking (I) and with the validation call removed (J)
- **T3-12** · met · reviewer-reproduced: the 11 non-blank rows fail when the value is added (K)
- **T3-13** · met · reviewer-reproduced: the null test fails without the null handling (L)
- **T3-14** · met · reviewer-reproduced: the test fails without `[FromServices]` (M)
- **T4-2** · met · reviewer-reproduced: with a trailing-slash entry and then an empty one, all four starts failed, `invalid entry at index 1`
- **T4-4** · met · reviewer-reproduced: 13 return URLs per app behaved as documented
- **T4-7** · met · reviewer-reproduced: the preflight for an entry listed as `https://app.example.com:443` got no CORS headers, as the new sentence says, and both controls got all three
- **T4-9** · met · reviewer-reproduced: both projects built with 0 warnings and 0 errors, and the preflight from `http://localhost:5173` got 204 with the three CORS headers

Amended:

- **T3-16** · met · amended, A1: the criterion asks for XML docs on every *public* type, member and parameter, as the convention it cites does

Every row: `reviews/T1.md`, `reviews/T2.md`, `reviews/T3.md`, `reviews/T4.md`.

**Coverage**, as mapped at Gate 2, amended where an amendment changed a contract, and checked at Gate 3: 20 of the 23 definition-of-done items are met by their tasks' criteria, and C1 O1 is `called (pre-existing)` from `LoginPage.tsx`. The exceptions:

- **DoD20** one sign-in from the sample returns to it · uncovered at Gate 2, a Gate 3 human check · met by human check H1
- **DoD21** the DM Fitness backlog row mentions the option · uncovered at Gate 2, the orchestrator's row · applied after approval
- **DoD22** the `VITE_API_BASE_URL` lesson is updated · uncovered at Gate 2, the orchestrator's row · applied after approval

**Limits:** none — every verification command ran in the worktree.

**Human checks.** Gate 1 listed one, H1. H2 was added because T4's reviewer asked for a browser return to a front end on another origin. You made both at `e49e6fb`, against the session worktree, and the servers started for them are stopped. The one later commit, `f8b5a66`, changes only the READMEs.

- **H1** One sign-in returns to the app · passed: signed out of DM Auth and of the sample, one sign-in from `http://localhost:5080` ended back there with your name and a **Sign out** button.
- **H2** A sign-in returns to a front end on another origin · passed: with `http://localhost:5173` listed, `/auth/login` on the sample ended on `http://localhost:5173/clients`.

The rest of what T4's reviewer asked to see was run at this gate in Chromium 147, against a throwaway app holding the README's CORS code: from a page on `http://localhost:4200`, the documented sign-out call answered 204 with credentials and 401 without.

To look again after the merge, one per terminal:

- `dotnet run --project C:/Users/dmarq/Development/Repos/dm-auth/src/DMAuth.Web --launch-profile https`
- `npm --prefix C:/Users/dmarq/Development/Repos/dm-auth/src/DMAuth.Client run dev -- --port 5173 --strictPort`
- `dotnet run --project C:/Users/dmarq/Development/Repos/dm-auth/samples/DMAuth.AspNetCore.Sample -- --DmAuth:AllowedReturnOrigins:0=http://localhost:5173`

Human checks still open in `.sir/backlog.md` from earlier sessions, each made from the main checkout at `main` as its row's steps say:

- 20261210-1908-azure-infra-bicep: the rest of the runbook walkthrough after a redeploy re-runs both Run Commands.
- 20261214-1744-vm-deploy-cicd: the GitHub and Azure setup in `docs/deployment.md` section 15 and its 21 observations.
- 20261215-2015-ci-cd-migrations: the first `CI/CD` push run's migrations script, the 7 migrations on vm-shared, and `setup.ps1`'s tool restore.
- 20261216-1651-user-self-service: the computed version in the first `CI/CD` push run, on `/api/version`, and in the deployed SPA.
- 20261218-2331-aspnetcore-auto-publish: what a re-run of `Publish DMAuth.AspNetCore` does, the first time one is re-run.

## 3. What ran

- **T1** · sir-frontend-engineer, then sir-reviewer · frontend · opus / opus · 1 review · 0 rounds · 0 redispatches · ddb4b21
- **T2** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · b4fba05
- **T3** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · 5e5c8be
- **T4** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 2 reviews · 1 round · 0 redispatches · e49e6fb, then f8b5a66

Revision round 1 of T4 is the fix you chose at this gate.

Dispatches in `log.md`: sir-architect 1 (opus), implementers 5 (opus), sir-reviewer 5 (opus), sir-git 6 (haiku: init-session and five task commits).

Amendments: 1, authorised by E1.

- **A1** · `manifest.json` · before: T3 criterion 16 asked for an XML doc comment on every type and member · after: on every public type, member and parameter

Change surface: `5ca6e04..f8b5a66` (`git merge-base main feat/dev-server-sign-in` to the branch tip), 5 commits, 18 files changed, 1096 insertions, 51 deletions. The full diff is `git diff 5ca6e04..f8b5a66`. Under PR mode GitHub performs the merge after this gate, so there is no local merged tree to compare with the branch tip.

Merging deploys the API and the client, and publishes DMAuth.AspNetCore 0.4.0 to nuget.org, where a version can be unlisted but never deleted. nuget.org lists 0.1.0, 0.2.0 and 0.3.0 today.

## 4. Advisory findings

Correctness risks: 4, two fixed in `f8b5a66` and two dropped by you at this gate. Lines are at `e49e6fb`.

- `src/DMAuth.AspNetCore/README.md:135` and `README.md:507` (T4 A1), **fixed**: "subdomains of one domain" count as the same site, which is false under a shared hosting domain. Two apps on `azurewebsites.net` are unrelated sites, because that domain is on the Public Suffix List (checked at this gate), so script calls between them carry no session cookie.
- `src/DMAuth.AspNetCore/README.md:110` and `README.md:482` (T4 A2), **fixed**: the package accepts an entry with an explicit default port, such as `http://localhost:80`, but the CORS example does not match it, so sign-in returns and script calls are blocked.
- `src/DMAuth.AspNetCore/Internal/DmAuthAllowedReturnOrigins.cs:43` (T3 A2), dropped: an entry with an empty port, `http://localhost:`, passes startup and is read as `http://localhost`. It opens no redirect hole.
- `src/DMAuth.AspNetCore/Internal/DmAuthOptionsValidator.cs:64` (T3 A1), dropped: a non-ASCII `SignInFailureRedirectUri` passes startup and is sent unchanged, which Kestrel would answer with 500. It predates this session, and you dropped the same finding at the last session's Gate 3.

Session conduct: 1, dropped by you at this gate

- T4 (A3): its implementer ran three read-only git commands against its role's rule, and said so. Nothing was changed by them.

Test and CI concerns: 1, in `reviews/T1.md`.

## 5. Metrics

- **userInteractions** · 4: Gate 1, Gate 2, the question on E1, and this Gate 3 with the closeout question inside it
- **escalationsRaised** · 1: E1, asked and answered during implementation
- **reviewRounds** · 1: the fix of T4 at this gate
