# Data Protection hardening

Encrypt the ASP.NET Core Data Protection key ring at rest with a Key Vault key, give it an explicit
application name, and make missing JWT and OAuth settings fail the API at startup instead of on the
first token request. This session closes backlog rows IW-006 (`.sir/backlog.md:10`) and IW-015
(`.sir/backlog.md:64`) as part of the work to get DM Auth ready for external integration.

## Context

- PR mode · gh ready (preflight at base `main` 0ec43cb). No CLAUDE.md or auto-memory line overrides the PR closeout.
- `src/DMAuth.Infrastructure/DependencyInjection.cs:54-55` registers `services.AddDataProtection().PersistKeysToDbContext<DmAuthDbContext>()`
  and sets no encryptor and no application name. The key ring is plain XML in the `DataProtectionKeys` table, so anyone who can read
  that table can forge or decrypt the `dm_auth_session` cookie. ASP.NET Core logs "No XML encryptor configured" for this setup.
- `DependencyInjection.cs:60` and `:64` bind `JwtSettings` and `OAuthSettings` with `services.Configure<T>(...)`, which does no validation.
  `Jwt:RsaPrivateKeyPem` is `null` in every appsettings file, and the first consumer (`SigningKeyProvider` / `TokenService`) is resolved lazily,
  so a missing key fails only on the first request that needs a token.
- Precedent for validated settings: `src/DMAuth.Web/Program.cs:99-105` registers `ClientSettings` with
  `AddOptions<ClientSettings>().Bind(...).Validate(predicate, message).ValidateOnStart()`.
- Key Vault bootstrap: `Program.cs:27-39` reads `KeyVault:Enabled` (default true), takes the vault URI from
  `GetConnectionString("KeyVault")` and adds it with `new DefaultAzureCredential()`. `appsettings.Development.json` sets `KeyVault:Enabled`
  to false, and the integration test host turns it off too (see `.sir/lessons.md` lines 9 and 20 on testing these switches).
- `src/DMAuth.Infrastructure/DMAuth.Infrastructure.csproj` references `Microsoft.AspNetCore.DataProtection.EntityFrameworkCore` 10.0.15;
  `src/DMAuth.Web/DMAuth.Web.csproj` references `Azure.Extensions.AspNetCore.Configuration.Secrets` 1.3.2. Neither references
  `Azure.Extensions.AspNetCore.DataProtection.Keys`.
- Merging to `main` deploys the API to production (GitHub Actions), so an Azure prerequisite this change needs must exist before the PR merges.

## Decisions

- D1 (Gate 1): Track Standard.
- D2 (Gate 1, E1, escalation `expensive-to-reverse`): production encrypts the key ring with an RSA key in the existing Key Vault, via
  `ProtectKeysWithAzureKeyVault` from `Azure.Extensions.AspNetCore.DataProtection.Keys`, using `DefaultAzureCredential` as the bootstrap does.
  The user creates the key and grants the API's managed identity the "Key Vault Crypto Service Encryption User" role on it before the PR merges;
  Gate 3 hands over the `az` commands. Options rejected: a Key Vault certificate via `ProtectKeysWithCertificate`; deferring encryption.
- D3 (default accepted at Gate 1): application name `DMAuth` via `SetApplicationName`, in every environment. Existing cookies and antiforgery
  tokens become unreadable once, so every signed-in user signs in again after the deploy.
- D4 (default accepted): the encryptor is applied only when `KeyVault:Enabled` is true. Local development and the integration test host,
  which set it false, keep unencrypted keys.
- D5 (default accepted): existing key-ring rows are not rewritten. Keys already stored stay plain XML until they expire (90 days by default),
  and new keys are created encrypted.
- D6 (default accepted): `JwtSettings` and `OAuthSettings` are registered with `AddOptions<T>().Bind(...).Validate(predicate, message).ValidateOnStart()`,
  the shape `ClientSettings` uses at `Program.cs:99-105`, with one message per required value. An unset `Jwt:RsaPrivateKeyPem`, issuer or
  audience fails startup with `OptionsValidationException`. The spec phase settles which `OAuthSettings` values are required.
- D7: integration tests on the `WebApplicationFactory` host cover both changes, including a startup with `Jwt:RsaPrivateKeyPem` unset that
  throws `OptionsValidationException`. README's production settings section names whatever configuration the encryptor needs (the key
  identifier setting and the role).
- D8: human checks, after the merge deploys: the production startup log no longer contains "No XML encryptor configured", and an existing
  signed-in session is asked to sign in once. Per `.sir/lessons.md:34`, checks that need the deployed PR cannot be made at Gate 3, so the spec
  routes them to backlog human-check rows rather than to Gate 3. The pre-merge Key Vault key and role assignment are a precondition the
  closeout states before the merge.
- D9: branch type `fix` (`fix/data-protection-hardening`). Both backlog rows are closed at Gate 3.
- D10: implementers and the reviewer run on opus, sir-git on haiku, per `.sir/config.json`.
