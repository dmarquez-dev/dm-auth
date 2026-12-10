<!-- frozen: 20261210-0058-data-protection-hardening, Gate 2 -->

# C1 · Startup configuration: Data Protection key ring and validated JWT / OAuth settings

Implemented by T2 in `src/DMAuth.Infrastructure/DependencyInjection.cs`, `src/DMAuth.Infrastructure/DMAuth.Infrastructure.csproj`
and `src/DMAuth.Web/appsettings.json`. Consumed by T1 (tests) and T3 (README). Declarations only.

## O1 · `DependencyInjection.AddInfrastructure`

```csharp
// Signature unchanged from the base (src/DMAuth.Infrastructure/DependencyInjection.cs:33-35).
public static IServiceCollection AddInfrastructure(
	this IServiceCollection services,
	IConfiguration configuration);
```

Data Protection registrations made by this method:

| Aspect | Declaration |
|---|---|
| Key persistence | `PersistKeysToDbContext<DmAuthDbContext>()`, unchanged. Existing `DataProtectionKeys` rows are never read-and-rewritten, deleted or migrated by this session. |
| Application name | `SetApplicationName("DMAuth")`, applied unconditionally (every environment, either value of the switch). Observable as `IOptions<DataProtectionOptions>.Value.ApplicationDiscriminator == "DMAuth"`. |
| Switch | The encryptor is applied only when `configuration.GetValue("KeyVault:Enabled", true)` is `true` — the same key and the same code default `Program.cs` reads. |
| Encryptor (switch on) | `ProtectKeysWithAzureKeyVault(Uri keyIdentifier, TokenCredential credential)` with `new DefaultAzureCredential()` (package `Azure.Extensions.AspNetCore.DataProtection.Keys` 1.6.5, `Azure.Identity` 1.21.0). Observable as `IOptions<KeyManagementOptions>.Value.XmlEncryptor` whose runtime type's `FullName` is `Azure.Extensions.AspNetCore.DataProtection.Keys.AzureKeyVaultXmlEncryptor`. Registering it makes no network call. |
| Encryptor (switch off) | No encryptor: `IOptions<KeyManagementOptions>.Value.XmlEncryptor` is `null`. The key-identifier setting is not read and not validated. |

### Configuration key

| Key | Type | Default in `appsettings.json` | Production source |
|---|---|---|---|
| `KeyVault:DataProtectionKeyId` | `string?`, the identifier of a Key Vault key (`https://<vault>.vault.azure.net/keys/<name>` or with a version segment) | `""` (non-secret, safe empty default) | App Service Application Setting `KeyVault__DataProtectionKeyId` |

### Error case

When the switch is on and `KeyVault:DataProtectionKeyId` is absent, `null`, empty, not parseable by `Uri.TryCreate(value, UriKind.Absolute, out _)`, or parses with a scheme other than `https` (including a rooted path such as `/keys/dataprotection`, which parses as a `file:` URI on Unix only), `AddInfrastructure` throws, synchronously and before it returns:

- type: `System.InvalidOperationException`
- message, exactly: `KeyVault:DataProtectionKeyId must be the absolute https URI of a Key Vault key when KeyVault:Enabled is true.`

The message carries no configured value. Host startup therefore fails while `Program.cs` registers services.

## O2 · `JwtSettings` validation

Registered with `AddOptions<JwtSettings>().Bind(configuration.GetSection("Jwt"))`, one `.Validate(predicate, message)` per rule below, then `.ValidateOnStart()`. The registration `AddSingleton(provider => provider.GetRequiredService<IOptions<JwtSettings>>().Value)` is kept.

| Value | Rule (fails when) | Failure message, exactly |
|---|---|---|
| `Jwt:RsaPrivateKeyPem` | `string.IsNullOrWhiteSpace` | `Jwt:RsaPrivateKeyPem must be set.` |
| `Jwt:Issuer` | `string.IsNullOrWhiteSpace` | `Jwt:Issuer must be set.` |
| `Jwt:Audience` | `string.IsNullOrWhiteSpace` | `Jwt:Audience must be set.` |
| `Jwt:AccessTokenExpiryMinutes` | value `< 1` | `Jwt:AccessTokenExpiryMinutes must be at least 1.` |
| `Jwt:IdTokenExpiryMinutes` | value `< 1` | `Jwt:IdTokenExpiryMinutes must be at least 1.` |

## O3 · `OAuthSettings` validation

Registered with `AddOptions<OAuthSettings>().Bind(configuration.GetSection("OAuth"))`, `.Validate(predicate, message)`, `.ValidateOnStart()`. The registration `AddSingleton(provider => provider.GetRequiredService<IOptions<OAuthSettings>>().Value)` is kept.

| Value | Rule (fails when) | Failure message, exactly |
|---|---|---|
| `OAuth:ClientIdPrefix` | `string.IsNullOrWhiteSpace` | `OAuth:ClientIdPrefix must be set.` |

`OAuth:SupportedScopes` carries no rule: configuration binding appends to the property's initialised list and cannot remove `openid`, so no configured value can fail a rule on it.

## Error surfacing for O2 and O3

- type: `Microsoft.Extensions.Options.OptionsValidationException`, thrown when the host starts (and on any `IOptions<T>.Value` read).
- With one rule failing, `OptionsValidationException.Failures` contains that rule's exact message (measured at spec for each of the six rules on a scratch build). Consumers assert containment, never the count of failures.
- A whitespace-only string counts as unset.
