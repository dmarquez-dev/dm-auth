# Local SQL development on localhost\Dev

Run the DM Auth stack locally against the SQL Server named instance `localhost\Dev` (Windows
authentication, database `DMAuth`), as DM Fitness does, so local development needs no Azure
resource and the Azure dev database (and the dev Key Vault) can be retired to cut cost. The
session also clears the open backlog rows about local setup that this change absorbs.

## Context

PR mode · gh ready. No `CLAUDE.md` or auto-memory line overrides the PR closeout (preflight at
`e4251c1` printed `claudeMd: []`, `memory: []`).

The user is getting DM Auth ready for external integration and asked for local dev to use
`localhost\Dev` "like DM Fitness does", either as this session or as a backlog row; Gate 1 made it
this session.

What exists at base `e4251c1`:

- `src/DMAuth.Web/appsettings.Development.json:2-6` sets `ConnectionStrings:DmAuth` to `""` and
  `ConnectionStrings:KeyVault` to `https://kv-dmauth-dev.vault.azure.net/`.
- `src/DMAuth.Web/Program.cs:25-36` reads `KeyVault:Enabled` (default `true`; `appsettings.json:8-10`
  sets it `true`), throws when `ConnectionStrings:KeyVault` is empty, and calls `AddAzureKeyVault`
  after the JSON files and user secrets, so a vault secret overrides any local value. In Development
  today the dev vault supplies `ConnectionStrings--DmAuth` (the Azure dev SQL database),
  `Jwt--RsaPrivateKeyPem`, and the Application Insights connection string.
- `Jwt:RsaPrivateKeyPem` is required at startup: `SigningKeyProvider.cs:33` and
  `TokenService.cs:36` call `rsa.ImportFromPem` on it; `appsettings.json:16` sets it `null`.
- `eng/dev/setup.ps1` reads `ConnectionStrings--DmAuth` from a `-VaultName` vault, runs
  `dotnet ef database update`, and always runs `eng/dev/seed-data.sql` through `Invoke-Sqlcmd`.
- `eng/dev/docker-compose.yml` runs SQL Server 2022 on `localhost,1433` (README Option C; ADR-009
  at `docs/architecture-decisions.md:217`).
- `README.md` § 3 "Set Up the Development Environment" (from line 46) offers Option A (setup script
  against the Azure dev DB), Option B (manual, Azure dev DB) and Option C (Docker, user secret
  `ConnectionStrings:DmAuthConnection`, the wrong key name).
- Tests do not need SQL Server: `tests/DMAuth.Tests.Integration/Common/IntegrationTestFactory.cs:72`
  uses EF InMemory and sets `KeyVault:Enabled` false (`:52`);
  `tests/DMAuth.Tests.Integration/Persistence/PersistenceTestDatabase.cs:72-77` uses InMemory and
  SQLite.

DM Fitness precedent (sibling repo `C:\Users\dmarq\Development\Repos\dm-fitness`):
`src/DMFitness.Web/appsettings.Development.json:9` sets
`Server=localhost\\Dev;Database=DMFitness;Trusted_Connection=True;TrustServerCertificate=True`
and `:11-13` sets `KeyVault:Required` to `false`; its README § Database migrates with
`dotnet ef database update ... --connection "Server=localhost\Dev;..."`. DM Fitness's spec
(`20261202-2126-exercise-catalog`) records that under Git Bash the server name must be quoted
(`'localhost\Dev'`) or the backslash is dropped.

Backlog rows this session absorbs (line numbers of `.sir/backlog.md` at `e4251c1`):

- 21 — bind the compose port to loopback (RP-012): retired by deleting the compose file.
- 22 — guard `setup.ps1` against non-dev vaults and require `-Seed` (RP-014).
- 123 — pin the compose image tag and require `SA_PASSWORD` (compose hygiene): retired with the
  compose file.
