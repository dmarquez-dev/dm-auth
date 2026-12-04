# Local SQL development on localhost\Dev

Run DM Auth locally against the SQL Server named instance `localhost\Dev` (Windows authentication,
database `DMAuth`) with Key Vault off in Development, so local work needs no Azure resource.

## Context

At base `e4251c1`, Development reads its connection string, JWT signing key and Application
Insights string from the `kv-dmauth-dev` vault (`Program.cs:25-37` adds the vault after user
secrets, so its values win), `eng/dev/setup.ps1` pulls `ConnectionStrings--DmAuth` from a
`-VaultName` vault and always seeds, `eng/dev/seed-data.sql` fails on a second run, and the README
offers three setup options (Azure script, Azure manual, Docker) with several stale details. DM Fitness
already runs on `localhost\Dev`. This session moves DM Auth to the same shape so the Azure dev SQL
database and `kv-dmauth-dev` can be retired, and closes eight backlog rows about local setup (see
`discussion.md`).

## Definition of done

- [ ] D1. `src/DMAuth.Web/appsettings.Development.json` sets `ConnectionStrings:DmAuth` to
  `Server=localhost\Dev;Database=DMAuth;Trusted_Connection=True;TrustServerCertificate=True`, sets
  `KeyVault:Enabled` to `false`, and no longer contains `kv-dmauth-dev`; `appsettings.json` and
  `appsettings.Production.json` are unchanged.
- [ ] D2. `src/DMAuth.Web/Program.cs` is unchanged, and the full .NET suite still passes (318 unit,
  179 integration) with one test changed: by E2/A1, `ProgramTests`' empty-vault-URI test runs its
  host in Production, the environment that still leaves `KeyVault:Enabled` unset.
- [ ] D3. `eng/dev/setup.ps1` declares `#Requires -Version 7.1`, takes `-Server` (default
  `localhost\Dev`), `-Database` (default `DMAuth`) and `-Seed`; calls no `az` and reads no vault;
  migrates with `dotnet ef database update ... --connection`; ensures the `Jwt:RsaPrivateKeyPem` user
  secret without ever printing it; seeds only under `-Seed`; a failing step exits 1 naming the step.
- [ ] D4. `eng/dev/seed-data.sql` guards both inserts with `IF NOT EXISTS`, so a second run succeeds,
  and seeds the same user and client as before.
- [ ] D5. `eng/dev/docker-compose.yml` is deleted.
- [ ] D6. README § 3 gives one localhost\Dev path (script with `-Seed`, plus the manual
  equivalent), names `dmauth_test_client`, carries no vault, Azure CLI or Docker instructions, states
  PowerShell 7.1+ with the true reason, says Development runs without Key Vault, and says retiring
  the Azure dev database and `kv-dmauth-dev` is a manual step. The README also names the vault
  setting `Program.cs:28` actually reads, `ConnectionStrings:KeyVault` /
  `ConnectionStrings__KeyVault`, in place of `KeyVault:VaultUri` (Gate 2 decision D3).
- [ ] D7. `docs/architecture-decisions.md` adds ADR-010 (localhost\Dev, Windows auth, Key Vault off in
  Development), marks ADR-009 `Superseded by ADR-010`, and ADR-008 notes Development and where the
  signing key comes from locally.
- [ ] D8. Backlog rows 21, 22, 123, 124, 125, 127, 128 and 129 (line numbers at `e4251c1`) are removed
  from `.sir/backlog.md` at Gate 3, and no other row is removed by this item.
- [ ] D9. Human check: on the user's machine, `.\eng\dev\setup.ps1 -Seed` against `localhost\Dev`
  creates and seeds `DMAuth`; the API (`dotnet run --project src/DMAuth.Web --launch-profile https`)
  and the SPA start; signing in as `test@example.com` succeeds. No `az login` is needed.
- [ ] D10. `setup.ps1` is run end to end against a throwaway `DMAuth_SirCheck` database on
  `localhost\Dev` (without `-Seed`, then with `-Seed` twice), every run exits 0, the seed is
  idempotent, the base seed fails on the same data, and the database is dropped afterwards; the
  `DMAuth` database and the real user-secrets store are untouched.

## Scope

T1 changes the Development config, `setup.ps1`, `seed-data.sql` and deletes the compose file. T2
rewrites README § 3 and the related prerequisite, configuration and tree lines, and the ADRs.

### Not in scope

- `Program.cs`, `appsettings.json`, `appsettings.Production.json` and every test file but
  `ProgramTests.cs`, which T1 owns by E2/A1 for one environment line (D1, D2 carry the checks).
- The client (`src/DMAuth.Client`).
- Any Azure resource: deleting the Azure dev SQL database and `kv-dmauth-dev` is the user's manual
  step after merge.
- `.sir/lessons.md:11` (the dev database behind `kv-dmauth-dev` lagging migrations) describes the
  setup this session retires; Gate 3 flags it for the next tend.

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| Does `Program.cs` need to change? | No: `KeyVault:Enabled=false` in Development skips the vault | repo | `Program.cs:25-37`; the integration host sets the same key (`IntegrationTestFactory.cs:52`) |
| Is the signing key read when the host is built (which would break `dotnet ef` before the key exists)? | No: it is read by the JWT options and the signing-key service, lazily | repo | `Program.cs:115-122` |
| PowerShell minimum for `setup.ps1` | 7.1 (the script uses `RSA.ExportRSAPrivateKeyPem`, .NET 5; PowerShell 7.1 is built on .NET 5) | external | Microsoft Learn, PowerShell/.NET version mapping |
| Which environment does `dotnet ef` run the host in? | Development (no design-time factory), so the vault is skipped | judgment | no `IDesignTimeDbContextFactory` under `src/`; D10 run 1 proves it |
| Agent for the config/script task | `sir-backend-engineer` (backend discipline holds the config and secret rules) | repo | `disciplines/backend.md:30`, `:41`, `:286` |
| ADR-009: rewrite or supersede? | Supersede with a new ADR-010; ADR-009 kept with status `Superseded by ADR-010` | judgment | every ADR in the file is `Accepted`; superseding keeps the history |
| How D10 avoids the user's real user-secrets store | Runs with `$env:APPDATA` redirected to a scratch directory; `dotnet user-secrets` follows it | repo | architect probe in scratch; real store already holds a `Jwt:RsaPrivateKeyPem` (count only, value not read) |
| Throwaway database name | `DMAuth_SirCheck`; neither it nor `DMAuth` exists on `localhost\Dev` today | repo | `sqlcmd -S localhost\Dev -E` listing `name LIKE 'DMAuth%'` returned no rows |
| Do API log files land in git? | No: `[Ll]ogs/` is ignored | repo | `.gitignore:33` |
| Build concurrency | Only T1 builds (`dotnet build`, `dotnet test`, `dotnet ef`); T2 edits docs and runs only grep/sed, so the two run in parallel | repo | manifest `owns`; no shared build tree |
| Injected defects | None in the shared tree; T1's red step runs a copy of the base seed against the throwaway database only | judgment | T1 D10 criteria |

## Contracts

- [`contracts/setup-script.md`](contracts/setup-script.md): `setup.ps1`'s version requirement,
  parameters, connection string, invocation forms and steps, which T1 builds and T2 documents.

## Open questions

None.
