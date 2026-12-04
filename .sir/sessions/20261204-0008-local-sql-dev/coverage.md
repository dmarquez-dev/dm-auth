# Coverage

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| D1 Development config points at localhost\Dev, Key Vault off | T1 | covered | met (T1 criteria 1–5, `reviews/T1.md` A2 re-review) |
| D2 Program.cs unchanged, suite passes | T1 | covered | met (T1 criteria 6–7; criterion 7 amended by A1) |
| D3 setup.ps1 rewritten for localhost\Dev | T1 | covered | met (T1 criteria 8–15; criterion 9 met after E3/A2) |
| D4 seed-data.sql idempotent | T1 | covered | met (T1 criteria 16–17) |
| D5 docker-compose.yml deleted | T1 | covered | met (T1 criterion 18) |
| D6 README § 3 and related lines, and the vault setting name | T2 | covered (Gate 2 decision D3 added the `ConnectionStrings:KeyVault` criterion) | met (T2 criteria 1–12, 17, `reviews/T2.md` revision round 1 re-review) |
| D7 ADR-010, ADR-009 superseded, ADR-008 note | T2 | covered | met (T2 criteria 13–16) |
| D8 eight backlog rows removed | orchestrator | uncovered: orchestrator's (Gate 3's own edit); evidence: `git diff` of `.sir/backlog.md` on the session branch shows exactly rows 21, 22, 123, 124, 125, 127, 128, 129 removed, recorded in the report | applied after approval |
| D9 human check: setup, API, SPA, sign-in | human | uncovered: human check, asked at Gate 3; the user runs it on their own machine | met (human check H1 passed at Gate 3: setup.ps1 -Seed, the API and the SPA run from the session worktree / main checkout per the report's steps, sign-in landed on the dashboard) |
| D10 throwaway-database run of setup.ps1 | T1 | covered (Gate 2 decision D1: allowed) | met (T1 criteria 19–28) |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| Version requirement (`#Requires -Version 7.1`) | T1 | T2 | covered | applied: `eng/dev/setup.ps1:15`; documented at `README.md:18` (contract amended A2, reason text only) |
| Parameters (`-Server`, `-Database`, `-Seed`) | T1 | T2 | covered | applied: `eng/dev/setup.ps1:17-21`; documented at `README.md:69` |
| Connection string shape | T1 | T2 | covered | applied: `eng/dev/setup.ps1:27`; documented at `README.md:57` |
| Invocation forms | T1 | T2 | covered | applied: `README.md:54` |
| Steps 1–3 (migrate, signing key, seed) | T1 | T2 | covered | applied: `eng/dev/setup.ps1:37`, `:54-84`, `:95-103`; documented at `README.md:73-95` |
