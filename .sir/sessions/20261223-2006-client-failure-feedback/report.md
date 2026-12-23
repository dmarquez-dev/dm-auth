sir-sdlc 1.0.62 — Gate 3 report — 20261223-2006-client-failure-feedback

**Decisions needed:** none blocking — Gate 3 asks a disposition on 3 findings in section 4.

## 2. Acceptance criteria

- **T1** · frontend · 13 criteria · 13 met
- **T2** · frontend · 17 criteria · 17 met
- **T3** · frontend · 6 criteria · 6 met

Criteria that rest on a demonstration:

- **T1 1** · met · red step: a 401 from `PUT /api/users/me` redirects with the encoded path and query, for `put` and `PUT`
- **T1 2** · met · red step: an exempt URL with no method redirects
- **T1 3** · met · injected defect: `GET /api/users/me` does not redirect; deleting the exemption turned both cases red
- **T1 4** · met · injected defect: `POST change-password` does not redirect; deleting the exemption turned the test red
- **T1 5** · met · red step: a non-401 sign-out failure shows the alert, for an HTTP 500 and a network error
- **T1 6** · met · injected defect, reviewer-reproduced: cache kept and location unchanged after a failure; clearing the cache before the await turned the test red, and the reviewer's own redirect before the await failed only this test
- **T1 7** · met · red step: no unhandled rejection; the report shows 6 at startRef
- **T1 8** · met · red step, injected defect: the alert goes when the new attempt starts; moving the reset to after the await turned the test red
- **T1 9** · met · red step: a successful second attempt clears the cache and goes to `/login`
- **T1 10** · met · red step: a 401 on sign-out takes the success path, through the real interceptor
- **T2 1, 2, 3, 6, 8, 11** · met · reviewer-reproduced: the reviewer put the startRef page under the final test file and got `14 failed | 27 passed (41)`; these cover "Copied!" only after the write, the alert for a rejected write and for a missing clipboard, the dialog's role and name, the Tab cycle, and Escape with no secret
- **T2 2, 6** · met · injected defect, as well as the above: injections fail the other three assertions of criterion 2, and deleting each aria attribute fails its own assertion of criterion 6
- **T2 4** · met · injected defect: never clearing the alert fails only this test
- **T2 5** · met · injected defect: leaving the copied state untouched on failure fails only this test
- **T2 7** · met · injected defect: focusing Done on open fails both the focus test and the Enter test
- **T2 9** · met · injected defect: wrapping only from the first button fails only this test
- **T2 10** · met · injected defect: removing the overlay handler, and removing the tabIndex, each fail the test
- **T2 12** · met · injected defect: letting Escape always close the dialog fails only this test
- **T3 1** · met · red step, injected defect: the consent alert shows after one failed request; red on the untouched page, and failing with 4 calls when background retries were injected

Every criterion's row: `reviews/T1.md`, `reviews/T2.md`, `reviews/T3.md`.

**Coverage**, as mapped at Gate 2 and checked at Gate 3: 10 of the 14 definition-of-done items were covered by a task and are met. No contract operations were declared. The other four were uncovered at Gate 2:

- **Item 11, only client files change** · the orchestrator's (D2) · met: `git diff --name-only 5a667b7..fix/client-failure-feedback` lists 10 files, all under `src/DMAuth.Client/`
- **Item 12, Playwright auth and clients specs** · the orchestrator's (D3) · met: `11 passed (9.7s)` in the session worktree at 8d0bb10, against a local API; no migration was pending
- **Item 13** · a human check (Gate 1 D10) · decided by human check H1
- **Item 14** · a human check (Gate 1 D10) · decided by human check H2

**Limits:** one verification command did not run in the worktree.

- `dotnet build src/DM-Auth.sln --no-restore`: `error NETSDK1004: Assets file '...\project.assets.json' not found. Run a NuGet package restore to generate this file.`

**Human checks.** Two, as Gate 1 listed. H2 gains one added step, step 7, because T2's reviewer noted that nothing had checked the wrapping.

These use your real local database: `DMAuth` on `localhost\Dev`. H2 registers a client there, which you can delete afterwards.

Start both servers, each in its own terminal. I ran both commands for the Playwright check, and have stopped them since.

