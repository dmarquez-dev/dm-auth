# DM Auth — Architecture Decision Records

This document captures key architectural decisions, their context, and rationale.

---

## ADR-001: CQRS-Lite for Project Structure

**Status:** Accepted

**Context:**
DM Auth needs a clear, maintainable project structure that organizes code by feature and enforces separation between read and write operations. Full CQRS (separate read/write databases, event sourcing, eventual consistency) introduces significant infrastructure complexity that is not justified for this project's scale.

**Decision:**
Use CQRS as a structural pattern only — commands and queries are separated into distinct types with dedicated handlers, dispatched via MediatR. A single shared database serves both reads and writes through the same EF Core DbContext.

**Consequences:**
- Feature-organized folder structure (Features/{Feature}/Commands/ and Queries/) makes the codebase navigable and enforces single-responsibility at the handler level
- MediatR pipeline behaviors (validation, logging) apply uniformly to all commands and queries
- No eventual consistency concerns — reads always reflect the latest writes
- No infrastructure overhead of separate databases, projections, or event stores
- If separate read/write stores become necessary in the future, the command/query separation already in place makes that migration straightforward

**Alternatives Considered:**
- **Full CQRS with event sourcing:** Rejected — adds event store, projections, and eventual consistency complexity without clear benefit at this scale
- **Traditional service layer (no CQRS):** Rejected — leads to bloated service classes mixing read and write logic, harder to maintain as the feature set grows
- **Vertical slice architecture:** Similar in spirit but less structured; CQRS-lite with MediatR provides a more consistent pattern across features

---

## ADR-002: JWT Access Tokens

**Status:** Accepted

**Context:**
Access tokens are issued to client applications to authorize API requests. The two primary options are self-contained JWTs (verifiable without calling back to the auth server) and opaque tokens (require an introspection endpoint call for every validation).

**Decision:**
Use JWTs (RS256-signed) for access tokens. OIDC ID tokens are JWTs by specification.

**Consequences:**
- Client applications and resource servers can validate tokens locally by fetching the public key from the JWKS endpoint — no per-request call to the auth server
- Better latency and availability for downstream services
- Token contents (claims) are readable by clients, so no sensitive PII should be included beyond what the granted scopes permit
- JWTs cannot be revoked before expiry once issued — mitigated by short expiry (15 minutes) combined with refresh token rotation
- Token size is larger than opaque tokens (~800 bytes vs ~32 bytes) but negligible for HTTP headers

**Alternatives Considered:**
- **Opaque tokens with introspection:** Rejected — every API call would require a round-trip to the auth server, creating a single point of failure and adding latency. The revocation benefit is marginal given short-lived JWTs with refresh rotation.
- **Encrypted JWTs (JWE):** Not needed at MVP — claim contents are non-sensitive (sub, email, name). Can be added later if claim confidentiality becomes a requirement.

---

## ADR-003: Mandatory PKCE for All Clients

**Status:** Accepted

**Context:**
PKCE (Proof Key for Code Exchange, RFC 7636) was originally designed to protect public clients (SPAs, mobile apps) from authorization code interception attacks. OAuth 2.1 draft makes PKCE mandatory for all clients, including confidential ones.

**Decision:**
Require PKCE (S256 method only) for all authorization requests, regardless of client type. Requests without `code_challenge` and `code_challenge_method=S256` are rejected.

**Consequences:**
- Defense in depth: protects against authorization code interception even for confidential clients where the code could be leaked through logs, referrer headers, or browser history
- Aligns with OAuth 2.1 draft and current best practice (RFC 9126)
- Simplifies server logic — one code path for all clients rather than conditional PKCE validation
- The `plain` code challenge method is not supported (S256 only) — `plain` offers no security benefit over no PKCE
- All client applications must implement PKCE, which is a trivial addition to any modern OAuth library

**Alternatives Considered:**
- **PKCE optional for confidential clients:** Rejected — reduces security posture without meaningful developer convenience benefit, as all modern OAuth libraries support PKCE out of the box
- **Support both `plain` and `S256` methods:** Rejected — `plain` provides no cryptographic protection and exists only for clients that cannot perform SHA-256, which is not a realistic constraint

---

## ADR-004: BCrypt for Password Hashing

**Status:** Accepted

**Context:**
Password hashing must be resistant to brute-force attacks, including GPU-accelerated cracking. The primary candidates are BCrypt, Argon2, and PBKDF2.

**Decision:**
Use BCrypt with a work factor of 12 for all password hashing.

