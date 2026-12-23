sir-sdlc 1.0.62 — Gate 3 report — Small

**Decisions needed:** none blocking — Gate 3 asks a disposition on 1 finding in section 4.

## 2. Acceptance criteria

- **C1** · met: `/login` and `/register` each draw exactly three dotted request lines at rest and no other line, and the art still reads "DM" and "Auth" under the name "DM Auth" (`PublicLayout.test.tsx:34`).
- **C2** · met · injected defect: once the sign-in is accepted, three solid lines draw over the dotted ones in a stagger, while the page is still `/login` and the button is disabled and reads "Signing in…" (`LoginPage.test.tsx:294`). The test fails when the lines never fill and when two delays are swapped.
- **C3** · met · injected defect, reviewer-reproduced: the page leaves once, when 1000 ms have passed and the session has loaded, and not at 999 ms. The tests fail with a hold of 999 or 1001 ms, with no wait for the session, and with the session load moved after the hold. The reviewer's own defect, a hold that starts only after the session has loaded, fails 2 tests.
- **C4** · met · injected defect: the hold covers both ways out, the app's own pages and an app's authorization request on the API. Every existing return-address case kept its expectations.
- **C5** · met · injected defect, reviewer-reproduced: with reduced motion the page leaves as soon as the session has loaded. The test fails when the preference is ignored and, in the reviewer's own defect, when it is read too early.
- **C6** · met · injected defect: a 401 and any other error fill no line and show their message at once, and a retry that succeeds fills the lines and leaves (`LoginPage.test.tsx:426`).
- **C7** · met · injected defect, reviewer-reproduced: when the sign-in page goes away during the hold, nothing navigates later and `/register` shows only dotted lines (`LoginPage.test.tsx:452`, `:470`).
- **C8** · met · injected defect: when the browser restores the page from its cache, the lines are dotted, the pending leave is dropped and the button reads "Sign in" (`LoginPage.test.tsx:487` to `:541`). The restore is simulated in these tests; see Human checks.
- **C9** · met · injected defect: the full run collects the new tests, and C2, C3 and C5 to C8 each have at least one injected defect that a test catches.
- **C10** · met · reviewer-reproduced: 370 tests pass in 24 files (348 before the change), lint reports 0 errors and the same 8 warnings as before, and the build passes. The implementer's first build failed because this machine's `node_modules` lacked the two font packages the lockfile lists; it passed after `npm ci --legacy-peer-deps`.
- **C11** · met: the full Playwright suite passes, 18 of 18, run by the orchestrator. The stack ran on ports 5183 and 7269 because a DM Fitness session held 5173 and 7259, and the test browser mapped `localhost:5173`, the consent tests' fixed redirect address, to 5183. Two earlier runs on this stack did not fully pass: in one, 2 consent tests found nothing listening on 5173; in the other, 8 sign-up and sign-in tests failed within a minute of the previous run, most likely on the limit of 10 per minute. The passing run came after the wait, with no change to the code.

**Human checks.** 1 for this session, as Gate 1 listed.

- **H1**: watch the lines on the sign-in page. The stack is already running, started and tested by this session. The servers keep running until you answer; the session stops them after the gate.
  1. Open `http://localhost:5183/register` in a private window, so its cookies stay apart from any other local app. The lines should be dotted.
  2. Create an account. You land on the sign-in page, and the lines are still dotted.
  3. Sign in with a wrong password. Pass: the lines stay dotted and the error appears at once.
  4. Sign in with the right password. Pass: the three lines fill from left to right, slightly staggered from top to bottom, and the dashboard opens after about 1 second.
  - Fail: the lines fill on a wrong password, do not fill on the right one, or the page leaves before they are drawn or stays after they are.

After the merge, the same check runs from the main checkout with `dotnet run --project src/DMAuth.Web --launch-profile https` and `npm --prefix src/DMAuth.Client run dev`, at `http://localhost:5173`.

The reviewer also suggested pressing Back after signing in from an app's request. This session tried it in Chromium: the sign-in page came back with dotted lines and a working button. The browser reloaded the page and did not restore it from its cache, so a real cache restore has not been seen. It is not asked of you, because whether a browser uses its cache there cannot be controlled by hand.

Still open in `.sir/backlog.md`, each made from the main checkout at `main` by the steps its own row gives:

- 20261210-1908-azure-infra-bicep: the rest of the runbook walkthrough after a redeploy re-runs both Run Commands.
- 20261214-1744-vm-deploy-cicd: the GitHub and Azure setup in `docs/deployment.md` section 15 and the 21 observations of the `CI/CD` workflow, the ruleset and vm-shared.
- 20261215-2015-ci-cd-migrations: the migrations steps of the first `CI/CD` push run after its merge, the `__EFMigrationsHistory` listing on vm-shared, and `setup.ps1`'s tool-restore banner.
- 20261216-1651-user-self-service: the computed version in the `CI/CD` run, `GET /api/version`, and the version in the deployed SPA.
- 20261218-2331-aspnetcore-auto-publish: the first re-run of a `Publish DMAuth.AspNetCore` run.

## 3. What ran

- **T1** · sir-frontend-engineer, then sir-reviewer · frontend · opus / opus · 1 review · 0 rounds · uncommitted
- Change surface, against `HEAD` (fbd489c): 486 insertions and 19 deletions in all. `git diff --stat HEAD -- src/DMAuth.Client/src/components/PublicLayout.tsx src/DMAuth.Client/src/components/PublicLayout.test.tsx src/DMAuth.Client/src/pages/LoginPage.tsx src/DMAuth.Client/src/pages/LoginPage.test.tsx` reports 420 insertions and 19 deletions in 4 files, 385 of the changed lines in `LoginPage.test.tsx`. The other 66 lines are one new file the diff cannot show, `src/DMAuth.Client/src/components/useSignInConnection.ts`, to be read directly. The full diff is `git diff HEAD --` over the same paths.
- Behaviour beyond the request: someone who leaves for the create account page while the sign-in request is still pending is no longer pulled to the dashboard when it succeeds. Before this change they were.
- Backlog, on approval: the row 20261223-2006-client-failure-feedback "fill the connection lines beside the sign-in form" is removed.
- Nothing is committed yet: the one commit comes after approval, on `feat/sign-in-line-fill`. Under PR mode GitHub performs the merge, so there is no local merged-tree comparison.

## 4. Advisory findings

- correctness risks: 1
  - `src/DMAuth.Client/src/components/useSignInConnection.ts:44`: the pending leave is dropped when the sign-in page goes away, not at the moment "Create one" is pressed. The create account page loads on demand, so if someone presses the link during the 1-second hold and that page loads slowly, the dashboard can still open instead. The reviewer read this from the code and did not reproduce it. That person is already signed in, so they land where their sign-in was taking them.
