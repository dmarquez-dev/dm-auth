# CI test gate

Gate every pull request and every deploy to `main` on the .NET and client test suites, so a regression cannot reach production before external clients integrate with DM Auth.

## Context

PR mode · gh ready · no CLAUDE.md or auto-memory line overrides the PR closeout (preflight at 5284c60).

- 20261209-1756-integration-test-flakes made `tests/DMAuth.Tests.Integration` deterministic so it could become a CI gate, and kept the gate itself out of scope (its D5), naming backlog rows 14 and 106.
- `.sir/backlog.md:14` (RP-003): `main_app-dmauth-api.yml` builds (`:27`) and publishes (`:30`) with no `dotnet test`; the Static Web Apps workflow deploys (`:31`, at 5b7d9a6) with no `npm ci`, lint or test. Every push to `main` deploys straight to production.
- `.sir/backlog.md:106` (RP-004): both workflows trigger only on `push` to `main` and `workflow_dispatch`, so a PR merges with no automated check.
- `.sir/backlog.md:122`: `npm --prefix src/DMAuth.Client run lint` exits 1 with 12 problems (4 errors, 8 warnings), the 4 errors in `tests/e2e/auth.spec.ts`, `tests/e2e/profile.spec.ts` and `tests/e2e/fixtures/auth.ts` (measured at 84f3cf9 by 20261124-0129-external-sso-readiness; `.sir/lessons.md:16` adds that 6 of the warnings come from the tracked `src/DMAuth.Client/coverage/` directory). Re-measure at spec on the base ref.
- Integration tests need no database server: `IntegrationTestFactory.cs:82` and `RateLimitingSettingsTests.cs:39` use the EF Core in-memory provider, `PersistenceTestDatabase.cs:72-77` in-memory and SQLite.
- `npm ci` needs `--legacy-peer-deps` with this lock file (`.sir/lessons.md:8`).

## Decisions

- D1 Track: Standard (Gate 1, confirmed by the user).
- D2 Scope (E1, answered at Gate 1): backlog rows 14 (RP-003), 106 (RP-004) and 122 (e2e lint errors). Workflow hardening rows 13 (SHA pinning), 107 (checkout@v3 / github-script@v6 upgrade) and 109 (global.json) stay out of scope for a later session.
- D3 A new workflow triggered on `pull_request` to `main`, `permissions: contents: read`, no deploy and no secrets, builds `src/DM-Auth.sln`, runs `dotnet test` on it, and runs `npm ci --legacy-peer-deps`, `npm run lint` and `npm test` for `src/DMAuth.Client`; any failure fails the job.
- D4 The two deploy workflows gain the same test steps before publish / `Build And Deploy`, so a push to `main` that fails tests does not deploy.
- D5 `npm run lint` reports 0 errors on the final tree (row 122's Verify), by fixing the e2e lint errors where they are, without disabling lint rules project-wide; a scoped override for Playwright's fixture `use` is allowed, as row 122 says.
- D6 Playwright e2e stays out of CI: it needs a running API and database.
- D7 Making the new job a required status check on `main` is a GitHub repository setting, not a file; it is a human check at Gate 3 (done by the user, or by `gh` only with the user's say-so), as is confirming the PR's own workflow run passes on GitHub.
- D8 Branch `chore/ci-test-gate`, branch type `chore`.
- D9 Dispatch models: implementers and reviewer on opus, sir-git on haiku (`.sir/config.json`).