**Consequences:**
- BCrypt is a well-established, widely audited algorithm with proven resistance to GPU-based attacks due to its memory-hard properties
- Work factor 12 produces ~250ms hash time on modern hardware — fast enough for login UX, slow enough to make brute-force impractical
- The work factor can be increased over time as hardware improves; existing hashes remain valid and can be rehashed on next login
- BCrypt has a 72-byte input limit — passwords longer than 72 bytes are truncated. This is acceptable given the password policy (8+ characters with complexity requirements) and the extremely rare occurrence of passwords exceeding 72 bytes
- BCrypt.Net-Next is a mature, well-maintained .NET library

**Alternatives Considered:**
- **Argon2 (Argon2id):** Winner of the Password Hashing Competition and theoretically superior to BCrypt. Rejected for MVP due to less mature .NET library support and configuration complexity (memory, parallelism, iterations must all be tuned). Can be adopted later if needed.
- **PBKDF2:** Available natively in ASP.NET Core Identity. Rejected — PBKDF2-SHA256 is more vulnerable to GPU acceleration than BCrypt. While usable with high iteration counts, BCrypt provides better security with simpler configuration.

---

## ADR-005: Refresh Token Rotation with Reuse Detection

**Status:** Accepted

**Context:**
Refresh tokens are long-lived credentials (30 days) that allow clients to obtain new access tokens without re-authentication. If a refresh token is stolen, an attacker can maintain access for the token's full lifetime. This risk must be mitigated.

**Decision:**
Implement refresh token rotation: every time a refresh token is used, a new refresh token is issued and the old one is revoked. Additionally, implement reuse detection: if a revoked refresh token is presented, revoke the entire token family (all tokens linked via the `ReplacedByToken` chain).

**Consequences:**
- A stolen refresh token can only be used once — either the legitimate client or the attacker uses it first
- If the attacker uses it first, the legitimate client's next refresh attempt uses a revoked token, triggering family-wide revocation and effectively logging out the attacker
- If the legitimate client uses it first, the attacker's stolen token is already revoked
- Refresh tokens are stored as SHA-256 hashes in the database — a database breach does not expose usable tokens
- Each refresh operation is a database write (revoke old, create new) — acceptable overhead for a security-critical operation
- Clients must handle the new refresh token on every token refresh response and discard the old one

**Alternatives Considered:**
- **Long-lived non-rotating refresh tokens:** Rejected — a stolen token grants persistent access for the full lifetime with no detection mechanism
- **Short-lived refresh tokens without rotation:** Rejected — forces frequent re-authentication, degrading UX without the security benefit of reuse detection
- **Refresh token binding (DPoP):** A stronger mechanism that binds tokens to a specific client key pair. Deferred to post-MVP due to implementation complexity and limited client library support

---

## ADR-006: OIDC Discovery Endpoint as a Web-Layer-Only Concern

**Status:** Accepted

**Context:**
The OIDC Discovery endpoint (`GET /.well-known/openid-configuration`) returns a provider metadata document defined by OpenID Connect Discovery 1.0 and RFC 8414. This document is pure protocol metadata — issuer URL, endpoint locations, supported algorithms, scopes, and grant types — with no domain logic, no database interaction, and no user-specific data.

**Decision:**
Implement the discovery endpoint entirely in the Web layer (`DiscoveryController`), with no Application-layer handler or MediatR dispatch. The controller reads directly from `JwtSettings` (issuer URL) and `OAuthSettings` (supported scopes) to construct the response.

**Consequences:**
- No unnecessary MediatR overhead for a static metadata response
- Endpoint URL derivation is always consistent: every URL in the document is constructed as `{Issuer.TrimEnd('/')}/connect/{path}`, so the document can never advertise endpoints that point to a different host than the configured issuer
- `ScopePolicy` (domain) and `OAuthSettings.SupportedScopes` (protocol) are kept intentionally separate — `ScopePolicy` enforces what the server *accepts*; the discovery document advertises what the server *supports publicly*. These sets are expected to match in production but are not coupled in code, allowing a scope to be accepted for backward compatibility without being re-advertised, or to be staged gradually before being published

**Keeping the discovery document accurate — changes required for future capabilities:**

| Capability | Field(s) to update | Notes |
|---|---|---|
| **Add a new scope** | `scopes_supported` (via `OAuthSettings.SupportedScopes`) | Also add the scope to `ScopePolicy._scopeNames` so domain validation accepts it |
| **Retire a scope** | Remove from `OAuthSettings.SupportedScopes` | Keep in `ScopePolicy` for backward compatibility until existing tokens expire |
| **Confidential client support** | `token_endpoint_auth_methods_supported` | Add `"client_secret_post"` and/or `"client_secret_basic"`. Also expose `"client_secret_jwt"` or `"private_key_jwt"` if mTLS or JWT-based auth is supported |
| **Token introspection (RFC 7662)** | Add `introspection_endpoint` field to `DiscoveryDocument` | Requires a new `POST /connect/introspect` endpoint and an introspection handler |
| **Pushed Authorization Requests (PAR, RFC 9126)** | Add `pushed_authorization_request_endpoint`, `require_pushed_authorization_requests` | Requires a new `POST /connect/par` endpoint |
| **JWKS key rotation** | `jwks_uri` already advertised — no document change needed | The JWKS endpoint (task 5.2) must support multiple keys; tokens must include a `kid` header matching a key in the set |
| **New response types (implicit, hybrid)** | `response_types_supported` | Not recommended — these flows are deprecated in OAuth 2.1; add only if a specific legacy client requires them |
| **New ID token signing algorithms** | `id_token_signing_alg_values_supported` | Add the algorithm string (e.g., `"ES256"`) when a new key type is introduced in the signing key infrastructure |

