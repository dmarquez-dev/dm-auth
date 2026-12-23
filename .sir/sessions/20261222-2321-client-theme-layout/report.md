sir-sdlc 1.0.62 — Gate 3 report — 20261222-2321-client-theme-layout

**Decisions needed:** none — all six escalations are resolved with no deferred action, and every finding Gate 3 asks about already has your answer in section 4.

## 2. Acceptance criteria

168 criteria across 7 tasks, 168 met (`validate.mjs criteria` on `manifest.json`).

- **T1** · frontend · 10 criteria · 10 met
- **T2** · frontend · 30 criteria · 30 met
- **T3** · frontend · 15 criteria · 15 met
- **T4** · frontend · 18 criteria · 18 met
- **T5** · frontend · 44 criteria · 44 met
- **T6** · frontend · 29 criteria · 29 met
- **T7** · test · 22 criteria · 22 met

Criteria resting on a demonstration: 92 criteria, in 23 rows.

- **T1-5** · met · injected defect: a scratch build with a raised `assetsInlineLimit` made the same grep match
- **T1-6** · met · injected defect: a scratch build without `--color-*: initial;` gave an indigo count of 1
- **T1-8** · met · reviewer-reproduced: 200 with index.html on the config as written, 502 when the base key `/connect` is put back in memory
- **T2-2, 4, 5, 6, 7, 8, 13, 15, 16, 17, 18, 19** · met · red step and injected defect: each names its test and the line injected; the reviewer read the injections and did not repeat them
- **T2-25, 26** · met · reviewer-reproduced: removing the navigation, the modifier guard, the selection guard or the double-open guard, or adding a tab stop to the row, fails its own test
- **T2-29** · met · reviewer-reproduced: the default flipped, the prop removed, the texts swapped and the image role replaced each fail a test
- **T3-1, 2, 3, 4, 6, 7** · met · reviewer-reproduced: each defect was injected in memory at one site and turned its test red
- **T4-1, 2, 4, 5, 8** · met · red step and injected defect: in `ClientDetailPage.tsx` and `ClientCreatePage.tsx`
- **T4-3, 6, 7** · met · red step: the failures recorded before the change
- **T5-1 to 3, 5 to 20** · met · injected defect: the implementer's, each site unique and read back as reverted
- **T5-4** · met · red step: the empty state of each side
- **T5-21 to 30** · met · reviewer-reproduced: line ends, circle, delays, hover, focus, stacking, phone width and reduced motion, all measured again in round 2
- **T5-36, 40, 41, 42** · met · reviewer-reproduced: a wrong link id, the hidden error, no cancel, focus not returned and focus always taken each fail only their own test
- **T5-37, 38, 39** · met · reviewer-reproduced: card presses, line widths, and lift with and without reduced motion, measured again
- **T5-43, 44** · met · reviewer-reproduced: presses inside and outside the circle's edge, its growth and shadow, and 128 still-pointer points with no flicker
- **T6-1, 3 to 8, 12 to 15** · met · injected defect: the implementer's run, whose output the reviewer read
- **T6-2** · met · red step: exact text
- **T6-9, 10, 11** · met · reviewer-reproduced: a real restore from the back/forward cache
- **T6-24** · met · injected defect: `ConsentPage.tsx:67`
- **T7-1** · met · reviewer-reproduced: the new locator matches 1 element, the old one 3
- **T7-12, 13** · met · reviewer-reproduced: lowest contrast ratio 6.73 with the control flagged at 2.997; 0 wrong outlines, and removing the outline is detected
- **T7-20** · met · reviewer-reproduced: 0 policy violations on all three pages; a build without the `main.tsx` line brings one back on `/login`
- **T7-21** · met · reviewer-reproduced: Allow passed 10 of 10; with the wrong button pressed both tests fail, and the old way of waiting fails 3 of 3

Amended:

- **T2-15** · met · amended, A5: the client's name is the link, and the "View" link and "Open" column are gone
- **T3-11** · met · amended, A5: the test that named the "View" link may be renamed
- **T2-25 to 28, T5-36 to 42, T7-21, 22** · met · added by A5: row press and hover, dashboard cards and fixes, the Allow test
- **T2-29, 30, T5-43, 44** · met · added by A8: the sign-in circles and the profile circle
- **T7-11** · met · amended, A2: the ban on `max-w-` classes also exempts the decorative art rows in `PublicLayout.tsx` and `ConsentArt.tsx`

Every row: `reviews/T1.md` to `reviews/T7.md`.

