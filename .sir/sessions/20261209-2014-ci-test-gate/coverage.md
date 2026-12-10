# Coverage

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| DoD1 ci.yml trigger, permissions, no secret or deploy, one job | T2 (2-5, 10) | covered | met: T2 criteria 2-5 and 10 met (reviews/T2.md) |
| DoD2 ci.yml build, test, npm ci, lint, test; no failure masked | T2 (6-8) | covered | met: T2 criteria 6-8 met (reviews/T2.md) |
| DoD3 API deploy runs `dotnet test` between build and publish | T2 (11-13) | covered | met: T2 criteria 11-13 met (reviews/T2.md) |
| DoD4 SWA deploy `needs:` a client test job; deploy steps unchanged | T2 (14-17) | covered | met: T2 criteria 14-17 met (reviews/T2.md) |
| DoD5 no workflow runs Playwright | T2 (9) | covered | met: T2 criterion 9 met (reviews/T2.md) |
| DoD6 lint 0 errors, nothing disabled for src, no test dropped | T1 (2-9) | covered | met: T1 criteria 2-9 met (reviews/T1.md) |
| DoD7 the workflows' commands pass locally on the final tree | T2 (18-22), T1 (2) | covered | met: T2 criteria 18-22 and T1 criterion 2 met; lint and client test re-probed at Gate 3 at 15c50d0 (state.json verification) |
| DoD8 the PR's own `ci.yml` run passes on GitHub | none | uncovered: Gate 3 human check, decided at Gate 1 (discussion D7). State: the session's PR is open. Action: open its Checks tab, or run `gh pr checks <n>` | not met at Gate 3: human check H1 cannot be made before approval, because under PR mode the PR opens only after Gate 3; carried to .sir/backlog.md (the trimmed RP-004 row) |
| DoD9 the `ci.yml` job is a required status check on `main` | none | uncovered: Gate 3 human check, decided at Gate 1 (discussion D7). State: the job has run once on the PR, so GitHub lists it. Action: Settings, Branches, rule for `main`, require that status check (or `gh api` only with the user's say-so) | not met at Gate 3: human check H2 needs the check to have run once on the PR, which opens only after Gate 3; carried to .sir/backlog.md (the trimmed RP-004 row) |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