**Alternatives Considered:**
- **Application-layer handler via MediatR:** Rejected — the discovery document contains no domain logic, no validation, and requires no database access. Routing it through the MediatR pipeline adds ceremony with no benefit
- **Expose `ScopePolicy.AllowedScopes` and use it directly in the controller:** Rejected — `ScopePolicy` is a domain enforcer, not a configuration source. Coupling the discovery document to the domain policy blurs the boundary between what the server *accepts* (a domain invariant) and what it *advertises* (a protocol concern). These sets are expected to be equal but are conceptually distinct and should be maintained independently

---

## ADR-007: Dual Authentication Schemes — Cookie Sessions and JWT Bearer

**Status:** Accepted

**Context:**
The server has two distinct classes of API consumers: the first-party management dashboard (DMAuth.Client) and third-party resource servers calling the `/connect/userinfo` endpoint with access tokens. These consumers require fundamentally different authentication mechanisms. Forcing the dashboard through the OAuth flow would create a circular dependency where the auth server must use itself as its own authorization provider.

**Decision:**
Register two authentication schemes simultaneously:
- **Cookie authentication** (default scheme) — the dashboard authenticates via username/password to `/api/users/login` and receives an `HttpOnly`, `SameSite=Strict`, `Secure` session cookie valid for 24 hours with sliding expiration
- **JWT Bearer** — the `/connect/userinfo` endpoint uses `[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]` to accept RS256-signed access tokens issued by the server itself

All cookie auth redirect events (`OnRedirectToLogin`, `OnRedirectToAccessDenied`) return 401/403 status codes instead of performing HTTP redirects — the API should never redirect; the SPA handles navigation.

**Consequences:**
- No circular dependency — the dashboard authenticates directly, not via the OAuth flow the server provides to third parties
- Clear, explicit scheme selection: OAuth protocol endpoints opt in to JWT Bearer via the `[Authorize]` attribute; all other authenticated endpoints use cookies by default
- Cookie security properties (HttpOnly, SameSite=Strict, Secure) provide CSRF protection and prevent JavaScript access to the session token
- The `/connect/userinfo` endpoint correctly requires a Bearer token, conforming to the OIDC UserInfo spec (RFC 5749)
- Two auth schemes means two middleware paths — developers must understand which scheme applies when adding new endpoints

**Alternatives Considered:**
- **OAuth authorization code + PKCE for the dashboard:** Rejected — the dashboard would need to initiate an OAuth flow against the same server it is managing, creating a bootstrap dependency. If the auth server is misconfigured, the dashboard cannot be used to fix it.
- **Single JWT Bearer scheme for all endpoints:** Rejected — the dashboard would need to store and refresh access tokens in JavaScript, exposing them to XSS. HttpOnly cookies are strictly more secure for same-origin first-party UI sessions.

---

## ADR-008: Azure Key Vault with DefaultAzureCredential for Secrets Management

**Status:** Accepted

**Context:**
The server requires several sensitive secrets at runtime: the RSA private key for signing JWTs and the database connection string (with credentials). These must never appear in source-controlled configuration files, but must be available at startup before any service registration reads `IConfiguration`.

**Decision:**
Bootstrap Azure Key Vault as an `IConfiguration` provider before any service registration:

```
builder.Configuration.AddAzureKeyVault(vaultUri, new DefaultAzureCredential());
```

`DefaultAzureCredential` tries a chain of credential sources in order — developer credentials such as Visual Studio or the Azure CLI, and Managed Identity in production — with no code change required between environments. The provider is added only when `KeyVault:Enabled` is true (the default); Development turns it off (see ADR-010). All `appsettings.json` secret fields are set to `null` as placeholders; the Key Vault provider overlays the real values at startup.