**Coverage**, as mapped at Gate 2, amended where an amendment changed a contract, and checked at Gate 3: 23 of the 24 definition-of-done items are met, and all 12 contract entries are used as predicted (9 called, 2 called from tests only as planned, the theme applied). Two entries were amended: `ClientTable` (A3) and `SplitScreen` (A6). The exceptions:

- **DoD22** five backlog rows removed · uncovered at Gate 2, the orchestrator's row · applied after approval
- **DoD23** a person has seen the app · uncovered at Gate 2, the orchestrator's row · met by human checks H1 to H8, and by Playwright on the live stack, 18 of 18
- **DoD24** `/connected-apps` loads on the dev server · uncovered in the draft, then given to T1 at Gate 2 · met

On the final files I ran the whole client's checks again: lint 0 errors and 8 warnings, 319 unit tests in 24 files, types and build passed, Playwright 18 of 18. The contrast, focus and Content-Security-Policy checks over all nine screens (T7-12, 13, 20) are from before the Gate 3 changes; contrast and focus were measured again only on the parts that changed.

**Limits:** none — every verification command ran in the worktree.

**Human checks.** All eight passed, on the live app from the session worktree. Gate 1 listed one check, a look at the running app at desktop and phone width with a real consent: H1 to H3 are its parts. H4 was added because two reviewers asked for a screen reader, and H5 to H8 because you asked for changes to look at.

- **H1** Desktop · passed. You asked for clickable client rows, a row hover effect and a card hover effect: done, H5 and H6
- **H2** A real consent, with Allow, Deny and Back · passed
- **H3** Phone width · passed
- **H4** Screen reader · passed, both messages announced
- **H5** Client rows · passed. You asked for "DM" and "Auth" in the sign-in circles and a clickable profile circle: done, H7 and H8
- **H6** Dashboard cards · passed
- **H7** Sign-in and create account circles · passed
- **H8** Profile circle · passed

Every browser measurement by the session is from Chromium. It tested nothing in Firefox or Safari.

I stop the API and the client before the worktree is removed. To look again after the merge, one per terminal:

- `dotnet run --project C:/Users/dmarq/Development/Repos/dm-auth/src/DMAuth.Web --launch-profile https`
- `npm --prefix C:/Users/dmarq/Development/Repos/dm-auth/src/DMAuth.Client run dev -- --port 5173 --strictPort`

The three demo clients I made for these checks, and what the Playwright runs created, are still in your local database.

Human checks still open in `.sir/backlog.md` from earlier sessions, each made as its row's steps say:

- 20261210-1908-azure-infra-bicep: the rest of the runbook walkthrough after a redeploy re-runs both Run Commands.
- 20261214-1744-vm-deploy-cicd: the GitHub and Azure setup in `docs/deployment.md` section 15 and its 21 observations.
- 20261215-2015-ci-cd-migrations: the first `CI/CD` push run's migrations script, the 7 migrations on vm-shared, and `setup.ps1`'s tool restore.
- 20261216-1651-user-self-service: the computed version in the first `CI/CD` push run, on `/api/version`, and in the deployed SPA. This session moved where the SPA shows it, so the row's wording is corrected after approval.
- 20261218-2331-aspnetcore-auto-publish: what a re-run of `Publish DMAuth.AspNetCore` does, the first time one is re-run.

## 3. What ran

- **T1** · sir-frontend-engineer, then sir-reviewer · frontend · opus / opus · 1 review · 0 rounds · 0 redispatches · 099443b
- **T2** · sir-frontend-engineer, then sir-reviewer · frontend · opus / opus · 3 reviews · 2 rounds · 0 redispatches · e5de495, after a448eb3 and 590fdd6
- **T3** · sir-frontend-engineer, then sir-reviewer · frontend · opus / opus · 1 review · 0 rounds · 0 redispatches · 2b8bccd
- **T4** · sir-frontend-engineer, then sir-reviewer · frontend · opus / opus · 1 review · 0 rounds · 0 redispatches · d662308
- **T5** · sir-frontend-engineer, then sir-reviewer · frontend · opus / opus · 5 reviews · 2 rounds recorded, 4 ran · 0 redispatches · 81d0840, after ec47c1b and f72ef6d
- **T6** · sir-frontend-engineer, then sir-reviewer · frontend · opus / opus · 1 review · 0 rounds · 0 redispatches · 518c886
- **T7** · sir-test-engineer, then sir-reviewer · test · opus / opus · 2 reviews · 1 round · 0 redispatches · 033dea4, after 8adcace