1. API: `dotnet run --project C:/Users/dmarq/Development/Repos/dm-auth/src/DMAuth.Web --launch-profile https`
2. Web client, from the session worktree: `npm --prefix C:/Users/dmarq/Development/Repos/dm-auth/.claude-worktrees/20261223-2006-client-failure-feedback/src/DMAuth.Client run dev -- --port 5173 --strictPort`

**H2, the Client registered dialog** (do this one first, since H1 stops the API):

1. Open `http://localhost:5173/login` and sign in. The end-to-end test account works: `e2e-shared@dmauth.test`, password `E2ePass1!`.
2. Go to `http://localhost:5173/clients/new`, enter a name, choose **Confidential**, enter the redirect URI `http://localhost:9999/cb`, and press **Register client**.
3. Press Tab, then Shift+Tab, several times each. Pass: focus stays on the two Copy buttons and Done. Fail: it reaches the page behind or the browser's own controls.
4. Press Escape. Pass: the dialog and the secret stay. Fail: the dialog closes.
5. Click the secret once. Pass: all of it is highlighted.
6. Press each Copy button and paste somewhere else. Pass: each paste is the matching value, and the button reads "Copied!".
7. Make the window narrow. Pass: the ID and the secret wrap and no character is cut off.

**H1, signing out with the API stopped:**

1. Press Done, and stay signed in on any page.
2. Stop the API with Ctrl+C in its terminal.
3. Press **Sign out**. Pass: "Could not sign you out. Try again." appears under the navigation and the page stays where it is. Fail: nothing appears, or you go to the sign-in page.

**Stop the web client with Ctrl+C before you answer the approval.** The worktree is removed when this session closes, and a running server holds the folder. After the merge, the same checks run from the main checkout with `npm --prefix C:/Users/dmarq/Development/Repos/dm-auth/src/DMAuth.Client run dev -- --port 5173 --strictPort`.

**Still open from earlier sessions.** Five rows in `.sir/backlog.md`, each holding its full steps and pass conditions. All are made from the main checkout at `main`, on GitHub or on the deployed site, and none needs this session's worktree. Tell me if you have made any, and I will remove the row.

- **20261210-1908-azure-infra-bicep**: what remains of the deployment runbook walkthrough, 6 checks on vm-shared
- **20261214-1744-vm-deploy-cicd**: the GitHub and Azure setup in `docs/deployment.md` section 15, then 21 observations of the `CI/CD` workflow, the VM and the ruleset
- **20261215-2015-ci-cd-migrations**: the migrations step in a `CI/CD` push run, the migration history on vm-shared, and a local `eng/dev/setup.ps1` run
- **20261216-1651-user-self-service**: the same version value in the `CI/CD` run, at `/api/version` and in the page footer
- **20261218-2331-aspnetcore-auto-publish**: the first re-run of a `Publish DMAuth.AspNetCore` run

## 3. What ran

- **T1** · sir-frontend-engineer, then sir-reviewer · frontend · opus / opus · 1 review · 0 rounds · 0 redispatches · 914598a
- **T2** · sir-frontend-engineer, then sir-reviewer · frontend · opus / opus · 1 review · 0 rounds · 0 redispatches · e48743d
- **T3** · sir-frontend-engineer, then sir-reviewer · frontend · opus / opus · 1 review · 0 rounds · 0 redispatches · 8d0bb10

**Change surface:** `5a667b7..8d0bb10`, 3 commits, 10 files changed, 539 insertions, 38 deletions. `git diff 5a667b7..8d0bb10` shows it in full.

GitHub performs the merge after this gate closes, so there is no merged tree to compare here. Everything above was checked at the branch tip.

## 4. Advisory findings

**contract gaps: 1**

- `.sir/disciplines/react.md:43`: the rule still says to keep 401 handling in the interceptor only. The exception this session made in `logout` is not recorded there, so a later session could read the code as a violation (T1).

**correctness risks: 2**

- `src/DMAuth.Client/src/components/AppLayout.tsx:56`: the sign-out alert stays up when the user moves to another page, until a new attempt or a reload (T1).
- `src/DMAuth.Client/src/pages/ClientCreatePage.tsx:66`: if a copy fails while the alert is already showing, nothing changes on screen, so a screen reader is unlikely to announce it again. Read from the code, not observed (T2).

**test and CI concerns: 2**, in `reviews/T2.md`.

## 5. Metrics

- `userInteractions`: 3, this gate and its push question included
- `escalationsRaised`: 0
- `reviewRounds`: 0