**Consequences:**
- Secrets are never committed to source control — `appsettings.json` contains only null placeholders
- The same binary runs in development and production without environment-specific secret handling code
- Managed Identity in production means no credential rotation is needed for Key Vault access itself
- Key Vault secrets can be rotated without redeployment; the new value takes effect on next app restart
- If Key Vault is unreachable at startup, the application fails fast (the Key Vault URI check throws `InvalidOperationException` if absent)
- Development does not use Key Vault (see ADR-010): `appsettings.Development.json` sets `KeyVault:Enabled` to `false`, so the provider is never added, and the signing key `Jwt:RsaPrivateKeyPem` comes from .NET user secrets on `src/DMAuth.Web`, set by `eng/dev/setup.ps1` when absent. No Azure sign-in or vault access is needed locally

**Alternatives Considered:**
- **`dotnet user-secrets` only:** Sufficient for local development but does not scale to team environments or production. Secrets must be distributed to each developer manually.
- **Environment variables:** Works for CI/CD but requires secrets to be injected into the process environment, which is visible to all processes on the host. Key Vault keeps secrets out of the environment entirely.
- **Hardcoded or appsettings-committed secrets:** Rejected — immediate security risk and incompatible with any compliance posture.

---

## ADR-009: Docker Compose for Local SQL Server Development

**Status:** Superseded by ADR-010

**Context:**
The project's production and development databases are hosted on Azure. Contributors without an Azure account — or those who prefer a fully local environment — have no way to run the application without cloud access.

**Decision:**
Provide a `docker-compose.yml` at `eng/dev/` that runs SQL Server 2022 Developer edition on `localhost,1433`. The SA password is supplied via a `${SA_PASSWORD}` environment variable at `docker compose up` time and is never committed. A named volume (`dmauth-db-data`) persists data across container restarts. A health check polls the server every 10 seconds before the container is marked ready.

**Consequences:**
- Zero-configuration local database setup for any contributor with Docker installed
- Developer choice: use the local container or the Azure Dev DB — both are valid; the connection string in user secrets determines which
- SA password is never stored in the repository; developers set it once in their shell environment
- Named volume survives `docker compose down` — data is only lost on explicit `docker compose down -v`
- SQL Server 2022 Developer edition is functionally identical to Enterprise but licensed for development use only — not suitable for production

**Alternatives Considered:**
- **SQL Server LocalDB:** Windows-only and requires Visual Studio or a standalone installer. Excludes macOS and Linux contributors.
- **SQLite for local development:** Would require a second EF Core provider and migration path. Behavioral differences between SQLite and SQL Server could mask bugs. Rejected in favor of running the actual target database engine locally.
- **Require Azure access for all contributors:** Rejected — adds onboarding friction, requires Azure account provisioning, and creates a hard dependency on external infrastructure for local development.

---

## ADR-010: Local SQL Server Named Instance for Development, Key Vault Off

**Status:** Accepted

**Context:**
Development read its connection string, JWT signing key and Application Insights string from the `kv-dmauth-dev` vault, against an Azure dev SQL database, so every contributor needed an Azure sign-in and vault access. ADR-009's Docker Compose alternative was a second, separately maintained setup path that the setup script did not cover. Local development should need no Azure resource, and there should be one setup path.

**Decision:**
Development runs against the SQL Server named instance `localhost\Dev` with Windows authentication and database `DMAuth`:

```
Server=localhost\Dev;Database=DMAuth;Trusted_Connection=True;TrustServerCertificate=True
```

- `appsettings.Development.json` holds that connection string as `ConnectionStrings:DmAuth` and sets `KeyVault:Enabled` to `false`, so the Key Vault provider is not added in Development (ADR-008 still applies in production).
- `eng/dev/setup.ps1` (`#Requires -Version 7.1`; parameters `-Server`, default `localhost\Dev`, `-Database`, default `DMAuth`, and `-Seed`) provisions the database: it applies the EF Core migrations, ensures the .NET user secret `Jwt:RsaPrivateKeyPem` on `src/DMAuth.Web` (generating a 2048-bit RSA key when none is set, never printing it), and runs `eng/dev/seed-data.sql` only under `-Seed`. It calls no `az` command and reads no vault.
- `eng/dev/docker-compose.yml` is removed; this ADR supersedes ADR-009.
- The Azure dev SQL database and the `kv-dmauth-dev` vault are retired manually, outside the repository.

**Consequences:**
- Local development needs no Azure account, Azure CLI sign-in or vault access
- One documented setup path (`.\eng\dev\setup.ps1 -Seed`) instead of three
- The signing key is per machine, in user secrets; it never enters source control
- Contributors need SQL Server with a `Dev` named instance reachable with Windows authentication, which ties the documented path to Windows
- Development no longer exercises the Key Vault bootstrap; that path runs only where `KeyVault:Enabled` is true

**Alternatives Considered:**
- **Keep the Azure dev database and `kv-dmauth-dev`:** Rejected — keeps an Azure dependency and cost for local work, and the shared database can lag the migrations on a branch.
- **Keep Docker Compose (ADR-009):** Rejected — a second setup path with SQL authentication and an SA password to manage, not covered by the setup script.

