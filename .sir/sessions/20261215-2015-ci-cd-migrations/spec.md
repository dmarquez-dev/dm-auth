# CI/CD database migrations

Every API deploy of the `CI/CD` workflow applies the pending EF Core migrations to vm-shared's `DMAuth` database, with no manual step, and `deploy-dmauth.ps1` refuses an incomplete package and keeps warnings off its output.

## Context

- `CI/CD` (`.github/workflows/ci-cd.yml`) runs `Build and Test` on every pull request and push. On `main` it then runs `Package the API` → `Deploy the API to vm-shared` and `Package the SPA` → `Deploy the SPA to vm-shared`. The deploy jobs run `infra/scripts/deploy-dmauth.ps1` as a managed Run Command (LocalSystem, Windows PowerShell 5.1). The script prints `[OK] <step>` / `[FAIL] <step>: <reason>` lines.
- Migrations are applied by hand today (runbook `docs/deployment.md` section 11). A merge that adds a migration deploys code ahead of its schema until someone runs that section.
- The API's SQL user `IIS APPPOOL\DMAuthApi` holds only `db_datareader`/`db_datawriter`. LocalSystem is a sysadmin of `.\SQLEXPRESS` (`infra/scripts/bootstrap-host.ps1:607`).
- Seven migrations exist, `InitialSchema` through `AddPasswordChangedAtToUsers`. EF Core 10.0.15 (`DMAuth.Infrastructure.csproj`). No local tool manifest exists, and developers install `dotnet-ef` globally (README, `eng/dev/setup.ps1`).
- Sources: the backlog rows on CI/CD migrations, on `$WarningPreference` in `deploy-dmauth.ps1`, and on checking the extracted package before mirroring (all three from 20261214-1744-vm-deploy-cicd). Gate 1 decisions D1–D10 are in `discussion.md`.

## Definition of done

1. `.config/dotnet-tools.json` pins `dotnet-ef` 10.0.15, and `dotnet tool restore` from the repository root makes `dotnet ef --version` print `10.0.15`.
2. `Package the API` restores the local tools and generates the idempotent migrations script after `Publish API`. Generation runs with `ASPNETCORE_ENVIRONMENT=Production` and `KeyVault__Enabled=false`, and no secret, user secret, Key Vault or Azure sign-in is read. Run in a scratch copy without user secrets, those steps exit 0 and produce a script with 8 `GO` batches and 7 migration ids.
3. The `api-package` artifact carries `dmauth-migrations.sql` beside `api.zip`. `Deploy the API to vm-shared` uploads it as its own blob `api/<sha>-<run id>-<attempt>.sql` in `deploy-packages` and outputs its URL and SHA-256.
4. The API Run Command passes `MigrationsUrl` and `MigrationsSha256` after the existing three parameters, with `--timeout-in-seconds 900` unchanged.
5. Every other part of `ci-cd.yml` is unchanged: `Build and Test`, both SPA jobs, the job headers, the action pins, and no `${{ }}` inside a `run:` script.
6. `deploy-dmauth.ps1` takes optional `MigrationsUrl`/`MigrationsSha256`. They are required and validated for `Target=Api` (https blob URL with no query string; 64 hex digits) and refused for `Target=Spa`. Every refusal is a single `[FAIL] parameters:` line that echoes no value.
7. For `Api` the script downloads the migrations script with the VM identity and checks its SHA-256 before anything is touched. A missing, empty or mismatched script fails `download` or `verify` and names the script.
8. The `migrations` step applies the script through `Invoke-MigrationScript(Path, ConnectionString, TimeoutSeconds)` and contract C1.8's batch rule: split on lines equal to `GO` (CRLF or LF), one SqlClient connection with `SET XACT_ABORT ON`, and a 300 s budget. Against scratch databases on `localhost\Dev`:
   - a fresh database gets 7 history rows;
   - a re-run is a no-op;
   - an LF copy works;
   - a failing migration is rolled back whole;
   - the budget stops a long batch and rolls it back;
   - no scratch database is left behind.
