# C1 — Migrations in the API deploy: tool pin, script staging, deploy-script interface, SQL batch rule

Boundary between T1 (writes `.config/dotnet-tools.json` and `.github/workflows/ci-cd.yml`), T2 (writes
`infra/scripts/deploy-dmauth.ps1`), T3 (runbook and ADR-012, which cite these names) and T4 (developer setup, which
uses the tool manifest). Declarations only; the owning task writes the file, every other task cites it verbatim.

Measured at `04ce329` (the session's startRef) in the architect's scratch copy unless stated otherwise. This contract
extends contract C1.9 of session 20261214-1744-vm-deploy-cicd (the deploy script's protocol) and C1.3-C1.4 of
session 20261215-1739-merge-gated-deploy (the `CI/CD` jobs); everything those sections declare and this one does not
change still holds.

## C1.1 Files and owners

| File | Owner | Change |
|---|---|---|
| `.config/dotnet-tools.json` | T1 | new (C1.2) |
| `.github/workflows/ci-cd.yml` | T1 | `Package the API` and `Deploy the API to vm-shared` change (C1.3-C1.5); every other job unchanged |
| `infra/scripts/deploy-dmauth.ps1` | T2 | two parameters, the `package` and `migrations` steps, `$WarningPreference` (C1.6-C1.9) |
| `docs/deployment.md`, `docs/architecture-decisions.md` | T3 | sections 2, 11, 12, 13, 16 and ADR-012's migrations consequence (C1.10) |
| `README.md`, `eng/dev/setup.ps1` | T4 | the developer route to `dotnet-ef` through the tool manifest |

## C1.2 Local tool manifest `.config/dotnet-tools.json` (owner T1; consumers: T1's workflow, T3 section 11, T4)

Parsed as JSON, the file equals:

```json
{"version": 1, "isRoot": true, "tools": {"dotnet-ef": {"version": "10.0.15", "commands": ["dotnet-ef"], "rollForward": false}}}
```

This is the object `dotnet tool install dotnet-ef --version 10.0.15` wrote into a manifest from `dotnet new
tool-manifest` (SDK 10.0.403), key order aside. `dotnet tool restore` from the repository root restores it, after which
`dotnet ef --version` prints `10.0.15` (measured; the same command at the base prints `10.0.3`, the machine's global
tool).

Consequence every consumer must handle: once this file exists, `dotnet ef` run anywhere under the repository root fails
with exit code 1 and `Run "dotnet tool restore" to make the "dotnet-ef" command available.` until the tool is restored,
even when a global `dotnet-ef` is installed (measured with a manifest pinning a version absent from the NuGet cache).

## C1.3 Generating the script in `Package the API` (owner T1)

Steps of job `package-api`, in this order. Steps marked "unchanged" keep their exact YAML.

| # | Step `name:` | Content |
|---|---|---|
| 1 | (unnamed checkout) | unchanged |
| 2 | `Set up .NET` | unchanged |
| 3 | `Publish API` | unchanged |
| 4 | `Restore the .NET local tools` | `run: dotnet tool restore` |
| 5 | `Generate the migrations script` | `env:` exactly `ASPNETCORE_ENVIRONMENT: Production` and `KeyVault__Enabled: 'false'`; `run:` contains the command below, then `test -s "$RUNNER_TEMP/dmauth-migrations.sql"` |
| 6 | `Zip the publish output with its files at the archive root` | unchanged |
| 7 | `Upload the package for the deploy job` | artifact `api-package`, `path:` the two lines `${{ runner.temp }}/api.zip` and `${{ runner.temp }}/dmauth-migrations.sql`; `if-no-files-found: error`, `retention-days: 1` unchanged |

Generation command (one line in the YAML or continued with `\`, same tokens):

```
dotnet ef migrations script --idempotent --project src/DMAuth.Infrastructure --startup-project src/DMAuth.Web --configuration Release --no-build --output "$RUNNER_TEMP/dmauth-migrations.sql"
```

Why each part:

- `--no-build --configuration Release`: `Publish API` has already built `src/DMAuth.Web` in Release into its
  `bin/Release/net10.0`, so the script comes from the build that was published. Measured: after a fresh `dotnet publish
  -c Release -o <dir>` the command exits 0. Without any restore it fails (`NETSDK1004: Assets file ... not found`), so
  it cannot run before `Publish API`.
- `ASPNETCORE_ENVIRONMENT: Production` and `KeyVault__Enabled: 'false'`: the tools build the app's host from
  `Program.cs` (no `IDesignTimeDbContextFactory` exists). Left alone they use environment `Development` (verbose output
  `Using environment 'Development'.`), which loads `appsettings.Development.json` and the user secrets of
  `src/DMAuth.Web`. With these two values the host reads only `appsettings.json`, `appsettings.Production.json` and the
  environment, so the two values fully decide what the tools see. `Production` alone fails (`Key Vault connection
  string cannot be empty.`, exit 1); with `KeyVault__Enabled=false` it exits 0 and prints `Using environment
  'Production'.` No connection string is set or needed: generating a script opens no database connection, and an empty
  `ConnectionStrings:DmAuth` is accepted. No secret, user secret, Key Vault or Azure sign-in is read.
- Determinism, measured: the script from the Production run, from a Development run with no user secrets (`APPDATA`
  pointed at an empty folder), and from a Development run with the developer's user secrets are byte-identical
  (SHA-256 `e215912679d3fe87221db7fef9125f079b57e8503e9a58d496ecfdc389976c97` on Windows).
- The tools print `The Entity Framework tools version '10.0.15' is older than that of the runtime '10.0.16'.` and exit
  0: `src/DMAuth.Web/DMAuth.Web.csproj:9` references `Microsoft.EntityFrameworkCore.Design` at `10.*`, which resolves
  EF Core 10.0.16 in the startup project while `DMAuth.Infrastructure.csproj` pins 10.0.15. The warning is expected
  and is not a failure. The script records the runtime's version (`N'10.0.16'` today) in `__EFMigrationsHistory`.

## C1.4 The script as generated (consumers: T2's batch rule C1.8, T3)

Measured on the 7 migrations at the base (`20260218234932_InitialSchema` through
`20261208185525_AddPasswordChangedAtToUsers`):

- UTF-8 with a byte-order mark; 360 lines, CRLF on Windows. The line ending on the ubuntu runner was not measured;
  C1.8 accepts both.
- 8 lines that are exactly `GO`, each closing a batch; the file ends with `GO` and a line break, so there are 8 batches.
- Batch 1 creates `__EFMigrationsHistory` when absent, outside any transaction.
- Batches 2-8 hold one migration each: `BEGIN TRANSACTION;`, statements each guarded by `IF NOT EXISTS (SELECT * FROM
  [__EFMigrationsHistory] WHERE [MigrationId] = N'<id>')`, the history insert, `COMMIT;`. No transaction spans two
  batches.
- No `EXEC(` and no other `GO` form (`GO <n>`, lowercase, indented) appears.

## C1.5 Staging and the Run Command call in `Deploy the API to vm-shared` (owner T1; callee T2)

Steps of job `deploy-api` keep their names and order. `Check out the commit being deployed`, `Download the package`,
`Sign in to Azure` and `Check the deploy script's outcome` are unchanged. `Download the package` (artifact
`api-package` into `${{ runner.temp }}/package`) now yields `api.zip` and `dmauth-migrations.sql` there.

`Upload the package to staging storage` (`id: upload`):

| Item | Value |
|---|---|
| `env:` | `PACKAGE_PATH: ${{ runner.temp }}/package/api.zip` (unchanged), `MIGRATIONS_PATH: ${{ runner.temp }}/package/dmauth-migrations.sql` |
| Package blob | `api/${GITHUB_SHA}-${GITHUB_RUN_ID}-${GITHUB_RUN_ATTEMPT}.zip` (unchanged) |
| Script blob | `api/${GITHUB_SHA}-${GITHUB_RUN_ID}-${GITHUB_RUN_ATTEMPT}.sql`, uploaded with the same `az storage blob upload --auth-mode login --account-name stdmauthdeploy --container-name deploy-packages ... --only-show-errors --output none` form |
| Step outputs | `package-url`, `package-sha256` (unchanged), `migrations-url` = `https://stdmauthdeploy.blob.core.windows.net/deploy-packages/<script blob>`, `migrations-sha256` = lowercase hex SHA-256 of the uploaded script (`sha256sum` of `MIGRATIONS_PATH`) |

The container's lifecycle rule (`infra/modules/dmauth-deploy-storage.bicep:69`, prefix `deploy-packages/`) deletes the
script blob after 7 days like the package. The API zip, its blob and the `/MIR` of the API site are unchanged (D5).

`Run the deploy script on vm-shared`: `env:` adds `MIGRATIONS_URL: ${{ steps.upload.outputs.migrations-url }}` and
`MIGRATIONS_SHA256: ${{ steps.upload.outputs.migrations-sha256 }}`. The `--parameters` argument is exactly these five
tokens, in this order:

```
Target=Api "PackageUrl=$PACKAGE_URL" "PackageSha256=$PACKAGE_SHA256" "MigrationsUrl=$MIGRATIONS_URL" "MigrationsSha256=$MIGRATIONS_SHA256"
```

Every other argument is unchanged (`--timeout-in-seconds 900` included). No `${{ }}` expression appears inside any
`run:` script; values reach scripts through `env:`. `Deploy the SPA to vm-shared` is unchanged and passes no migrations
parameter.

## C1.6 Deploy-script parameters (owner T2; caller T1 through C1.5)

| Name | Type | Mandatory attribute | Valid values (checked in step `parameters`) |
|---|---|---|---|
| `Target` | `[string]` | yes | unchanged: `Api` or `Spa`, ordinal |
| `PackageUrl` | `[string]` | yes | unchanged |
| `PackageSha256` | `[string]` | yes | unchanged |
| `MigrationsUrl` | `[string]` | no | Target `Api`: required, under the same rules as `PackageUrl` (absolute `https`, host ends in `.blob.core.windows.net`, no query string, no user information). Target `Spa`: must be empty or absent |
| `MigrationsSha256` | `[string]` | no | Target `Api`: required, exactly 64 hexadecimal characters. Target `Spa`: must be empty or absent |

Not mandatory so that the SPA call (C1.5) is unchanged; the `parameters` step enforces the Api requirement. Parameter
values are never echoed, as today.

## C1.7 Steps and output lines (owner T2; consumers T1's outcome step, T3)

The protocol of the precedent C1.9 holds: one `[OK] <step>` line (optionally `[OK] <step> (<detail>)`) per completed
step, one `[FAIL] <step>: <reason>` line and exit 1 on failure, `[OK] deploy-dmauth` and exit 0 at the end, nothing
else on the output (no `WARNING:` line either: `$WarningPreference = 'SilentlyContinue'` is set on the line next to
`$ProgressPreference`).

| Target | Steps, in order |
|---|---|
| `Api` | `parameters`, `startup`, `download`, `verify`, `extract`, `package`, `migrations`, `api site`, `deploy-dmauth` |
| `Spa` | `parameters`, `startup`, `download`, `verify`, `extract`, `package`, `spa site`, `deploy-dmauth` |

| Step | Effect | `[FAIL]` when |
|---|---|---|
| `download` | as before; for `Api` also fetches `MigrationsUrl` with the same IMDS token and headers into `migrations.sql` in the staging folder | either request fails, or either file is absent or empty; the reason says which file |
| `verify` | as before; for `Api` also compares the script's SHA-256 with `MigrationsSha256` (`[string]::Equals(..., OrdinalIgnoreCase)`) | either digest differs; the reason says which file |
| `package` (new) | checks the extract root: `Api` needs the files `DMAuth.Web.dll` and `web.config`; `Spa` needs the file `index.html`. Runs before the pool or any site folder is touched | a required file is missing; the reason names it |
| `migrations` (new, `Api` only) | runs after the `DMAuthApi` pool has stopped and before the site is mirrored; applies the script by C1.8; `[OK] migrations (<n> batches)` | C1.8 fails; the reason is C1.8's |
| `api site` | stops the pool (before `migrations`), mirrors, starts the pool (after `migrations`) | the stop, the copy or the start fails |

Because the pool stop belongs to `api site` but `migrations` runs between the stop and the mirror, the `[OK]
migrations` line comes before `[OK] api site`. A failed `migrations` goes through the existing failure path: the pool
was stopped and not started, so starting it is attempted first and the reason ends `; app pool DMAuthApi was started
again` (or `; starting app pool DMAuthApi again also failed: ...`). The site folder is untouched, so the pool restarts
on the old code.

## C1.8 Applying the script (owner T2; consumer T3)

- Read the file as UTF-8; a byte-order mark is not part of the first batch.
- Split into lines on CRLF or LF. A line whose text, with leading and trailing white space removed, equals `GO`
  (ordinal, case-insensitive) ends the current batch and is not sent. A batch that is empty or only white space is
  skipped. Text after the last `GO` is a final batch. A file with no batch fails: `the migrations script holds no batch`.
- One `System.Data.SqlClient.SqlConnection` for the whole script, with exactly this connection string (one literal in
  the file):

  ```
  Server=.\SQLEXPRESS;Database=DMAuth;Integrated Security=SSPI;TrustServerCertificate=True;Connect Timeout=60;Pooling=False
  ```

  Windows authentication as LocalSystem, a sysadmin of `.\SQLEXPRESS` (`infra/scripts/bootstrap-host.ps1:607`, `/SQLSYSADMINACCOUNTS="BUILTIN\Administrators" "NT AUTHORITY\SYSTEM"`; D3).
  `Pooling=False` makes disposing the connection end the session, so the server rolls back any open transaction.
- On that connection, `SET XACT_ABORT ON;` is executed first, then each batch in file order. Measured on scratch
  databases on `localhost\Dev`: with it, a runtime error inside a migration's batch rolls that migration back entirely
  (history 6 rows, the migration's column absent); without it the same script commits the failing migration's
  statements and history row (history 7 rows, column present).
- Budget: the step as a whole has 300 seconds. Before each batch the remaining whole seconds, rounded up, become that
  command's `CommandTimeout`; when fewer than 1 remain the batch is not sent. Bound after the pool stops: 150 s (stop) +
  300 s (migrations) + the mirror + 150 s (start), inside the Run Command's 900 s.
- Failure reasons, one line each (the existing failure path joins line breaks with spaces):
  - `batch <i> of <n> failed: <message>`, where `<message>` is the innermost exception's message cut to at most 1000
    characters;
  - `batch <i> of <n> not started: the 300-second budget is spent`;
  - `the migrations script holds no batch`.
- What a failure leaves: every migration in a batch before the failing one stays applied (each committed in its own
  transaction); the failing migration is rolled back; later ones are not attempted. A re-run applies whatever is still
  missing, because the script is idempotent.

## C1.9 Guarantees callers rely on (owner T2)

- Everything in the precedent C1.9 "Guarantees" list still holds (no IIS configuration written, the SPA `web.config`
  never written, the pool start attempted after any failure once stopped, no stored credential or SAS).
- The `package` and `migrations` steps never write under `C:\inetpub\dmauth`.
- A run whose `package`, `verify` or `download` step fails leaves the site folders and the pool as they were.
- The file stays ASCII only and parses under Windows PowerShell 5.1.

## C1.10 Runbook anchors (owner T3)

Headings keep their text: `## 11. Apply the database migrations`, `## 12. Deploy the API with the CI/CD workflow`,
`## 13. Deploy the SPA with the CI/CD workflow`, `## 16. Re-running and day-to-day operation`. Section 12's failure
table gains the rows `` `[FAIL] package` `` and `` `[FAIL] migrations` ``.

## C1.11 Error cases (summary)

| Case | Outcome |
|---|---|
| `Target=Api` without `MigrationsUrl` or `MigrationsSha256`, or with an invalid one | `[FAIL] parameters: ...`, exit 1, nothing touched |
| `Target=Spa` with either migrations parameter non-empty | `[FAIL] parameters: ...`, exit 1 |
| Script blob missing, unreadable or empty | `[FAIL] download: ...` naming the migrations script; pool and sites untouched |
| Script digest mismatch | `[FAIL] verify: ...` naming the migrations script; pool and sites untouched |
| Extract lacks `DMAuth.Web.dll` or `web.config` (Api) / `index.html` (Spa), an empty zip included | `[FAIL] package: ...`; pool and sites untouched (backlog row on the package check) |
| `.\SQLEXPRESS` or database `DMAuth` unreachable | `[FAIL] migrations: ...` with the SqlClient message; pool restarted on the old code |
| A batch fails | `[FAIL] migrations: batch <i> of <n> failed: ...; app pool DMAuthApi was started again`; earlier migrations stay, the failing one rolls back |
| Budget spent | `[FAIL] migrations: batch <i> of <n> failed: <timeout message>` or `... not started: ...`; the running migration rolls back |
| The `Generate the migrations script` step cannot build the host (a configuration change that throws before `Build()` in Production with Key Vault off) | the step fails, `Package the API` fails, nothing of the API deploys; the SPA jobs are unaffected |
| Developer runs `dotnet ef` in the repository before `dotnet tool restore` | exit 1 with `Run "dotnet tool restore" ...` (C1.2); `eng/dev/setup.ps1` restores first (T4) |

## Assumptions

- A1 (repo, measured): the generation command, its environment and determinism as stated in C1.3, on Windows with SDK
  10.0.403. The ubuntu runner was not measured; the same SDK feature band and the same `appsettings` files apply.
- A2 (judgment): the runner writes the script with LF line endings; C1.8 accepts CRLF and LF, both measured.
- A3 (repo): LocalSystem is a sysadmin of `.\SQLEXPRESS` (`infra/scripts/bootstrap-host.ps1:607`, `/SQLSYSADMINACCOUNTS="BUILTIN\Administrators" "NT AUTHORITY\SYSTEM"`) and reaches it through
  System.Data.SqlClient (`infra/scripts/bootstrap-dmauth.ps1:479`), as D3 states.
- A4 (judgment): 300 seconds is enough for any migration this project ships; a longer one fails with the pool restarted
  and is applied through runbook section 11.
