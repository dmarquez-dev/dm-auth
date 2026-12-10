# Data Protection hardening

Encrypt the Data Protection key ring at rest with a Key Vault key, name the application `DMAuth`, and fail
startup on missing JWT and OAuth settings instead of on the first token request.

## Context

`AddInfrastructure` (`src/DMAuth.Infrastructure/DependencyInjection.cs:54-55`) persists the Data Protection
key ring to the `DataProtectionKeys` table as plain XML, with no encryptor and no application name, so read
access to that table is enough to forge or decrypt the `dm_auth_session` cookie. `JwtSettings` and
`OAuthSettings` are bound with `services.Configure<T>` (`:60`, `:64`), which validates nothing, so an unset
`Jwt:RsaPrivateKeyPem` fails only on the first request that needs a token. This closes the codebase audit's
backlog rows IW-006 and IW-015. Decisions D1–D10 are in `discussion.md`.

## Definition of done

- [ ] DoD1: With `KeyVault:Enabled` true, `AddInfrastructure` configures `ProtectKeysWithAzureKeyVault` with `DefaultAzureCredential` on the key named by `KeyVault:DataProtectionKeyId`: `KeyManagementOptions.XmlEncryptor` is an `AzureKeyVaultXmlEncryptor`.
- [ ] DoD2: With the switch on (or unset), a missing, empty or non-https `KeyVault:DataProtectionKeyId` makes `AddInfrastructure` throw `InvalidOperationException` with the exact C1 message.
- [ ] DoD3: `DataProtectionOptions.ApplicationDiscriminator` is `DMAuth` in every environment, switch on or off.
- [ ] DoD4: With the switch off (local development, the integration test host) there is no XML encryptor.
- [ ] DoD5: Existing `DataProtectionKeys` rows are not rewritten: no migration and no code reading or rewriting stored keys.
- [ ] DoD6: An unset `Jwt:RsaPrivateKeyPem`, `Jwt:Issuer` or `Jwt:Audience`, or an expiry below 1, fails host startup with `OptionsValidationException` carrying that value's C1 message.
- [ ] DoD7: An unset `OAuth:ClientIdPrefix` fails host startup the same way.
- [ ] DoD8: No integration host the suite expects to start reads the signing key from user secrets, and `Jwt__RsaPrivateKeyPem=" " dotnet test src/DM-Auth.sln -c Release --no-build` exits 0 (383 unit, 259 integration).
- [ ] DoD9: README names `KeyVault:DataProtectionKeyId` / `KeyVault__DataProtectionKeyId`, the role "Key Vault Crypto Service Encryption User", and the settings that now fail startup.
- [ ] DoD10: Infrastructure references `Azure.Extensions.AspNetCore.DataProtection.Keys` 1.6.5 and `Azure.Identity` 1.21.0, and the Release build has 0 warnings and 0 errors.
- [ ] DoD11 (human, after the merge deploys): the production API's startup log no longer contains "No XML encryptor configured". Needs: the deployed API; action: read the App Service log stream for `app-dmauth-api` after the deploy restarts it.
- [ ] DoD12 (human, after the merge deploys): a session signed in before the deploy is asked to sign in once afterwards, and the new session then works. Needs: a browser signed in to production before the merge; action: reload the dashboard after the deploy.

## Scope

T1 writes the startup tests red against the base and points the two integration hosts that start with Key
Vault off at the factory's test RSA key. T2 wires the encryptor, the application name and validated
settings in `AddInfrastructure`, adds the two packages and the `appsettings.json` default. T3 updates README.

Pre-merge precondition (the closeout states it; not a task): before the PR merges, the Key Vault RSA key
exists, the API's managed identity holds "Key Vault Crypto Service Encryption User" on it, and the App
Service setting `KeyVault__DataProtectionKeyId` holds the key's URI. Without them production stops starting
after the deploy. Gate 3 hands over the `az` commands for all three.

### Not in scope