9. For `Api` the order is: `package` check, pool stop, `migrations`, mirror, pool start. On success the output has nine `[OK]` lines, `[OK] migrations (8 batches)` among them. A failed migration prints `[FAIL] migrations: batch <i> of <n> failed: ...; app pool DMAuthApi was started again`, and the site files are unchanged.
10. `$WarningPreference = 'SilentlyContinue'` sits on the line next to `$ProgressPreference`, and a cmdlet warning adds no `WARNING:` line to the output.
11. Before mirroring, a new `package` step checks the extract root: `DMAuth.Web.dll` and `web.config` for `Api`, `index.html` for `Spa`. Otherwise it prints `[FAIL] package: <missing file>`, and the pool, the database and the site folders are untouched. This holds for an empty zip with its correct hash too.
12. `deploy-dmauth.ps1` still parses under Windows PowerShell 5.1, stays ASCII only, writes only protocol lines, writes no IIS configuration, and holds no stored credential or SAS.
13. Runbook section 2 names the tool manifest. Section 11 restores the pinned tool, and now presents itself as the first-run and fallback route: it no longer says the workflow does not apply migrations.
14. Runbook sections 12, 13 and 16 describe where the script comes from, the new step order and `[OK]` lines, and the `[FAIL] package` and `[FAIL] migrations` rows. The step names the runbook cites exist in the script and the workflow, and the sections the change does not touch are byte-identical.
15. ADR-012 says `CI/CD` applies pending migrations on every API deploy, with runbook section 11 as the fallback. Every other ADR is unchanged.
16. `eng/dev/setup.ps1` runs `dotnet tool restore` before `dotnet ef` and fails cleanly if the restore fails. The README's prerequisites and manual step a use the tool manifest instead of a global install.
17. The live observation that the first push run's `Deploy the API to vm-shared` log shows `[OK] migrations (<n> batches)`, with the migrations in `__EFMigrationsHistory` on `.\SQLEXPRESS`, is carried to `.sir/backlog.md` as a human-check row at Gate 3. It is not a Gate 3 check (D9).
18. At Gate 3, the backlog row on CI/CD migrations is replaced by item 17's row. The rows on `$WarningPreference` and on the package check are deleted once items 10 and 11 hold (D2).
19. The session's commits change only the files the manifest's tasks own, and no file under `src/DMAuth.Infrastructure/Migrations/` changes.

## Scope

T1 changes the tool manifest and the workflow. T2 changes the deploy script. T3 updates the runbook and ADR-012. T4 updates the developer setup (README and `eng/dev/setup.ps1`). Contract C1 fixes the interfaces between them.

### Not in scope

- An EF migration bundle or migrating at API startup (D4).
- A new SQL login or role grant. The step runs as LocalSystem (D3).
- Pinning `Microsoft.EntityFrameworkCore.Design` in `DMAuth.Web.csproj`, which floats at `10.*` and today resolves 10.0.16.
- Observing the live deploy before Gate 3. Item 17 carries it to the backlog.

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| Can the script be generated on a CI runner with no user secrets or Key Vault? | Yes, after `Publish API`, with `--configuration Release --no-build`, `ASPNETCORE_ENVIRONMENT=Production` and `KeyVault__Enabled=false`. `Production` alone exits 1 with `Key Vault connection string cannot be empty.` | repo (measured) | Architect's scratch runs. The output was byte-identical across environments (SHA-256 `e2159126…`) on Windows, SDK 10.0.403; ubuntu was not measured |
| Shape of the generated script | UTF-8 with BOM; 8 lines exactly `GO`; 7 `BEGIN TRANSACTION`/`COMMIT` pairs; no `EXEC(`; no transaction spans two batches | repo (measured) | Contract C1.4 |
| Line endings of the script on the ubuntu runner | Probably LF. C1.8 accepts CRLF and LF, and T2 tests both | judgment | Contract C1.8, T2 criterion 28 |
| Does a failing migration roll back whole? | Only with `SET XACT_ABORT ON`. Without it, the failing migration's statements and history row commit | repo (measured) | Scratch databases on `localhost\Dev`, contract C1.8 |
| Migrations budget | 300 s for the whole step. Pool stop (150 s) + 300 + mirror + pool start (150 s) stays inside the Run Command's 900 s | judgment | Contract C1.8 |
| Does LocalSystem reach `.\SQLEXPRESS` as sysadmin? | Yes | repo | `infra/scripts/bootstrap-host.ps1:607`, `/SQLSYSADMINACCOUNTS="BUILTIN\Administrators" "NT AUTHORITY\SYSTEM"` |
| Does `dotnet-ef` 10.0.15 exist, and does the pin hold? | It exists on NuGet. The pin is kept (D7) to match `DMAuth.Infrastructure.csproj`. The tools print `tools version '10.0.15' is older than that of the runtime '10.0.16'` and exit 0 with identical output; the warning is expected | repo (measured) | NuGet listing; `src/DMAuth.Web/DMAuth.Web.csproj:9` floats Design at `10.*` |
| What happens to `dotnet ef` once the manifest exists? | It exits 1 with `Run "dotnet tool restore"` until restored, even with a global tool installed. Hence T4 | repo (measured) | Architect's scratch run with an unrestored pin |
| How is the live first-push observation (item 17) routed? | As a backlog human-check row. The closeout's wait ends at the merge, before the push-triggered run starts | repo | Lesson on PR-mode observations; `CI/CD`'s `on: push` |
| Can the tasks run concurrently? | Yes for T1, T2 and T4. No task builds in the worktree (T1 builds in a scratch copy), and only T2 uses `localhost\Dev`, with random-suffix scratch databases. T3 runs after T1 and T2 because it reads their files | judgment | Architect's build-concurrency answer |
| Where do injected defects go? | Only into scratch copies, never a worktree file. T2 names at least four | judgment | T2 criterion 35 |

## Contracts

- [C1 — Migrations in the API deploy](contracts/C1-migrations-deploy.md): the tool pin, the script's generation and staging, the deploy-script parameters, step order and output lines, and the SQL batch rule.

## Open questions

None.