---

## ADR-011: Shared Windows VM with IIS and SQL Server Express, Defined as Bicep

**Status:** Accepted

**Context:**
DM Auth's production environment was built by hand in `rg-dmauth` (West US 2): the API on App Service `app-dmauth-api` with plan `asp-dmauth-api`, the SPA on Static Web App `dm-auth-web`, the database `db-dmauth` on Azure SQL server `sql-dmauth`, the vault `kv-dmauth`, `appi-dmauth` with `log-dmauth`, and the GitHub OIDC identity `id-dmauth-api-github`. README's Deployment section described that App Service + Azure SQL + Static Web Apps layout at commit `aa9c627`. None of it was in the repository, so it could not be rebuilt or reviewed. DM Fitness, the other main application, needs hosting as well; by the user's account it paid about $50 a month for App Service with a custom domain. The aim is one host for the IIS sites and SQL Server of both applications, Azure services kept where they add value (Key Vault above all, ADR-008), and an environment rebuilt from the repository.

Prices below are retail USD from the Azure Retail Prices API (`prices.azure.com`), read 2026-12-10. A monthly figure is the hourly price times 730 hours, the month the Azure pricing calculator assumes ([Microsoft Learn: Estimate costs with the Azure pricing calculator](https://learn.microsoft.com/azure/cost-management-billing/costs/pricing-calculator#build-an-estimate)).

| Item | Hourly | Monthly |
|---|---|---|
| VM `Standard_B2s`, Windows | $0.0496 | $36.21 |
| Standard static public IPv4 address | $0.005 | $3.65 |
| E10 Standard SSD managed disk (the VM's OS disk) | — | $9.60 |
| **Shared host, total** | | **$49.46** |
| VM `Standard_B2s`, Linux (comparison) | $0.0416 | |
| App Service plan B1, Linux (comparison) | $0.017 | $12.41 |
| App Service plan B1, Windows (comparison) | $0.075 | $54.75 |

Key Vault, Application Insights and Log Analytics are billed by usage in either layout and are left out of the comparison.

**Decision:**
Host DM Auth on one shared Windows VM, with the whole environment defined as Bicep:

- DM Auth's API and SPA run as two IIS sites, `DMAuthApi` and `DMAuthSpa`, with two host names under the operator's own domain, both served over HTTPS on port 443 by SNI on one static public IP, on one shared Windows Server 2022 Datacenter: Azure Edition VM, `vm-shared` (`Standard_B2s`), in `rg-shared` (Gate 2 decision E4).
- The same VM runs SQL Server 2025 Express, installed unattended by the `bootstrap-host` Run Command as the named instance `.\SQLEXPRESS` with Windows authentication only (Gate 2 decision E3). The API connects locally as `IIS APPPOOL\DMAuthApi`, a member of `db_datareader` and `db_datawriter` only; port 1433 is not opened.
- Key Vault, Application Insights and Log Analytics stay Azure services. The VM's system-assigned identity holds `Key Vault Secrets User` on `kv-dmauth` and `Key Vault Crypto Service Encryption User` on its `dataprotection` key, so ADR-008's `DefaultAzureCredential` now resolves to the VM's managed identity.
- Per-application resources live in `rg-dmauth`: the vault, `appi-dmauth` and the GitHub OIDC identity `id-dmauth-api-github`. Shared hosting lives in `rg-shared`: the network, the public IP, the VM and the `log-shared` workspace, which DM Fitness will share. The `bootstrap-dmauth` Run Command is a child of the VM and so lives in `rg-shared`.
- The environment is defined as Bicep under `infra/`: the subscription-scope templates `infra/shared-vault.bicep` (the shared Key Vault `kv-dm-shared`), `infra/shared.bicep` and `infra/dmauth.bicep`, modules under `infra/modules/`, `.bicepparam` files that hold no secret (the VM administrator password is read through `az.getSecret` from the secret `vm-admin-password` in `kv-dm-shared`, in the subscription the environment variable `SHARED_SUBSCRIPTION_ID` names, and the RDP source prefix comes from the environment variable `SHARED_ADMIN_SOURCE_PREFIX`), and the bootstrap scripts under `infra/scripts/`. [docs/deployment.md](deployment.md) is the runbook.
- This supersedes the App Service + Azure SQL + Static Web Apps layout that README's Deployment section described at `aa9c627`.

**Consequences:**
- The operator now owns operating-system and SQL Server patching and the database backups that Azure SQL provided as a managed service. Windows updates install automatically by the OS; SQL Server updates and a backup schedule with copies off the VM are the operator's.
- One VM is a single point of failure: a restart, a failed update or a full disk takes both sites and the database offline together, and DM Fitness will share that exposure.
- RDP (TCP 3389) is open only to the administrator's address prefix, supplied at deployment time and never committed; only HTTP and HTTPS are open to everyone.
- Certificates come from Let's Encrypt via win-acme, whose scheduled task renews them; a failed renewal is the operator's to notice. The HTTP-01 challenge needs port 80 open, and the HTTP to HTTPS redirects exempt `/.well-known/acme-challenge/`.
- Deployment from GitHub to the VM is recorded in ADR-012: the App Service and Static Web Apps workflows are replaced by workflows that deploy through a managed Run Command with private blob staging, and the OIDC identity holds only the roles that deployment needs.
- The move starts with empty data: nothing is exported from `db-dmauth`, users re-register, OAuth clients are registered again, and existing tokens and cookies stop working because the new vault holds a new JWT signing key and a new Data Protection key.
- The shared host costs $49.46 a month for the VM, its IP and its disk, shared by DM Auth and DM Fitness; DM Fitness alone paid about $50 a month on App Service (the user's figure).
- Each SQL Server 2025 Express database is limited to 50 GB ([Microsoft Learn: Editions and supported features of SQL Server 2025](https://learn.microsoft.com/sql/sql-server/editions-and-components-of-sql-server-2025?view=sql-server-ver17#scale-limits)).
- The API's settings live on the `DMAuthApi` app pool and are owned by `bootstrap-dmauth`, which removes any other variable on each run; a new setting is a change to the script.

**Alternatives Considered:**
- **One shared Linux App Service plan with Azure SQL free databases:** A B1 Linux plan costs $0.017 an hour ($12.41 a month) and can host several apps; Basic and above support custom domains and free App Service managed certificates ([Microsoft Learn: Use a custom domain and a managed certificate](https://learn.microsoft.com/azure/app-service/tutorial-secure-domain-certificate#scale-up-your-app)). The Azure SQL free offer allows 10 free General Purpose databases per subscription, each with 100,000 vCore seconds of compute a month and no SLA, and a free database pauses after 15 minutes of inactivity ([Microsoft Learn: Azure SQL Database free tier](https://learn.microsoft.com/azure/azure-sql/database/free-tier?view=azuresql#considerations-and-limitations)). A Windows B1 plan costs $0.075 an hour ($54.75 a month). The Linux plan is the cheaper option for DM Auth alone; not taken because the user chose one host that centralises SQL Server and the IIS sites of DM Auth and DM Fitness, keeping Key Vault and the other Azure services (Gate 1).
- **Keep Static Web Apps for the SPA:** The Free plan includes free, automatically renewing certificates and custom domains, with no SLA ([Microsoft Learn: Azure Static Web Apps hosting plans](https://learn.microsoft.com/azure/static-web-apps/plans)). Rejected (discussion D9): the SPA moves to IIS on the same VM, its security headers and fallback route move from `staticwebapp.config.json` to `infra/iis/dmauth-spa.web.config`, and the SPA no longer depends on a second hosting service and its own deployment workflow.
- **SQL Server from the Marketplace:** Discussion D4 planned a Marketplace image with SQL Server 2022 Express on Windows Server 2022. `az vm image list-skus` for the offer `sql2022-ws2022` in westus2 listed `enterprise-gen2`, `sqldev-gen2`, `standard-gen2` and `web-gen2` on 2026-12-10: no Express image. Where the Marketplace lacks an edition, Microsoft Learn says to deploy a Windows-only VM and install it ([Microsoft Learn: SQL Server on Azure VMs FAQ](https://learn.microsoft.com/azure/azure-sql/virtual-machines/windows/frequently-asked-questions-faq?view=azuresql#is-there-a-free-edition-of-sql-server-available-on-azure-marketplace)). Of the editions that can be installed that way, SQL Server 2022 Express limits each database to 10 GB ([Microsoft Learn: Editions and supported features of SQL Server 2022](https://learn.microsoft.com/sql/sql-server/editions-and-components-of-sql-server-2022?view=sql-server-ver17#scale-limits)); the chosen SQL Server 2025 Express allows 50 GB per database ([Microsoft Learn: Editions and supported features of SQL Server 2025](https://learn.microsoft.com/sql/sql-server/editions-and-components-of-sql-server-2025?view=sql-server-ver17#scale-limits)) and supports Windows Server 2022 Datacenter: Azure Edition ([Microsoft Learn: Hardware and software requirements for SQL Server 2025](https://learn.microsoft.com/sql/sql-server/install/hardware-and-software-requirements-for-installing-sql-server-2025?view=sql-server-ver17#operating-system-support)). SQL Server 2022 Express was the recommended option; the user chose 2025 at Gate 2 (decision E3).
- **A Linux VM:** A `Standard_B2s` Linux VM costs $0.0416 an hour against $0.0496 for Windows. Not taken: discussion D4 and D6 chose Windows Server so the sites run on IIS with the ASP.NET Core Hosting Bundle.
- **Custom Script Extension for the bootstrap (discussion D6):** Only one version of the Windows Custom Script Extension can be on a VM at a time ([Microsoft Learn: Custom Script Extension for Windows](https://learn.microsoft.com/azure/virtual-machines/extensions/custom-script-windows#prerequisites)), so the host and DM Auth bootstraps would have to share one. Managed Run Commands are resources in the template and several can run on one VM ([Microsoft Learn: Run Command feature comparison](https://learn.microsoft.com/azure/virtual-machines/run-command-overview#compare-feature-support)). Chosen: the managed Run Commands `bootstrap-host` and `bootstrap-dmauth`, with each script inlined at compile time.

---

## ADR-012: Deploy from GitHub Actions through a Managed Run Command with Private Blob Staging

**Status:** Accepted

**Context:**
ADR-011 moved DM Auth to the IIS sites `DMAuthApi` and `DMAuthSpa` on `vm-shared` and left CI/CD for later. The two deploy workflows on `main` targeted the App Service `app-dmauth-api` and the Static Web App `dm-auth-web`, which the move deleted, so they failed on every push, and the first deployment of the API and the SPA was a manual copy over RDP. The VM accepts HTTP and HTTPS from anywhere and RDP only from the administrator's address prefix; the repository is public. A deploy must run the tests first, keep no Azure credential in GitHub, open no new inbound port, and leave alone what `bootstrap-dmauth` owns: the `DMAuthApi` app pool's environment variables and the SPA's `web.config`. The user asked for the common practice (Gate 1, discussion D2).

**Decision:**
GitHub Actions deploys to `vm-shared` through a managed Run Command, with the package staged in private blob storage:

- One workflow, `CI/CD` (`.github/workflows/ci-cd.yml`), runs on `pull_request` into `main`, on `push` to `main` and on `workflow_dispatch`. Its job `Build and Test` builds and tests the solution and lints and tests the client on every run, before any package or deploy job. The package jobs `Package the API` and `Package the SPA` run only after it passes and only for `refs/heads/main`, without running the tests again. The deploy jobs `Deploy the API to vm-shared` and `Deploy the SPA to vm-shared` run only for `refs/heads/main`, in the GitHub environment `production`, whose deployment branch policy is `main` only. Each deploy job has its own job-level concurrency group (`deploy-api`, `deploy-spa`) with `cancel-in-progress: false`. No job a pull request runs reads a secret, a variable or an OIDC token.
- The repository ruleset `main` (`.github/rulesets/main.json`), applied by the operator ([docs/deployment.md](deployment.md), section 15.6), requires a pull request and a passing `Build and Test` check for every change to `main`, allows merge commits only, and blocks force pushes and the branch's deletion, with no bypass actors.
- The deploy job signs in with OIDC as the user-assigned identity `id-dmauth-api-github`, whose federated credential `github-main` has the subject `repo:dmarquez-dev/dm-auth:environment:production`. GitHub holds only the client, tenant and subscription ids, as `production` environment secrets; there is no client secret.
- The job uploads the zipped package, and for the API the migrations script as its own blob beside it, to the container `deploy-packages` in the storage account `stdmauthdeploy` (`rg-dmauth`), which allows no anonymous access and no shared-key access, requires TLS 1.2, and deletes each blob 7 days after it was written. Each blob name is unique per run attempt.
- The job then creates or updates the managed Run Command `deploy-dmauth-api` or `deploy-dmauth-spa` on `vm-shared`, which runs `infra/scripts/deploy-dmauth.ps1` from the commit being deployed, as SYSTEM under Windows PowerShell 5.1, with the package URL and its SHA-256 as parameters, and for the API also the migrations script's URL and SHA-256 as `MigrationsUrl` and `MigrationsSha256`. Managed Run Command uses the VM agent to run scripts on the VM and can be created and updated through ARM ([Microsoft Learn: Run scripts in your Windows VM by using managed Run Commands](https://learn.microsoft.com/azure/virtual-machines/windows/run-command-managed)). The script takes a token for Azure Storage from the instance metadata service as the VM's system-assigned identity, downloads the package, and for the API the migrations script, checks the digest of each, and deploys: the API by stopping its pool, applying the migrations, mirroring the package into the site and starting the pool; the SPA by copying every file except `web.config` without deleting anything, `index.html` last. It writes no IIS configuration.
- Grants are the least each principal needs: `id-dmauth-api-github` holds `Storage Blob Data Contributor` on the container and the custom role `DM Auth VM Run Command Operator` (read the VM, read and write its Run Commands, not delete them) on `vm-shared` only; the VM's identity holds `Storage Blob Data Reader` on the container. The role is custom because the built-in role Microsoft Learn names for running a command, Virtual Machine Contributor ([Microsoft Learn: Limiting access to Run Command](https://learn.microsoft.com/azure/virtual-machines/windows/run-command-managed#limiting-access-to-run-command)), carries `Microsoft.Compute/virtualMachines/*`, every action on the VM including delete ([Microsoft Learn: Azure built-in roles for Compute](https://learn.microsoft.com/azure/role-based-access-control/built-in-roles/compute#virtual-machine-contributor)).
- The workflow reads the outcome from the Run Command's instance view and fails unless `executionState` is `Succeeded` and `exitCode` is `0`: without `treatFailureAsDeploymentFailure`, the provisioning state "would only reflect whether the run command was run or not by the extensions platform" ([Microsoft Learn: managed Run Commands, REST notes](https://learn.microsoft.com/azure/virtual-machines/windows/run-command-managed#notes)), and `az vm run-command create` in Azure CLI 2.84.0 has no option for that property.

**Consequences:**
- No stored credential anywhere in the path: OIDC for GitHub, the VM's managed identity for the download, no shared access signature and no storage account key.
- No inbound port and no standing agent on the VM: the deploy uses the VM agent's channel, and nothing listens for GitHub.
- Only a job in the `production` environment, which only `main` may deploy to, can sign in as the identity; a pull request runs the `Build and Test` job of `CI/CD` but cannot deploy.
- Every push to `main` runs `Build and Test` once and then deploys both sites; nothing deploys unless it passed. There is no approval gate beyond the pull request that put the change on `main`. Once the operator applies the ruleset ([docs/deployment.md](deployment.md), section 15.6), a merged pull request is the only way onto `main`: a direct push is refused.
- The API and the SPA package and deploy in separate jobs, so a failure on one side does not stop the other's deploy. A run started by hand on `main` redeploys both; there is no way to start one alone.
- The Run Command's `output` holds only the last 4 KB ([Microsoft Learn: managed Run Commands](https://learn.microsoft.com/azure/virtual-machines/windows/run-command-managed#using-run-commands)), so the deploy script writes one `[OK]` or `[FAIL]` line per step and sends the copy's output to a log on the VM.
- A VM keeps at most 25 managed Run Command resources ([Microsoft Learn: Limiting access to Run Command](https://learn.microsoft.com/azure/virtual-machines/windows/run-command-managed#limiting-access-to-run-command)). Each deploy updates one of two fixed names, so DM Auth holds four on `vm-shared`: `bootstrap-host` (`infra/modules/shared-vm.bicep`), `bootstrap-dmauth` (`infra/modules/dmauth-bootstrap.bicep`), `deploy-dmauth-api` and `deploy-dmauth-spa` (the two deploy jobs of `CI/CD`). DM Fitness will share the same limit.
- A deploy depends on the Azure control plane and the VM agent being healthy; a VM that is stopped or whose agent is unresponsive cannot be deployed to.
- `CI/CD` applies the pending database migrations on every API deploy, through the deploy script. `Package the API` generates the idempotent EF Core migrations script with the `dotnet-ef` pinned in `.config/dotnet-tools.json`, reading no secret and no Key Vault; `Deploy the API to vm-shared` stages it as its own blob beside the package and passes its URL and SHA-256 to `infra/scripts/deploy-dmauth.ps1`. The script checks the package's content before touching anything, then applies the migrations as LocalSystem to `DMAuth` on `.\SQLEXPRESS` between the `DMAuthApi` pool stop and the mirror, so the new API never starts against an older schema. A failed migration is rolled back, the migrations before it stay applied, and the pool is started again on the old site files. Applying the migrations by hand through runbook section 11 ([docs/deployment.md](deployment.md)) remains the fallback when that step fails, and the route for a database the API has not been deployed to yet.
- The GitHub setup (the `production` environment, its secrets, the `VITE_API_BASE_URL` repository variable, deleting the App Service and Static Web Apps secrets, applying the ruleset) and the re-run of the `dm-auth` deployment that creates the staging storage and the grants are runbook steps the operator runs ([docs/deployment.md](deployment.md), section 15).

**Alternatives Considered:**
- **A self-hosted GitHub Actions runner on `vm-shared`:** Rejected — GitHub says self-hosted runners "should almost never be used for public repositories on GitHub, because any user can open pull requests against the repository and compromise the environment" ([GitHub Docs: Secure use reference, hardening for self-hosted runners](https://docs.github.com/en/actions/reference/security/secure-use#hardening-for-self-hosted-runners)), and the runner is a long-lived agent on the VM with write access to the sites.
- **Manual deployments over RDP (the runbook's first deployment under ADR-011):** Rejected — every release needs an RDP session and hand-run copy commands, nothing makes the tests pass before a deploy, and keeping the API pool's settings and the SPA's `web.config` intact depends on the operator's care at each copy.
