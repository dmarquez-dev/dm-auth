# Coverage

**Definition of done**

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| 1. An expired session during a profile save goes to sign-in | T1 (criteria 1, 2) | covered | met (T1 criteria 1, 2) |
| 2. The session check and change-password still do not redirect on 401 | T1 (criteria 3, 4) | covered | met (T1 criteria 3, 4) |
| 3. A failed sign-out shows the alert, changes nothing else, and can be tried again | T1 (criteria 5 to 9) | covered | met (T1 criteria 5 to 9) |
| 4. A 401 on sign-out goes to `/login` with no error | T1 (criterion 10) | covered | met (T1 criterion 10) |
| 5. "Copied!" only after the write succeeds | T2 (criterion 1) | covered | met (T2 criterion 1) |
| 6. A failed copy shows the by-hand message and the full value | T2 (criteria 2 to 5, 13) | covered | met (T2 criteria 2 to 5, 13) |
| 7. The dialog has its role and name, takes focus and keeps it | T2 (criteria 6 to 10) | covered | met (T2 criteria 6 to 10) |
| 8. Escape closes only a dialog with no secret | T2 (criteria 11, 12) | covered | met (T2 criteria 11, 12) |
| 9. The consent alert shows after one failed request | T3 (criteria 1 to 3) | covered | met (T3 criteria 1 to 3) |
| 10. Lint, full unit suite and production build | T3 (criteria 4 to 6) | covered | met (T3 criteria 4 to 6) |
| 11. Only files under `src/DMAuth.Client` change | orchestrator (a task has no git) | uncovered: the orchestrator's (D2). Evidence at Gate 3: `git diff --name-only <merge-base> fix/client-failure-feedback`, leaving out `.sir/`, recorded in this row | met: `git diff --name-only 5a667b7..fix/client-failure-feedback` at 8d0bb10 lists 10 files, all under `src/DMAuth.Client/`, and none under `.sir/` |
| 12. The Playwright auth and clients specs pass on a local stack | orchestrator (needs a running API and database) | uncovered: the orchestrator's (D3). Evidence before Gate 3: `npx playwright test auth.spec.ts clients.spec.ts` in `src/DMAuth.Client`, with the API on the `https` launch profile, its result recorded in this row. Pending migrations are applied only with the user's say-so | met: `npx playwright test auth.spec.ts clients.spec.ts --reporter=list` in the session worktree at 8d0bb10 printed `11 passed (9.7s)`, with the API on the `https` launch profile; `dotnet ef migrations list` showed no pending migration |
| 13. H1: signing out with the API stopped shows the error | none (human check) | uncovered: a human check at Gate 3, decided at Gate 1 (D10) | met: human check H1 passed at Gate 3, observed by the user against the session worktree at 8d0bb10 |
| 14. H2: the dialog keeps focus and its Copy buttons work | none (human check) | uncovered: a human check at Gate 3, decided at Gate 1 (D10) | met: human check H2 passed at Gate 3 on all seven steps, observed by the user against the session worktree at 8d0bb10 |

**Contract operations**

None declared: no task calls an operation another task builds.

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