- Rewriting key-ring rows already stored (D5): they stay plain XML until they expire.
- A separate switch for the configuration bootstrap; `Program.cs` is not edited.
- A validation rule on `OAuth:SupportedScopes` (binding appends and cannot remove `openid`).
- DoD11 and DoD12 as Gate 3 checks: under PR mode they can only run after the merge, so Gate 3 routes them to backlog human-check rows (D8, `.sir/lessons.md:34`).

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| Where is the encryptor wired? | In `AddInfrastructure`, chained on the existing `AddDataProtection().PersistKeysToDbContext` builder; the only place it is testable (`Program.cs` is top-level statements) | repo | `src/DMAuth.Infrastructure/DependencyInjection.cs:54`; `README.md:163` (Infrastructure owns Key Vault integration) |
| Which switch and default decide the encryptor? | `GetValue("KeyVault:Enabled", true)`, the key and default the configuration bootstrap reads | repo | `src/DMAuth.Web/Program.cs:27` |
| What is the key-identifier setting? | `KeyVault:DataProtectionKeyId`, default `""` in `appsettings.json`; production value in App Service setting `KeyVault__DataProtectionKeyId`, as `ConnectionStrings__KeyVault` is set | repo | `src/DMAuth.Web/appsettings.json:9`; `README.md:305`, `README.md:488` |
| What makes the key identifier invalid? | Absent, empty, not an absolute URI, or a scheme other than https; https is required because `Uri.TryCreate` parses a rooted path as `file:` only on Unix | repo | `.sir/lessons.md:35` |
| Which package versions? | Keys 1.6.5 (newest; asks DataProtection 10.0.13, project has 10.0.15) and Azure.Identity 1.21.0, because Keys pulls Azure.Core 1.63.0 and Azure.Identity 1.17.1 then fails CS0433 on `DefaultAzureCredential` | measured | architect's scratch build of 0ec43cb plus the references: 0 warnings, 0 errors |
| Which JWT values are required? | PEM, issuer, audience non-blank; both expiry values at least 1 (a 0 issues already-expired tokens) | repo | `src/DMAuth.Infrastructure/Services/TokenService.cs:79`; `src/DMAuth.Web/Discovery/DiscoveryController.cs:25` |
| Which OAuth values are required? | `ClientIdPrefix` non-blank: an empty prefix makes every validator's `StartsWith` accept any client id. `SupportedScopes` gets no rule | repo | `src/DMAuth.Application/Features/Auth/Authorize/AuthorizeValidator.cs:26` (and 7 more validators) |
| Can the Key-Vault-on path run on a WebApplicationFactory host? | No without Azure: switch on runs the configuration bootstrap against a real vault. Tested by calling `AddInfrastructure` on a `ServiceCollection` instead, as the user chose at Gate 2 (D1); the factory host covers the application name and the switch-off path | repo | `src/DMAuth.Web/Program.cs:28-39`; `tests/DMAuth.Tests.Integration/Common/ProgramTests.cs:28` |
| Do the test hosts read the signing key from user secrets? | Yes on this machine; CI has none. With T2's validation and no host change, `Jwt__RsaPrivateKeyPem=" "` fails 204 of 242 integration tests, so T1 sets the key through `UseSetting` | measured | `src/DMAuth.Web/DMAuth.Web.csproj:1` (UserSecretsId); `tests/DMAuth.Tests.Integration/Common/IntegrationTestFactory.cs:52` |
| How is the suite read in CI form? | `Jwt__RsaPrivateKeyPem=" "` overrides user secrets and is overridden by `UseSetting`; one rerun allowed for the known `RateLimitingSettingsTests` flake only | measured | 242/242 at 0ec43cb under that reading (orchestrator re-ran it); `.sir/lessons.md:31` |
| Order of tasks? | T1 (tests, red) then T2; T3 alongside T1. One worktree shares `obj/`/`bin/`, so the two building tasks are serialized. T1's commit carries 15 red tests until T2; CI runs on the PR's final tree | repo | `.github/workflows/ci.yml:4` (`pull_request`) |

## Contracts

- [C1 · Startup configuration](contracts/C1-startup-configuration.md): O1 `AddInfrastructure`'s Data Protection behaviour and its error case, O2 `JwtSettings` validation, O3 `OAuthSettings` validation.

## Open questions

None.