- 124 — make `seed-data.sql` idempotent with `IF NOT EXISTS` guards.
- 125 — reconcile the README's PowerShell prerequisite with `setup.ps1` (RP-016).
- 127 — README vault name `dmauth-dev` vs `kv-dmauth-dev` (RP-018): the vault commands go away.
- 128 — README client id `test_client` vs `dmauth_test_client` (RP-019).
- 129 — Option C / ADR-009 claim Azure is not needed while Key Vault still overrides (RP-021).

## Decisions

- Track: **Standard** (Gate 1, user).
- Branch: `chore/local-sql-dev` (`branchType` `chore`).
- Dev connection string: `ConnectionStrings:DmAuth` in `appsettings.Development.json` is
  `Server=localhost\\Dev;Database=DMAuth;Trusted_Connection=True;TrustServerCertificate=True`
  (JSON-escaped backslash). It carries no secret (Windows auth), so committing it does not break
  the "secrets are null in appsettings" convention; `appsettings.json` and
  `appsettings.Production.json` are not touched.
- **E1 (Gate 1, user): Key Vault is off in Development.** `appsettings.Development.json` sets
  `KeyVault:Enabled` to `false` (DM Fitness sets `KeyVault:Required` false) and drops the dev vault
  URI. The JWT signing key comes from .NET user secrets on `src/DMAuth.Web`
  (`Jwt:RsaPrivateKeyPem`); `setup.ps1` generates an RSA private key PEM and stores it there when
  none is set. Application Insights is not configured locally (its connection string stays `""`,
  which `Program.cs:44-49` already tolerates). The local stack then needs no `az login`. Recorded
  as escalation E1, reason `expensive-to-reverse`, options: (1) Key Vault off in Development —
  chosen; (2) keep the dev vault for the signing key and delete its `ConnectionStrings--DmAuth`
  secret.
- Whether `Program.cs` itself changes is the spec phase's call: config alone may suffice, since the
  integration test host already proves `KeyVault:Enabled=false` skips the vault. Production
  behaviour (vault on by default, throw on empty URI) must not change.
- `eng/dev/setup.ps1` is rewritten for `localhost\Dev`: no vault read and no `-VaultName`;
  migrate with `dotnet ef database update --project src/DMAuth.Infrastructure --startup-project
  src/DMAuth.Web` against the localhost\Dev connection string; ensure the signing-key user secret;
  seed only behind an explicit `-Seed` switch; declare its PowerShell version with `#Requires`
  matching the README. Because the script no longer reads any vault, row 22's production-vault
  risk is closed by construction.
- `eng/dev/seed-data.sql` gets `IF NOT EXISTS` guards so a second run succeeds (row 124), and the
  README names the seeded client `dmauth_test_client` (row 128).
- Default (Gate 1, not rejected): `eng/dev/docker-compose.yml` is deleted, and README Options A, B
  and C are replaced by one localhost\Dev path; ADR-009 is rewritten (or superseded by a new ADR)
  to record localhost\Dev, and ADR-008 notes Key Vault is off in Development.
- Default (Gate 1, not rejected): decommissioning the Azure dev SQL database and `kv-dmauth-dev`
  is the user's manual step after merge; the session changes no Azure resource. The README may say
  so.
- Default (Gate 1, not rejected): the integration and unit tests are unchanged.
- The eight absorbed backlog rows (21, 22, 123, 124, 125, 127, 128, 129) are removed from
  `.sir/backlog.md` at Gate 3 once their work is verified.
- The lesson at `.sir/lessons.md:11` (dev database lagging migrations behind `kv-dmauth-dev`)
  describes the setup this session retires; review may flag it for the next tend.
- Human check (Gate 1): on the user's machine, run `setup.ps1` (with `-Seed`) against
  `localhost\Dev`, start the API and the SPA, and sign in as the seeded user.
- Agent models: opus for implementers, architect and reviewer; haiku for `sir-git`.
