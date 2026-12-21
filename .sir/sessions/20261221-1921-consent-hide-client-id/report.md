sir-sdlc 1.0.62 — Gate 3 report — Small

**Decisions needed:** none — the one escalation (E1, the neutral label) was answered at Gate 1 with no deferred action, and the review raised no blocking finding.

## 2. Acceptance criteria

- **C1** · met: `grep -n "clientId}"` on `ConsentPage.tsx` prints only lines 142 and 166, both `<input type="hidden" name="client_id" value={clientId} />`, and `grep -c "Client ID"` prints 0.
- **C2** · met · reviewer-reproduced: the test "shows the client name and no client ID text once the name is fetched" checks that `Acme Portal` is shown and that both `Client ID: my-app` and `my-app` (exact and regex) are absent. It failed against the HEAD page and passes against the working page (the implementer's `red step` and `injected defect` agree).
- **C3** · met · reviewer-reproduced: `ConsentPage.tsx:98` renders `{clientName || 'An application'}`. The not-found, fetch-failure and still-loading tests each assert `An application` and no `/my-app/`; the first two also assert no alert, and the loading test asserts that both buttons are enabled. All three were red against the HEAD page and are green now.
- **C4** · met: the comment at `ConsentPage.tsx:49-50` says the requester is labelled "An application", never with the client_id, while the name loads or if it cannot be fetched, and that consent is never blocked on the name.
- **C5** · met: the hidden inputs at `ConsentPage.tsx:142` and `:166` keep `value={clientId}`, line 32 still reads `client_id` from the query string, and line 53 still calls `getConsentClient(clientId)`. The diff to `ConsentPage.test.tsx` only touches the 5 client-ID tests; the other 21 are unmodified and pass.
- **C6** · met: `npm run test` passes 19 files and 198 tests, `npm run build` exits 0, and `npm run lint` reports 8 problems (0 errors, 8 warnings), below the recorded baseline of 12. `grep -c "ConsentPage\|consent.spec"` over the lint output prints 0. The implementer measured the same 8 before the change, so 12 (from 20261202-2051-consent-client-name) is no longer the base figure.
- **C7** · applied after approval: the backlog row of 20261218-2331-aspnetcore-auto-publish that asks to stop showing the client ID on the consent page is deleted from `.sir/backlog.md` in this gate's backlog edit.
- **C8** · met: at `consent.spec.ts:53-58` the title now reads "renders the client name and requested scopes", line 57 asserts `getByText('E2E Consent Client')` is visible, line 58 asserts `getByText(oAuthClientId)` is not visible, and the grep for `getByText(oAuthClientId)).toBeVisible` prints nothing. The e2e suite was not run by the session, as the criterion says; you ran the consent spec at this gate (H1) and it passed.

**Human checks.** Gate 1 listed none; one is added, because the reviewer returned it as a human observation and the e2e spec C8 changed has never executed.

H1, this session's: see the consent page with the change, and run the consent e2e spec.

1. Make sure the local database has no pending migration: `dotnet ef migrations list --project src/DMAuth.Infrastructure --startup-project src/DMAuth.Web`, and apply any pending one with `dotnet ef database update --project src/DMAuth.Infrastructure --startup-project src/DMAuth.Web`.
2. Start the API: `dotnet run --project src/DMAuth.Web --launch-profile https`, and wait until it listens on `https://localhost:7259`, the target of the Vite proxy in `vite.config.ts`.
3. Run the consent spec, which starts the SPA itself through Playwright's `webServer` (`npm run dev`): `npm --prefix src/DMAuth.Client run e2e -- tests/e2e/consent.spec.ts`. Pass: all consent tests pass, including "renders the client name and requested scopes". Fail: that test fails on either of its client assertions.
4. Optionally, with the SPA still up, open the consent page for a registered client. Pass: the requester line shows the client's name, the client ID appears nowhere on screen, and the brief "An application" shown while the name loads does not read as a jarring flash. Fail: the client ID shows anywhere, or the label flashes badly.

These commands were read from `src/DMAuth.Client/package.json` (`e2e`: `playwright test`), `src/DMAuth.Client/playwright.config.ts` (its `webServer` runs `npm run dev` against `http://localhost:5173`) and `.sir/lessons.md`, not run here, because they start the API and a Vite dev server on your machine. On this track the main checkout is the session branch `fix/consent-hide-client-id` until the pull request merges; after the merge the same commands run from the main checkout at `main`. Stop the API and the dev server when you are done.

H1 result: passed, on the second run. The first render's step 2 read `dotnet run --project src/DMAuth.Web`, which starts the first launch profile, `http`, on `http://localhost:5192` only. Your first run then failed in `auth.setup.ts` before any consent test ran: the Vite proxy got `ECONNREFUSED` on `/api/users/register`, `/api/users/me` and `/api/users/login`, the sign-in stayed on `/login`, and 3 tests did not run. With step 2 corrected to `--launch-profile https`, you reported the consent spec passed.

Still open in `.sir/backlog.md`, each made from the main checkout at `main` by the steps its own row gives:

- 20261210-1908-azure-infra-bicep: the rest of the runbook walkthrough after a redeploy re-runs both Run Commands (shared deployment re-run, 443 bindings after win-acme, `applicationHost.config` contents, the renewal, the signed-out authorize redirect, the key-ring failure check).
- 20261214-1744-vm-deploy-cicd: the GitHub and Azure setup in `docs/deployment.md` section 15 and the 21 observations of the `CI/CD` workflow, the ruleset and vm-shared.
- 20261215-2015-ci-cd-migrations: the migrations steps of the first `CI/CD` push run after its merge, the `__EFMigrationsHistory` listing on vm-shared, and `setup.ps1`'s tool-restore banner.
- 20261216-1651-user-self-service: the computed version in the `CI/CD` run, `GET /api/version`, and the version in the deployed SPA.
- 20261218-2331-aspnetcore-auto-publish: the first re-run of a `Publish DMAuth.AspNetCore` run.

## 3. What ran

- **T1** · sir-frontend-engineer (dispatched twice), then sir-reviewer · frontend · opus / opus · 1 review · 0 rounds · uncommitted
- The first implementer dispatch changed `ConsentPage.tsx` and `ConsentPage.test.tsx`, and reported that `tests/e2e/consent.spec.ts:57` still asserted the client ID visible. That file was not on the Gate 1 surface. The orchestrator settled it from repository evidence (the test must follow the approved behaviour; the client is created as `E2E Consent Client` at `consent.spec.ts:24`), added the file and criterion C8 before the review, and dispatched the implementer a second time for that one file. No escalation was raised for it.
- Change surface, against `HEAD` (b6f75de): `git diff --stat HEAD -- src/DMAuth.Client/src/pages/ConsentPage.tsx src/DMAuth.Client/src/pages/ConsentPage.test.tsx src/DMAuth.Client/tests/e2e/consent.spec.ts` reports 3 files changed, 20 insertions, 22 deletions. `git status --short` over the same three paths shows them modified and no new file. The full diff is `git diff HEAD --` over the same paths.
- Nothing is committed yet: the one commit comes after approval, on `fix/consent-hide-client-id`. Under PR mode GitHub performs the merge, so there is no local merged-tree comparison.

## 4. Advisory findings

- test and CI concerns: 2
  - `src/DMAuth.Client/tests/e2e/consent.spec.ts:57`: the e2e change has never run, and no tsconfig type-checks `tests/e2e`, so lines 57-58 are checked only by lint until someone runs the spec against the local API and SPA. (Raised before H1; the spec has since run and passed at this gate.)
  - `src/DMAuth.Client/tests/e2e/consent.spec.ts:58`: passes whenever no element contains the client ID. After line 57 it adds little, and it would still pass if the ID appeared only in an attribute or title.
- cosmetics: 1
  - `src/DMAuth.Client/src/pages/ConsentPage.test.tsx`: the test "shows the client name and no client ID text" asserts `queryByText('my-app')` and `queryByText(/my-app/)` back to back, and the regex check makes the exact-match check redundant.
