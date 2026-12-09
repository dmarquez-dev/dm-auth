# CI test gate

Gate every pull request to `main`, and every deploy from `main`, on the .NET and client test suites, and make client lint report 0 errors so it can gate.

## Context

Both deploy workflows trigger only on `push` to `main` and `workflow_dispatch`: `main_app-dmauth-api.yml` builds (`:26-27`) and publishes (`:29-30`) with no `dotnet test`, and the Static Web Apps workflow runs `Azure/static-web-apps-deploy@v1` (`:33`) with no install, lint or test (all at 5284c60). A pull request merges with no automated check, and every push to `main` deploys straight to production. 20261209-1756-integration-test-flakes made the integration suite deterministic so it could gate. Client lint exits 1 at the base on 4 e2e errors (backlog row 122), so it must be fixed before it can gate. Closes backlog rows RP-003, RP-004 and the e2e lint row (discussion D2).

Base at 5284c60: `dotnet build src/DM-Auth.sln -c Release` 0 warnings 0 errors; `dotnet test` Unit 382 and Integration 242 passed (worktree); `npm --prefix src/DMAuth.Client run lint` `✖ 12 problems (4 errors, 8 warnings)` exit 1; `npm --prefix src/DMAuth.Client test` 17 files, 160 tests passed (main checkout, same commit).

## Definition of done

- [ ] DoD1 — `.github/workflows/ci.yml` triggers on `pull_request` to `main` (no `push`), has top-level `permissions: contents: read`, uses no secret, deploys nothing, and has exactly one job on `ubuntu-latest`.
- [ ] DoD2 — That job builds and tests `src/DM-Auth.sln` in Release, then runs `npm ci --legacy-peer-deps`, `npm run lint` and `npm test` in `src/DMAuth.Client`; no step carries `continue-on-error` or an `if:`, so any failure fails the job.
- [ ] DoD3 — The API deploy workflow runs `dotnet test src/DM-Auth.sln -c Release --no-build` between its build and its publish, and otherwise only gains lines (row 14).
- [ ] DoD4 — The SWA deploy job `needs:` a client test job (`contents: read`; checkout, setup-node, `npm ci --legacy-peer-deps`, `npm run lint`, `npm test`), and the deploy job's own steps are unchanged; the file otherwise only gains lines (row 14).
- [ ] DoD5 — No workflow runs Playwright (D6).
- [ ] DoD6 — `npm --prefix src/DMAuth.Client run lint` reports 0 errors, with no rule disabled or weakened for production source, no `eslint-disable` comment in `src/` or `tests/`, and no e2e test or fixture dropped (D5, row 122).
- [ ] DoD7 — On the final tree, the commands the workflows run pass locally: the Release build, `dotnet test`, `npm ci --legacy-peer-deps` (lock file unchanged), `npm test`, and lint (DoD6).
- [ ] DoD8 — The PR's own `ci.yml` run passes on GitHub (D7; Gate 3 human check).
- [ ] DoD9 — The `ci.yml` job is a required status check on `main` (D7, row 106's second half; Gate 3 human check).

## Scope

One new workflow, `.github/workflows/ci.yml`; test steps in the two deploy workflows; the four e2e lint errors in `src/DMAuth.Client/tests/e2e/` and a scoped `eslint.config.js` override that turns off only `react-hooks/rules-of-hooks` for `tests/e2e/**/*.ts` (Gate 2 D4).

### Not in scope

- Workflow hardening, left for a later session (discussion D2): SHA-pinning actions (backlog row 13), upgrading `actions/checkout@v3` / `actions/github-script@v6` in the SWA workflow (row 107), a `global.json` SDK pin (row 109).
- Playwright e2e in CI (D6): it needs a running API and database.
- The 8 lint warnings (6 from the tracked `src/DMAuth.Client/coverage/`, 2 React Compiler `Compilation Skipped`); lint gates on errors only.
- Coverage thresholds in CI (`disciplines/test.md:300`).

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| Which Node version does `actions/setup-node` install? | `24`, with `cache: npm` keyed on `src/DMAuth.Client/package-lock.json` (Gate 2 decision) | judgment | The lock's `engines`: vite 8.0.8 `^20.19.0 \|\| >=22.12.0`, vitest 4.1.4 `^20 \|\| ^22 \|\| >=24`, jsdom 29.0.2 `^20.19.0 \|\| ^22.13.0 \|\| >=24.0.0`; no `engines` or `.nvmrc` in the repo |
| Does `npm ci` work on Linux with this lock? | Yes with `--legacy-peer-deps`; the lock carries linux-x64 gnu bindings for rolldown, tailwind oxide and lightningcss | repo | `.sir/lessons.md:8`; `src/DMAuth.Client/package-lock.json` |
| Do the integration tests need a database server in CI? | No: the EF Core in-memory provider and SQLite | repo | `IntegrationTestFactory.cs:82`, `RateLimitingSettingsTests.cs:39`, `PersistenceTestDatabase.cs:72-77` |
| Which `dotnet test` reading do criteria take? | Run once, directly after the build; a failure is reported with the failing test names, never re-run away | repo | `.sir/lessons.md:31` |
| How are the unused `freshUser` parameters fixed? | By using the value in the test body, not by dropping the fixture, which would move the display-name mutation onto the shared storageState user (departs from row 122's "drop") | repo | `disciplines/test.md:332`; `tests/e2e/fixtures/auth.ts:25-47`; `tests/e2e/profile.spec.ts:25,46` |
| How is "the e2e suite still loads" checked without a tsconfig for `tests/e2e`? | `playwright test --list` prints `Total: 18 tests in 5 files` | repo | `src/DMAuth.Client/tsconfig.json` references only app and node; command run at 5284c60 |
| Which agent writes the workflow YAML? | `sir-backend-engineer` on the backend discipline; no discipline has a workflow rule | judgment | grep of `disciplines/` for workflow/CI/setup-node |
| Can the two tasks run in parallel? | No: T2 re-runs `npm ci`, which rebuilds the `node_modules` T1's eslint reads, and T2's workflow commands include lint, which fails until T1 lands; T2 `dependsOn` T1 | repo | `npm ci` deletes `node_modules`; base lint exit 1 |
| Are injected defects needed? | No: T1's red step is the base lint run (4 errors, exit 1); T2's criteria are static reads of the YAML plus local runs | judgment | base lint measured at 5284c60 |
| Does the GitHub run of these workflows pass? | Not checkable locally; DoD8 is a Gate 3 human check | repo | discussion D7 |

## Contracts

None: the two tasks share no interface. T2 writes the commands that T1's fix makes pass; that order is `dependsOn`.

## Open questions

- After the merge, the first push run of each deploy workflow shows its test step or job passing before it deploys. Only observable after the merge; the user confirms it, and if it fails, the deploy does not happen, which is the gate working.