T7 was dispatched a second time after E3 and E4 were answered, not after a crash. T5's last two rounds went past the cap of two because you chose the fixes at this gate; `state.json` allows no higher count, so its note says so.

Change surface: `01ec493..81d0840`, 12 commits, 54 files changed, 2897 insertions, 951 deletions. `git diff 01ec493..81d0840` shows all of it. GitHub performs the merge after this gate, so there is no merged tree to compare here.

Eight amendments:

- **A1** · `manifest.json`, authorized by E3: T7's files did not include `src/main.tsx`; now they do.
- **A2** · `manifest.json`, authorized by E4: T7's criterion on `max-w-` classes now also exempts the decorative art rows in `PublicLayout.tsx` and `ConsentArt.tsx`.
- **A3** · `contracts/components.ts`, authorized by E5: the client table had a "View" link; now the name is the link and a press on the row opens the client.
- **A4** · `contracts/screens.md`, authorized by E5: only app cards thickened their line; now both kinds lift and thicken it, a client card opens its client, and the three dashboard fixes are described.
- **A5** · `manifest.json`, authorized by E5: two criteria that required the "View" link follow the new table, T2 owns `ClientsPage.test.tsx`, and 13 criteria are added.
- **A6** · `contracts/components.ts`, authorized by E6: `SplitScreen` always showed the corner name; now a page can leave it out.
- **A7** · `contracts/screens.md`, authorized by E6: the sign-in circles were empty and only the "Edit profile" text was a link; now the circles hold the name and the whole profile circle is pressable.
- **A8** · `manifest.json`, authorized by E6: 4 criteria are added for those two changes.

## 4. Advisory findings

Contract gaps: 1

- `src/DMAuth.Client/src/components/ConnectionBoard.tsx:197` at 8adcace: a failed refresh of an empty client list showed "No clients yet." and no error (T5). Fixed, on your answer.

Correctness risks: 8

- `src/DMAuth.Client/src/pages/DashboardPage.tsx:61` at 8adcace: a slow refresh from one revoke could cut short the next revoke's animation (T5). Fixed, on your answer.
- `src/DMAuth.Client/src/pages/DashboardPage.tsx:98` at 8adcace: focus was lost after a failed revoke (T5). Fixed, on your answer.
- `src/DMAuth.Client/src/components/ConnectionBoard.tsx:120` before f72ef6d: a client card flickered with the mouse just below its lower edge (T5). Fixed, on your answer.
- `src/DMAuth.Client/src/pages/DashboardPage.tsx:64`: a list refresh that starts during the 750ms after a revoke can still make the card vanish early. The end result is right (T5). Dropped, on your answer.
- `src/DMAuth.Client/src/components/ClientTable.tsx:27`: with text in a row already selected, the first press only clears the selection (T2). Dropped, on your answer.
- `src/DMAuth.Client/src/components/useConsentDecision.ts:38`, `:59`: a script in the page that submits Allow and Deny in one step sends both. Real double clicks and presses sent one (T6). Dropped, on your answer.
- `src/DMAuth.Client/src/components/useConsentDecision.ts:51`: pressing Allow and then leaving for a page that is slow to answer still sends the approval at 1 second (T6). Dropped, on your answer.
- `README.md:671`, `:706`: the root README says `npm install`, where the client README and CI use `npm ci --legacy-peer-deps` (T7). Carried to the backlog, on your answer.

Test and CI concerns: 8, in `reviews/T2.md`, `reviews/T3.md` and `reviews/T7.md`.

Cosmetics: 11, in `reviews/T1.md`, `reviews/T2.md`, `reviews/T4.md`, `reviews/T5.md` and `reviews/T7.md`.

Not asked about, because nothing is left to decide:

- Already in the backlog: the "Client registered" dialog's missing dialog role and focus handling, the inline error-message code on two pages, and the root README's Node.js 18 (T4, T7).
- Settled in this session: the consent art's width cap (A2), the consent locator (T7), line numbers in T6's report, and T7's note that its earlier checks predate the Gate 3 changes, answered by the runs in section 2.
- Withdrawn: T7's low-contrast outline on **Edit profile**. It left out the dark ring behind the outline, against which T5's reviewer measured 10.07:1.

## 5. Metrics

- userInteractions: 6
- escalationsRaised: 6. E5 and E6 are changes you asked for at this gate, not stops the session hit
- reviewRounds: 5, the sum of the recorded rounds in section 3. 7 ran, because T5's count stops at 2
