# Coverage

Contract sections C1.1 (files and owners), C1.4 (the script as generated), C1.9 (guarantees), C1.10 (runbook anchors) and C1.11 (error cases) declare facts rather than operations. Their content is checked by T2 criteria 1–2 and 32–33 and by T3 criteria 15–18.

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| 1. `dotnet-ef` 10.0.15 pinned in `.config/dotnet-tools.json`, restorable from the root | T1 (criteria 1–2) | covered | met: T1 criteria 1–2 met (`reviews/T1.md`) |
| 2. `Package the API` restores the tools and generates the script without secrets | T1 (criteria 3–8) | covered | met: T1 criteria 3–8 met |
| 3. The script travels in `api-package` and is staged as its own blob with its own SHA-256 | T1 (criteria 9, 11, 12) | covered | met: T1 criteria 9, 11, 12 met |
| 4. The Run Command passes `MigrationsUrl`/`MigrationsSha256`, timeout unchanged | T1 (criteria 13–14) | covered | met: T1 criteria 13–14 met |
| 5. The rest of `ci-cd.yml` is unchanged | T1 (criteria 10, 15–20) | covered | met: T1 criteria 10, 15–20 met |
| 6. Script parameters: required for Api, refused for Spa, never echoed | T2 (criteria 3–9) | covered | met: T2 criteria 3–9 met (`reviews/T2.md`) |
| 7. The migrations script is downloaded and its digest checked before anything is touched | T2 (criteria 18–19) | covered | met: T2 criteria 18–19 met |
| 8. The batch rule through `Invoke-MigrationScript`, checked against scratch databases on `localhost\Dev` | T2 (criteria 23–31) | covered | met: T2 criteria 23–31 met |
| 9. Order: package check, pool stop, migrations, mirror, pool start; failure path restarts the pool on the old code | T2 (criteria 16–17) | covered | met: T2 criteria 16–17 met |
| 10. `$WarningPreference` next to `$ProgressPreference`; no `WARNING:` line | T2 (criteria 20–21) | covered | met: T2 criteria 20–21 met |
| 11. The `package` step refuses an incomplete extract, empty zip included | T2 (criteria 11–15) | covered | met: T2 criteria 11–15 met |
| 12. The script parses under 5.1, stays ASCII, writes only protocol lines, writes no IIS config, holds no credential | T2 (criteria 1–2, 22, 32–33) | covered | met: T2 criteria 1–2, 22, 32–33 met |
| 13. Runbook sections 2 and 11 | T3 (criteria 1–4) | covered | met: T3 criteria 1–4 met (`reviews/T3.md`) |
| 14. Runbook sections 12, 13 and 16; cited names exist; untouched sections byte-identical | T3 (criteria 5–18) | covered | met: T3 criteria 5–18 met (criterion 6 amended by A1 at Gate 3 D1, met at revision round 1, 11a6dd9) |
| 15. ADR-012 | T3 (criteria 19–20) | covered | met: T3 criteria 19–20 met (re-met at revision round 1, 11a6dd9) |
| 16. Developer setup through the tool manifest | T4 (criteria 1–5) | covered | met: T4 criteria 1–5 met (`reviews/T4.md`) |
| 17. Live first-push observation carried to the backlog as a human-check row | orchestrator: no task can observe a run that starts after the merge | uncovered, orchestrator's (D9): at Gate 3 the new row in `.sir/backlog.md`, recorded in the report | met (applied after approval): `.sir/backlog.md` carries the 2026-12-16 `[human check]` row of this session, holding the live first-push observations and T4's setup run |
| 18. Backlog: CI/CD-migrations row replaced by item 17's row; `$WarningPreference` and package-check rows deleted | orchestrator: `.sir/backlog.md` is written only at Gate 3 | uncovered, orchestrator's: `git diff` of `.sir/backlog.md` in the records commit, recorded in the report | met (applied after approval): `git diff --stat -- .sir/backlog.md` gives 2 insertions and 3 deletions; the rows on applying migrations from `CI/CD`, on `$WarningPreference` and on checking the extracted package each grep to 0, and the item 17 row and the D2 row are appended |
| 19. Commits change only owned files; nothing under `src/DMAuth.Infrastructure/Migrations/` | orchestrator: a task has no git | uncovered, orchestrator's: `git diff --name-only 04ce329..<session tip>` checked against the manifest's `owns`, and `git diff --name-only 04ce329..<session tip> -- src/DMAuth.Infrastructure/Migrations` printing nothing, recorded in the report | met (orchestrator's row, evidence run at Gate 3): `git diff --name-only 04ce3291..4e711030` lists 7 files, each in one task's `owns`; `git show --name-only --format= <commit>` per commit gives dc7ad89 → T1's 2 files, bb982ce → T2's 1, 4e71103 → T3's 2, 9c6664c → T4's 2; the same diff `-- src/DMAuth.Infrastructure/Migrations` printed nothing, exit 0 |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| C1.2 tool manifest `.config/dotnet-tools.json` (`dotnet-ef` 10.0.15) | T1 | T1 (`Restore the .NET local tools`), T3 (section 11), T4 (`setup.ps1`, README) | covered; predicted applied | applied: `dotnet tool restore` at `.github/workflows/ci-cd.yml:83` and `eng/dev/setup.ps1:40`; prediction confirmed |
| C1.3 step `Generate the migrations script` writing `dmauth-migrations.sql` | T1 | T1 (`Upload the package for the deploy job`), T3 (section 12) | covered; predicted called | called: `.github/workflows/ci-cd.yml:109` uploads the file the step writes; found by the whole-repository search (the first search left only runbook prose at `docs/deployment.md:519` and `:550`, which names the step and calls nothing); absent at 04ce329; prediction confirmed |
| C1.5 upload outputs `migrations-url` / `migrations-sha256` | T1 | T1 (`Run the deploy script on vm-shared`), T3 (section 12) | covered; predicted called | called: `.github/workflows/ci-cd.yml:169-170`; found by the whole-repository search; absent at 04ce329; prediction confirmed |
| C1.6 parameters `MigrationsUrl` / `MigrationsSha256` | T2 | T1 (`Run the deploy script on vm-shared`) | covered; predicted called | called: `.github/workflows/ci-cd.yml:181`; absent at 04ce329; prediction confirmed |
| C1.7 steps `package` and `migrations` and their output lines | T2 | T1 (`Check the deploy script's outcome` reads them), T3 (sections 12–13, criterion 8) | covered; predicted called | called: `infra/scripts/deploy-dmauth.ps1:486` (`package`) and `:510` (`migrations`) in the script's main flow; found by the whole-repository search (`Check the deploy script's outcome` at `ci-cd.yml:196` prints the output without parsing the lines); absent at 04ce329; prediction confirmed |
| C1.8 `Invoke-MigrationScript(Path, ConnectionString, TimeoutSeconds)` | T2 | T2 (the `migrations` step), T2's harness H2 (test seam) | covered; predicted called | called: `infra/scripts/deploy-dmauth.ps1:511` in the `migrations` step; found by the whole-repository search; absent at 04ce329; prediction confirmed |
