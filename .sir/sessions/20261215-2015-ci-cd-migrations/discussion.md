# CI/CD database migrations

Apply the EF Core database migrations from the `CI/CD` workflow on every API deploy, so a merge that adds a migration reaches vm-shared's `DMAuth` database on `.\SQLEXPRESS` with no manual step (backlog row `.sir/backlog.md:128`), and fold in the two `deploy-dmauth.ps1` hardening rows `.sir/backlog.md:133` and `.sir/backlog.md:134`.

## Context

- PR mode · gh ready (preflight at base `main` 04ce329). No CLAUDE.md or auto-memory line overrides the PR closeout.
- The previous session (20261215-1739-merge-gated-deploy) put deploys behind `CI/CD` (`.github/workflows/ci-cd.yml`): a push to `main` runs `Build and Test`, then `Package the API` → `Deploy the API to vm-shared` and `Package the SPA` → `Deploy the SPA to vm-shared`. The live GitHub/Azure setup (runbook section 15) is done and the first full deploy succeeded (user's project memory, 2026-12-15).
- Migrations are applied by hand today: `docs/deployment.md` section 11 (line 470) generates `dotnet ef migrations script --idempotent` on the operator's machine, copies it to the VM over RDP and runs `Invoke-Sqlcmd` elevated. Section 11 says the workflow does not apply migrations and the API does not migrate at startup.
- `IIS APPPOOL\DMAuthApi` holds only `db_datareader` and `db_datawriter` (`infra/scripts/bootstrap-dmauth.ps1:523-545`), so the API cannot alter the schema.
- The Run Command runs as LocalSystem. `infra/scripts/bootstrap-host.ps1:561` installs SQL Express with `BUILTIN\Administrators` and `NT AUTHORITY\SYSTEM` as sysadmins, and `infra/scripts/bootstrap-dmauth.ps1:469` already reaches `.\SQLEXPRESS` as LocalSystem through System.Data.SqlClient (ships with .NET Framework; sqlcmd is not guaranteed on the VM).
- `infra/scripts/deploy-dmauth.ps1` takes `Target`, `PackageUrl`, `PackageSha256` (param block at line 44), writes `[OK] <step>` / `[FAIL] <step>: <reason>` lines (protocol comment at line 28), steps `parameters`, `startup`, `download`, `verify`, `extract`, then `api site` or `spa site`, ending `[OK] deploy-dmauth`. `Stop-WithFailure` (line 202) restarts a stopped API pool before failing.
- The workflow's API Run Command step (`.github/workflows/ci-cd.yml:138-155`) passes `Target=Api PackageUrl PackageSha256` to `az vm run-command create` with `--timeout-in-seconds 900`.
- Seven migrations exist in `src/DMAuth.Infrastructure/Migrations/` (InitialSchema through AddPasswordChangedAtToUsers). EF Core packages are 10.0.15 (`src/DMAuth.Infrastructure/DMAuth.Infrastructure.csproj:7-9`); `DMAuth.Web.csproj:9` references `Microsoft.EntityFrameworkCore.Design` at `10.*`. No `.config/dotnet-tools.json` exists.
- Lesson `.sir/lessons.md:34`: under PR mode an observation of the session's own merged pipeline cannot be a Gate 3 human check; route it to the closeout's wait or a backlog row at Gate 2.
- Lesson `.sir/lessons.md:43`: a Windows PowerShell XML parse check needs `$ErrorActionPreference = 'Stop'`; give any PowerShell check a must-fail control before freezing it.
- Lesson `.sir/lessons.md:39`: security comparisons in PowerShell 5.1 use `[string]::Equals(..., Ordinal)`, as the script already does.

## Decisions

- D1 (Gate 1): Track Standard. Branch `feat/ci-cd-migrations`.
- D2 (Gate 1, E1 `ambiguous`, answered "Fold both in"): fold backlog row 133 (`$WarningPreference = 'SilentlyContinue'` beside `$ProgressPreference` in `deploy-dmauth.ps1`) and row 134 (check the extracted package before mirroring: `DMAuth.Web.dll` and `web.config` at the API extract root, `index.html` for the SPA; else `[FAIL] package: <reason>`, target folder untouched) into this session. Both rows are deleted from the backlog at Gate 3 if their Verify holds.
- D3 (Gate 1 default): the migrations step runs as LocalSystem through System.Data.SqlClient with Windows authentication against `.\SQLEXPRESS`, database `DMAuth`. No new SQL login or role grant.
- D4 (Gate 1 default): ship the idempotent SQL script (`dotnet ef migrations script --idempotent`), not an EF migration bundle. The script is split on its `GO` lines and each batch executed in order, because SqlClient cannot run `GO`.
- D5 (Gate 1 default): the script is staged as its own blob in `deploy-packages` beside the API package, with its own SHA-256 passed to and checked by `deploy-dmauth.ps1`; the API zip and the `/MIR` of the API site are unchanged.
- D6 (Gate 1 default): the migrations are applied after the `DMAuthApi` pool stops and before the API site is mirrored; a failed migration writes `[FAIL] migrations: <reason>`, restarts the pool on the old code through the existing failure path, and exits 1.
- D7 (Gate 1 default): `dotnet-ef` pinned to 10.0.15 through a new local tool manifest `.config/dotnet-tools.json`, restored in `Package the API`.
- D8 (Gate 1): `docs/deployment.md` section 11 becomes the fallback and first-run route; sections 12 and 16 describe the new step, its `[OK]`/`[FAIL]` lines, and its failure-table row.
- D9 (Gate 1): the live observation (first push run's `Deploy the API to vm-shared` log shows `[OK] migrations`) is routed to the closeout's wait or a backlog human-check row, never a Gate 3 check (lesson `.sir/lessons.md:34`). A pre-Gate-3 local check of the migrations step may use Windows PowerShell 5.1 and the user's local `localhost\Dev` instance.
- D10 (Gate 1 default): dispatches on `opus` (architect, implementers, reviewer) and `haiku` (`sir-git`), per `.sir/config.json`.
