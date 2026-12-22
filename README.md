# DM Auth

OAuth 2.0 + OpenID Connect Authorization Server built with .NET 10 and React.

DM Auth provides user identity management and enables external client applications to integrate "Sign in with DM Auth" functionality using the Authorization Code + PKCE grant type.

## Overview

- **Protocol**: OAuth 2.0 + OpenID Connect (OIDC)
- **Grant Type**: Authorization Code with PKCE (S256, mandatory for all clients)
- **Token Format**: JWT access tokens (RSA-signed), OIDC ID tokens, database-backed refresh tokens with rotation
- **Architecture**: Clean Architecture with CQRS-lite (MediatR), Domain-Driven Design
- **Frontend**: React SPA (Vite + TypeScript + Tailwind CSS)

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- [PowerShell 7.1+](https://learn.microsoft.com/en-us/powershell/scripting/install/installing-powershell) — required by `setup.ps1` (`#Requires -Version 7.1`): the script PEM-encodes the JWT signing key with `PemEncoding.Write`, a .NET 5 API, and PowerShell 7.1 is the first release built on .NET 5; the `SqlServer` module is installed automatically on first seeded run
- [`dotnet-ef`](https://learn.microsoft.com/en-us/ef/core/cli/dotnet) — the EF Core CLI tool, a local tool: `dotnet tool restore`, run from the repository root, installs `dotnet-ef` 10.0.15 pinned in `.config/dotnet-tools.json`; required by `setup.ps1` (which restores it first) and by manual step a in [§ 3](#3-set-up-the-development-environment), which run `dotnet ef database update`. Until it is restored, `dotnet ef` anywhere in the repository exits 1 with `Run "dotnet tool restore"`, even when a global `dotnet-ef` is installed
- [`sqlcmd`](https://learn.microsoft.com/en-us/sql/tools/sqlcmd/sqlcmd-utility) — required only by manual seed step c in [§ 3](#3-set-up-the-development-environment); `setup.ps1 -Seed` seeds through the `SqlServer` module's `Invoke-Sqlcmd` instead
- SQL Server with a named instance `Dev` (`localhost\Dev`) reachable with Windows authentication
- [Node.js 18+](https://nodejs.org/) (for the React SPA)

## Getting Started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) — verify with `dotnet --version` (should show `10.0.x`)
- [PowerShell 7.1+](https://learn.microsoft.com/en-us/powershell/scripting/install/installing-powershell) — verify with `pwsh --version`; the `SqlServer` module is installed automatically by `setup.ps1 -Seed` on first run
- [`dotnet-ef`](https://learn.microsoft.com/en-us/ef/core/cli/dotnet) — `dotnet tool restore`, run from the repository root, installs `dotnet-ef` 10.0.15 pinned in `.config/dotnet-tools.json`; verify with `dotnet ef --version` (should show `10.0.15`); needed by `setup.ps1`, which runs the restore itself, and by manual step a below
- [`sqlcmd`](https://learn.microsoft.com/en-us/sql/tools/sqlcmd/sqlcmd-utility) — verify with `sqlcmd -?`; needed only by manual step c below, not by `setup.ps1`
- SQL Server named instance `localhost\Dev` with Windows authentication — no Azure account, Azure CLI sign-in or Key Vault access is needed for development

### 1. Clone the Repository

```bash
git clone <repo-url>
cd dm-auth
```

### 2. Build the Solution

```bash
dotnet build src/DM-Auth.sln
```

Expected: `Build succeeded. 0 Error(s)`

### 3. Set Up the Development Environment

Development runs against the SQL Server named instance `localhost\Dev`, database `DMAuth`, with Windows authentication, and needs no Azure resource. `appsettings.Development.json` sets `KeyVault:Enabled` to `false`, so the app reads no Key Vault in Development; the JWT signing key comes from .NET user secrets (`Jwt:RsaPrivateKeyPem` on `src/DMAuth.Web`).

#### Setup script (recommended)

From the repository root, in PowerShell 7.1+ (the script restores the `dotnet-ef` local tool itself; see the Getting Started prerequisites above):

```powershell
.\eng\dev\setup.ps1 -Seed
```

The script targets `localhost\Dev` / `DMAuth` with Windows authentication, using the connection string `Server=localhost\Dev;Database=DMAuth;Trusted_Connection=True;TrustServerCertificate=True` for every database step. It runs four steps in order:

1. **Restore tools** — `dotnet tool restore` from the repository root, which installs `dotnet-ef` 10.0.15 pinned in `.config/dotnet-tools.json`; a failed restore stops the script before any migration runs.
2. **Migrate** — `dotnet ef database update` against that connection string; creates the database when it does not exist.
3. **Signing key** — ensures the user secret `Jwt:RsaPrivateKeyPem` on `src/DMAuth.Web`. When none is set, it generates a 2048-bit RSA private key (PEM-encoded) and stores it; an existing value is left unchanged. The key is never written to the console.
4. **Seed** — only when `-Seed` is passed: runs `eng/dev/seed-data.sql` through `Invoke-Sqlcmd`, installing the `SqlServer` module for the current user first when it is not available.

To migrate and ensure the signing key without seeding, run it without `-Seed`:

```powershell
.\eng\dev\setup.ps1
```

The script also takes `-Server` (default `localhost\Dev`) and `-Database` (default `DMAuth`).

#### Manual steps

The same steps by hand, from the repository root in PowerShell 7.1+. Step a restores the `dotnet-ef` local tool before using it, step b needs only the .NET SDK, and step c needs `sqlcmd`.

**a. Restore the tools and apply the migration**

```powershell
dotnet tool restore
dotnet ef database update --project src/DMAuth.Infrastructure --startup-project src/DMAuth.Web --connection "Server=localhost\Dev;Database=DMAuth;Trusted_Connection=True;TrustServerCertificate=True"
```

**b. Set the signing key** (skip this when `Jwt:RsaPrivateKeyPem` is already set)

```powershell
$rsa = [System.Security.Cryptography.RSA]::Create(2048)
$pem = [string]::new([System.Security.Cryptography.PemEncoding]::Write('RSA PRIVATE KEY', $rsa.ExportRSAPrivateKey()))
$rsa.Dispose()
dotnet user-secrets set "Jwt:RsaPrivateKeyPem" $pem --project src/DMAuth.Web | Out-Null
```

`user-secrets set` prints only a confirmation naming the key, not its value; `Out-Null` discards that too.

**c. Seed the database**

```powershell
sqlcmd -S localhost\Dev -d DMAuth -E -i eng/dev/seed-data.sql
```

This inserts a test user (`test@example.com` / `testpassword123`) and a public test client (`dmauth_test_client`).

> The Azure dev SQL database and the `kv-dmauth-dev` vault are no longer used by development. Retiring them is a manual step outside this repository.

### 4. Start the API

```bash
dotnet run --project src/DMAuth.Web --launch-profile https
```

The API will be available at `https://localhost:7259`. Swagger UI is available at `https://localhost:7259/swagger` in development.

## Project Structure

```
dm-auth/
├── .editorconfig                      # C# and TypeScript code style rules
├── .sir/
│   ├── config.json                    # SIR project config (domain-to-discipline wiring)
│   └── disciplines/                   # Project code conventions (C#, .NET, EF Core, TypeScript, React, tests)
├── CLAUDE.md                          # Branching and pull request policy for SIR sessions
├── Directory.Build.props              # Shared build settings (net10.0, nullable, implicit usings)
├── docs/
│   └── architecture-decisions.md      # Architecture Decision Records (ADRs)
├── eng/
│   └── dev/
│       ├── seed-data.sql              # Test user and client (run by setup.ps1 -Seed)
│       └── setup.ps1                  # Dev environment setup script (localhost\Dev)
├── samples/
│   └── DMAuth.AspNetCore.Sample/      # Sample ASP.NET Core app that signs in through DMAuth.AspNetCore
├── src/
│   ├── DM-Auth.sln
│   ├── DMAuth.Domain/                 # Entities, value objects, domain services, interfaces
│   ├── DMAuth.Application/            # CQRS commands/queries/handlers, validators, DTOs
│   ├── DMAuth.Infrastructure/         # EF Core, repositories, JWT service, Key Vault
│   ├── DMAuth.Web/                    # API controllers, middleware, DI/startup
│   ├── DMAuth.AspNetCore/             # NuGet package: DM Auth sign-in for ASP.NET Core apps
│   └── DMAuth.Client/                 # React SPA (Vite + TypeScript + Tailwind)
│       ├── src/                       # Application source
│       │   ├── api/                   # Axios API clients + unit tests
│       │   ├── auth/                  # AuthProvider, ProtectedRoute, useAuth
│       │   ├── pages/                 # Route-level page components + component tests
│       │   └── types/                 # Shared TypeScript types
│       └── tests/
│           └── e2e/                   # Playwright end-to-end tests
│               ├── fixtures/          # Custom test fixtures (freshUser)
│               ├── auth.setup.ts      # Global auth setup (saves storageState)
│               ├── auth.spec.ts       # Registration, login, logout flows
│               ├── clients.spec.ts    # Client CRUD flows
│               ├── consent.spec.ts    # OAuth consent flows
│               └── profile.spec.ts    # Profile update flows
└── tests/
    ├── DMAuth.Tests.Unit/             # xUnit v3 unit tests
    └── DMAuth.Tests.Integration/      # xUnit v3 integration tests (EF Core InMemory + WebApplicationFactory)
```

### Layer Dependencies

```
Application → Domain
Infrastructure → Domain
Web → Application, Infrastructure
```

The Domain project has zero external dependencies. Application contains business logic and service implementations (TokenService, PasswordHasher). Infrastructure handles data persistence and external service integrations (EF Core, Key Vault). Web is the composition root that wires everything together via DI.

## Architecture

### CQRS-Lite

The project uses CQRS for structural organization, not for separate read/write databases. MediatR dispatches commands and queries through a pipeline with FluentValidation. Each feature is organized into its own folder:

```
Application/Features/{Feature}/
  Commands/{CommandName}/
    {CommandName}Command.cs
    {CommandName}CommandHandler.cs
    {CommandName}CommandValidator.cs
  Queries/{QueryName}/
    {QueryName}Query.cs
    {QueryName}QueryHandler.cs
    {QueryName}Dto.cs
```

See [docs/architecture-decisions/001-cqrs-lite.md](docs/architecture-decisions/001-cqrs-lite.md) for the full rationale.

### Domain Model

| Entity | Role |
|--------|------|
| **User** | Aggregate root. Manages identity, credentials, and profile. |
| **Client** | Aggregate root. Represents an OAuth client application registered with DM Auth. |
| **RefreshToken** | Tracks issued refresh tokens with rotation and revocation. |
| **AuthorizationCode** | Short-lived code for the OAuth authorization flow. |
| **Consent** | Records user consent per client per scope. |

All entity IDs use `Guid` (UNIQUEIDENTIFIER) with `NEWSEQUENTIALID()` for clustered index performance.

## API Reference

Swagger UI is available at `/swagger` in development. Key endpoints:

### OAuth 2.0 / OIDC

| Method | Path | Description |
|--------|------|-------------|
| GET | `/.well-known/openid-configuration` | OIDC discovery document |
| GET | `/.well-known/jwks.json` | JSON Web Key Set (public signing keys) |
| GET | `/connect/authorize` | Authorization endpoint |
| POST | `/connect/token` | Token endpoint (code exchange, refresh) |
| POST | `/connect/revoke` | Token revocation (RFC 7009) |
| GET | `/connect/userinfo` | OIDC UserInfo endpoint |

### User Management

| Method | Path | Description |
|--------|------|-------------|
| POST | `/api/users/register` | Register a new account |
| POST | `/api/users/login` | Login (sets session cookie) |
| POST | `/api/users/logout` | Logout |
| GET | `/api/users/me` | Get current user profile |
| PUT | `/api/users/me` | Update profile |
| POST | `/api/users/me/change-password` | Change password |

### Client Management

| Method | Path | Description |
|--------|------|-------------|
| GET | `/api/clients` | List your registered clients |
| POST | `/api/clients` | Register a new OAuth client |
| GET | `/api/clients/{id}` | Get client details |
| PUT | `/api/clients/{id}` | Update client |
| DELETE | `/api/clients/{id}` | Deactivate client |

## OAuth 2.0 Flow

DM Auth implements the Authorization Code flow with PKCE (RFC 7636):

```
┌──────────┐                              ┌──────────┐                              ┌──────────┐
│  Client   │                              │  DM Auth │                              │  User    │
│  App      │                              │  Server  │                              │  Browser │
└─────┬────┘                              └─────┬────┘                              └─────┬────┘
      │                                         │                                         │
      │  1. Generate code_verifier +             │                                         │
      │     code_challenge = SHA256(verifier)    │                                         │
      │                                         │                                         │
      │  2. Redirect to /connect/authorize ───────────────────────────────────────────────>│
      │     ?response_type=code                  │                                         │
      │     &client_id=X                         │                                         │
      │     &redirect_uri=Y                      │                                         │
      │     &scope=openid profile email          │                                         │
      │     &state=Z                             │                                         │
      │     &code_challenge=CC                   │                                         │
      │     &code_challenge_method=S256          │                                         │
      │                                         │                                         │
      │                                         │  3. Show login page (if not logged in) ──>│
      │                                         │                                         │
      │                                         │  4. User authenticates <─────────────────│
      │                                         │                                         │
      │                                         │  5. Show consent screen ────────────────>│
      │                                         │     (requested scopes, client name)      │
      │                                         │                                         │
      │                                         │  6. User grants consent <────────────────│
      │                                         │                                         │
      │  7. Redirect to redirect_uri <───────────────────────────────────────────────────── │
      │     ?code=AUTH_CODE&state=Z              │                                         │
      │                                         │                                         │
      │  8. POST /connect/token ────────────────>│                                         │
      │     grant_type=authorization_code        │                                         │
      │     &code=AUTH_CODE                      │                                         │
      │     &redirect_uri=Y                      │                                         │
      │     &client_id=X                         │                                         │
      │     &code_verifier=CV                    │                                         │
      │                                         │                                         │
      │  9. Receive tokens <─────────────────────│                                         │
      │     { access_token, id_token,            │                                         │
      │       refresh_token, expires_in }        │                                         │
      │                                         │                                         │
```

### Supported Scopes

| Scope | Claims Returned |
|-------|----------------|
| `openid` | `sub` (required for OIDC) |
| `profile` | `name`, `preferred_username` |
| `email` | `email`, `email_verified` |
| `offline_access` | Enables refresh tokens |

## ASP.NET Core Client Package (DMAuth.AspNetCore)

`DMAuth.AspNetCore` is a NuGet package that signs the users of an ASP.NET Core app in with DM Auth, as a confidential client. It registers cookie authentication and the OpenID Connect handler (Authorization Code + PKCE), keeps the session in a cookie on the app, refreshes the access token when it expires, and revokes the refresh token at sign-out. Its source is `src/DMAuth.AspNetCore/`; [the sample app](samples/DMAuth.AspNetCore.Sample/README.md) (`samples/DMAuth.AspNetCore.Sample/README.md`) runs it against a local DM Auth.

### Register the Client at DM Auth

The app needs a **Confidential** client registered at DM Auth with:

- redirect URI `<app origin>/signin-oidc`, e.g. `https://app.example.com/signin-oidc` (the package uses the OpenID Connect handler's default callback path)
- scopes `openid profile email offline_access`

DM Auth shows the client secret once, when the client is created; keep it for the configuration below.

### Install

```bash
dotnet add package DMAuth.AspNetCore
```

### Configure

Register the package in `Program.cs`, binding `Authority`, `ClientId` and `ClientSecret` from configuration, and register authorization beside it:

```csharp
builder.Services.AddDmAuth(options =>
{
	options.Authority = builder.Configuration["DmAuth:Authority"];
	options.ClientId = builder.Configuration["DmAuth:ClientId"];
	options.ClientSecret = builder.Configuration["DmAuth:ClientSecret"];
});
builder.Services.AddAuthorization();
```

`AddDmAuth` registers authentication only: no authorization services, no authorization policy, no fallback policy and no CORS policy. An app that calls `app.UseAuthorization()` or `RequireAuthorization()` needs `builder.Services.AddAuthorization()` as well, as above.

Non-secret values go in `appsettings.json`; the secret stays `null` there and in every `appsettings.{Environment}.json`:

```json
{
  "DmAuth": {
    "Authority": "https://localhost:7259",
    "ClientId": "",
    "ClientSecret": null
  }
}
```

The client secret comes from user secrets in development and from Key Vault in production, and is never committed:

```bash
dotnet user-secrets set "DmAuth:ClientSecret" "<client secret>" --project <your app project>
```

In Key Vault the secret is named `DmAuth--ClientSecret`, which maps to `DmAuth:ClientSecret` (see [Configuration](#configuration)).

`AddDmAuth` validates the options inside the call: a missing, empty or whitespace `Authority`, `ClientId` or `ClientSecret`, or an `Authority` that is not an absolute `https` URI, throws an `InvalidOperationException` naming the property, so a bad configuration fails startup rather than the first sign-in. No exception message or log line contains the secret.

`Authority` is DM Auth's issuer URL.

### Optional Settings

These options change the package's defaults. An app that sets none of them keeps the default column:

| Option | Default | When set |
|---|---|---|
| `SessionCookieName` | unset: the session cookie is named `DMAuth.AspNetCore.Session`, which does not collide with DM Auth's own cookie on `localhost` | renames the session cookie to this value |
| `RequireSecureCookies` | `false`: the session, correlation and nonce cookies follow the request (`SameAsRequest`), so they are Secure over https only | `true`: all three cookies are always Secure, over http too |
| `SignInFailureRedirectUri` | unset: a failed sign-in callback surfaces as the OpenID Connect handler's exception, as in 0.2.0 | a denied or failed sign-in callback (`/signin-oidc`) is redirected to this value, with nothing appended, and logged as a warning |
| `ApiMode` | `false`: an unauthenticated request to a protected endpoint gets the OpenID Connect challenge, a redirect to DM Auth, and a forbidden one the cookie handler's access-denied redirect | `true`: those requests get 401 and 403 instead of a redirect, except that a request whose session refresh was unavailable gets 503 (see [API Mode](#api-mode)) |
| `AllowedReturnOrigins` | empty: only local return URLs are honoured | `GET /auth/login` may also return to the listed origins (see [Separate Front End](#separate-front-end)); each entry is an absolute `http` or `https` origin, such as `http://localhost:5173`, with no path, query, fragment or userinfo, and no trailing slash |

The package does not read the host environment. An app that wants Secure cookies everywhere except in development says so from its own environment check, inside the `AddDmAuth` call:

```csharp
options.RequireSecureCookies = !builder.Environment.IsDevelopment();
options.SignInFailureRedirectUri = "/sign-in-failed";
```

`AddDmAuth` validates these options too, and an invalid one throws the same `InvalidOperationException` naming the property. A null or empty value counts as unset, and so does a null or empty `AllowedReturnOrigins` list; an empty entry in that list does not.

- `SessionCookieName` must be a valid cookie name: printable ASCII with no space and none of `( ) < > @ , ; : \ " / [ ] ? = { }`.
- `SignInFailureRedirectUri` must be an absolute `http` or `https` URI, or a local path: `/` itself, or a `/` followed by neither `/` nor `\`, with no control character. Any other value, such as `//host` or `relative/path`, fails startup.
- Every entry of `AllowedReturnOrigins` must be an absolute `http` or `https` origin: a scheme, a host and an optional port, with no path, query, fragment or userinfo, and no trailing slash. Any other entry, an empty one included, fails startup, and the message gives its index in the list.

#### API Mode

With `ApiMode` set to `true`, the app answers status codes that a script can read, with an `application/problem+json` body and no redirect:

| Request | Status | `title` |
|---|---|---|
| unauthenticated, to a protected endpoint | 401 | `Sign-in is required.` |
| signed in but forbidden | 403 | `Access is denied.` |

The exception to the 401 is a request whose session refresh was unavailable: it answers 503 (see [Session Refresh](#session-refresh)).

`GET /auth/login` still redirects to DM Auth, so send the browser there to sign the user in.

### Session Refresh

On each request the session cookie authenticates, the package compares the session's saved `expires_at` with the current time. When it has passed, the package redeems the refresh token at DM Auth, saves the new tokens and reissues the session cookie. A session whose `expires_at` is missing or unreadable counts as expired and refreshes too. When DM Auth's answer carries no usable `expires_in`, the package saves an `expires_at` 5 minutes ahead.

A refresh that does not succeed is either refused or unavailable:

| Outcome | When | What happens |
|---|---|---|
| Refused | DM Auth answers the refresh with 400 or 401, or the session has no refresh token | The session ends: the cookie is deleted and the request is unauthenticated, so a protected endpoint redirects to DM Auth, or answers 401 in API mode. |
| Unavailable | DM Auth cannot be reached, its discovery document cannot be read, the 10-second timeout elapses, or DM Auth answers the refresh with any other status or a malformed answer | The cookie is kept and only this request is unauthenticated. A challenge in it answers 503 `application/problem+json` titled `The session could not be refreshed.`, with or without API mode and with no redirect. An endpoint that allows anonymous access runs as for an anonymous user. The next request refreshes again. |

Concurrent requests that carry the same refresh token share one refresh: DM Auth receives one call, and every waiting request gets its outcome. A request that is aborted while it waits does not end the refresh for the others. A request that still carries the old cookie within 30 seconds after a successful refresh reuses its result, unless the same process has signed the session out since. A refused or unavailable outcome is not kept for later requests.

The shared refresh is held in process memory, keyed by a SHA-256 hash of the refresh token and never by the token itself, so several instances of an app do not share it. Even on a single instance, an old cookie that arrives after those 30 seconds, or after that sign-out, starts a new refresh with a spent refresh token. With several instances, the same happens when two of them refresh the same session at the same moment, or when an old cookie reaches a second instance after the first has already refreshed. DM Auth refuses a spent token, and its refresh token reuse detection (see [Security](#security)) can then end the session.

### Endpoints (Opt-In)

`AddDmAuth` maps no endpoint. To get the login and logout endpoints, map them:

```csharp
app.MapDmAuthEndpoints();
```

Both allow anonymous access, so an app's fallback authorization policy cannot turn them into challenges:

- `GET /auth/login?returnUrl=<url>` signs the user in at DM Auth, then redirects to `returnUrl`; a user who is already signed in is redirected there at once. While the session's refresh is unavailable it answers 503, like any other challenge (see [Session Refresh](#session-refresh)). A local return URL is honoured: one that starts with a single `/` followed by neither `/` nor `\`, e.g. `/orders`, or is `/` itself, and that contains no control character (U+0000–U+001F, or U+007F) anywhere. An absolute return URL is honoured only when its scheme, host and port equal an origin listed in `AllowedReturnOrigins` (see [Separate Front End](#separate-front-end)), and not when it holds userinfo, a backslash, whitespace or a control character. Anything else, whether absent, empty, absolute on an origin that is not listed, protocol-relative (`//host`), `/\host` or holding a control character, goes to `/`. A browser's URL parser strips a tab or a newline, so `/`, a tab and `/host` would reach the browser as `//host`.
- `POST /auth/logout` requires the header `X-Requested-With: XMLHttpRequest`, exactly one value matched case-sensitively, as its guard against cross-site request forgery: the endpoint reads no body, so nothing else forces a CORS preflight, and a page on another origin cannot send a custom header unless the app's CORS policy admits it. It checks the header before the session: without it, it answers `400 Bad Request` with `{"message": "The X-Requested-With header is missing or invalid."}` and leaves any session intact. With it, it signs the user out and answers `204 No Content`, or `401 Unauthorized` when the request has no session or its refresh was refused. A request whose refresh is unavailable is still signed out, with 204. Because it answers 204, call it from script, sending the header, and reload the page: a plain form post leaves the page unchanged.

An app that maps its own logout injects `IDmAuthSignOut` and calls `SignOutAsync`, which returns `true` after signing out, including while the refresh is unavailable, and `false` when the request has no session or its refresh was refused. `IDmAuthSignOut` checks no header, so such an endpoint owns its own CSRF guard:

```csharp
app.MapPost("/account/sign-out", async (HttpContext httpContext, IDmAuthSignOut signOut, CancellationToken cancellationToken) =>
{
	var requestedWith = httpContext.Request.Headers.XRequestedWith;

	if (requestedWith.Count != 1 || !string.Equals(requestedWith[0], "XMLHttpRequest", StringComparison.Ordinal))
	{
		return Results.BadRequest();
	}

	return await signOut.SignOutAsync(httpContext, cancellationToken) ? Results.Redirect("/") : Results.Unauthorized();
});
```

### Separate Front End

A front end on an origin of its own, such as a Vite or Angular development server, can use the endpoints above. List its origin in `AllowedReturnOrigins`, in `appsettings.Development.json` for development. `http://localhost:5173` is Vite's default and `http://localhost:4200` is Angular's; keep the one you use:

```json
{
  "DmAuth": {
    "AllowedReturnOrigins": [
      "http://localhost:5173",
      "http://localhost:4200"
    ]
  }
}
```

The example in [Configure](#configure) sets its properties one by one, so it does not read this list. Bind the list beside them:

```csharp
builder.Services.AddDmAuth(options =>
{
	options.Authority = builder.Configuration["DmAuth:Authority"];
	options.ClientId = builder.Configuration["DmAuth:ClientId"];
	options.ClientSecret = builder.Configuration["DmAuth:ClientSecret"];
	builder.Configuration
		.GetSection("DmAuth:AllowedReturnOrigins")
		.Bind(options.AllowedReturnOrigins);
});
```

To sign in, the front end sends the browser to the app's `/auth/login`, here with the app on `http://localhost:5080`, and passes the return URL through `encodeURIComponent`:

```javascript
const app = 'http://localhost:5080';

window.location.assign(`${app}/auth/login?returnUrl=${encodeURIComponent(window.location.href)}`);
```

The package registers no CORS policy, so the app must register one that allows the front end's origin, with credentials, for `POST /auth/logout`, including its `X-Requested-With` header. This one allows the same origins to call every endpoint of the app, so list only origins you trust with a signed-in user's data, and add the methods and headers your own endpoints need. Write each entry without a default port, `https://app.example.com` rather than `https://app.example.com:443`: the return from sign-in works with either, but a browser's `Origin` header never carries a default port, so this policy does not match the second form and the browser blocks the script calls:

```csharp
var frontEndOrigins = builder.Configuration
	.GetSection("DmAuth:AllowedReturnOrigins")
	.Get<string[]>() ?? [];

builder.Services.AddCors(cors =>
	cors.AddDefaultPolicy(policy =>
		policy
			.WithOrigins(frontEndOrigins)
			.WithMethods("GET", "POST")
			.WithHeaders("X-Requested-With")
			.AllowCredentials()));

var app = builder.Build();

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapDmAuthEndpoints();
```

The script's request must include credentials, or the browser leaves the session cookie out:

```javascript
await fetch(`${app}/auth/logout`, {
  method: 'POST',
  credentials: 'include',
  headers: { 'X-Requested-With': 'XMLHttpRequest' },
});
```

Which separate origins work depends on the session cookie, which is SameSite Lax: a browser sends it with a script's call only when the front end and the app are on the same site.

- **Same site**: `localhost` on different ports, or subdomains of one domain of your own such as `app.example.com` and `api.example.com`, in both cases with the same scheme. Sign-in, sign-out and other script calls all work. `http://localhost:5173` and an app on `https://localhost` are not the same site.
- **Unrelated domains**: the front end can return from sign-in, but its script calls are not signed in, so `POST /auth/logout` answers them 401. The same goes for two apps under a shared hosting domain that is on the Public Suffix List, such as `azurewebsites.net`, because browsers treat each subdomain there as a site of its own.

### What Sign-Out Does

Sign-out ends the app's session and revokes the refresh token: it deletes the session cookie, drops the refresh result this process still holds for the session (see [Session Refresh](#session-refresh)), then revokes the saved refresh token at DM Auth's revocation endpoint. A revocation DM Auth refuses, or that fails or times out, is logged as a warning and sign-out still succeeds, because the cookie is already gone.

Sign-out also works while the session's refresh is unavailable, for example when DM Auth cannot be reached: it still deletes the session cookie and attempts the revocation, and `POST /auth/logout` answers 204.

The user's DM Auth session survives sign-out, because DM Auth has no end_session endpoint. Signing in to the app again goes back to DM Auth, which may answer without a login prompt.

### Releasing

The package version is the `<Version>` element of `src/DMAuth.AspNetCore/DMAuth.AspNetCore.csproj`; the project sets it itself, so the version `Directory.Build.props` gives the other projects does not apply. A release is a merged pull request: no tag is pushed and nothing is published by hand.

1. Bump `<Version>` in `src/DMAuth.AspNetCore/DMAuth.AspNetCore.csproj` by hand, in a pull request. The package's inputs are every path under `src/DMAuth.AspNetCore/` and the root `Directory.Build.props`. When a pull request changes one of them, the step `Check the DMAuth.AspNetCore version is not on nuget.org`, inside the required `Build and Test` check of `.github/workflows/ci-cd.yml`, asks nuget.org for that `<Version>` and fails the pull request when nuget.org already has it:

   ```text
   ::error::DMAuth.AspNetCore 0.1.0 is already on nuget.org: bump <Version> in src/DMAuth.AspNetCore/DMAuth.AspNetCore.csproj
   ```

   The step also fails, with the reason, when nuget.org cannot be asked. A pull request that changes no package input passes it without asking nuget.org.
2. Merge the pull request. A merge to `main` that touches the package's inputs (or `.github/workflows/publish-aspnetcore.yml` or `.github/scripts/check-package-version.mjs`) runs `.github/workflows/publish-aspnetcore.yml`, which first asks nuget.org whether it has the version and then, whatever the answer, builds and tests `src/DM-Auth.sln` in Release and packs the package. It publishes only a version nuget.org does not have, through [nuget.org Trusted Publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing), from a job that runs in the GitHub environment `nuget`. No API key is stored in the repository or the environment.
3. After the push, the workflow records the release: it creates the tag `aspnetcore-v<version>` at the run's commit and a GitHub release with generated notes. The tag and the release trigger nothing.

A published version can be unlisted on nuget.org but never deleted ([Microsoft Learn: Deleting packages](https://learn.microsoft.com/nuget/nuget-org/policies/deleting-packages)), so a merge of a new `<Version>` is permanent. A bad release is unlisted and followed by a higher version.

The `Build and Test` job in `.github/workflows/ci-cd.yml` also packs the package on every run, so a change that breaks packing fails its pull request rather than the release. [ADR-013](docs/architecture-decisions.md#adr-013-publish-dmauthaspnetcore-from-main-through-nugetorg-trusted-publishing) records why the package is released this way.

#### Re-runs and Manual Runs

- A run whose version is already on nuget.org pushes nothing and creates no tag and no release.
- A manual run (**Run workflow** on `Publish DMAuth.AspNetCore`) on `main` behaves as a merge. On any other branch it only builds, tests and packs; the publish job is skipped.
- When the push succeeded and the release step failed, the run fails, and **Re-run failed jobs** is the recovery: it reruns the publish job with that run's build outputs, its push is a no-op (`--skip-duplicate`), and the release is created at that run's own commit.
- **Re-run all jobs** asks nuget.org again. Once nuget.org lists the version, the publish job is skipped and nothing is created; before it lists it, the publish job runs, its push is a no-op, and its release step fails if the release already exists.
- When the run can no longer be re-run (GitHub allows re-runs up to 30 days after a run, per [GitHub Docs: Re-running workflows and jobs](https://docs.github.com/en/actions/how-tos/manage-workflow-runs/re-run-workflows-and-jobs)), create the tag and release by hand:

  ```bash
  gh release create aspnetcore-v<version> --target <the run's commit SHA> --generate-notes
  ```

#### One-Time Setup

Both must exist before the first merge that publishes:

1. On nuget.org, signed in as the package's owner, add a Trusted Publishing policy (your username, then **Trusted Publishing**) with these four fields:
   - Repository Owner: `dmarquez-dev`
   - Repository: `dm-auth`
   - Workflow File: `publish-aspnetcore.yml` (the file name only, without `.github/workflows/`)
   - Environment: `nuget`

   Select one scope, **Push new packages and package versions**, and leave the scopes for unlisting or relisting and for staging unselected: the workflow only pushes, and a version is unlisted by hand. Set the glob pattern to `DMAuth.AspNetCore`. The scopes decide which publishing actions the policy allows and the glob pattern decides which packages it applies to ([Microsoft Learn: Trusted Publishing on nuget.org, Select Scopes](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing#select-scopes)). A policy applies to all packages its owner owns ([Microsoft Learn: Trusted Publishing on nuget.org, Policy Ownership](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing#policy-ownership)), so the glob pattern `DMAuth.AspNetCore` keeps this workflow from pushing any other package the owner has.
2. On GitHub, in the repository's **Settings**, **Environments**, create the environment `nuget` with deployment branches limited to `main` (**Selected branches and tags**, one rule: `main`) and no required reviewer. In it, add the environment secret `NUGET_USER` holding the nuget.org profile name (the username, not the e-mail address) of the package's owner.

## Configuration

In production, all sensitive secrets are stored in Azure Key Vault using the `--` double-dash naming convention, which maps directly onto the ASP.NET Core `IConfiguration` hierarchy (e.g. `ConnectionStrings--DmAuth` → `ConnectionStrings:DmAuth`).

### Key Vault Secrets

The table below is the production source of these values. Development does not read it: `appsettings.Development.json` sets `KeyVault:Enabled` to `false` and supplies the `localhost\Dev` connection string, and the signing key comes from user secrets (see [§ 3](#3-set-up-the-development-environment)).

| Key Vault secret name | Maps to `IConfiguration` key | Description |
|---|---|---|
| `Jwt--RsaPrivateKeyPem` | `Jwt:RsaPrivateKeyPem` | RSA 2048-bit private key (PEM-encoded) used to sign JWTs |
| `ConnectionStrings--DmAuth` | `ConnectionStrings:DmAuth` | SQL Server connection string; in production `Server=.\SQLEXPRESS;Database=DMAuth;Trusted_Connection=True;TrustServerCertificate=True`, created by `infra/dmauth.bicep` |
| `ConnectionStrings--ApplicationInsights` | `ConnectionStrings:ApplicationInsights` | Application Insights connection string |

### Non-secret settings

Three non-secret settings control the vault:

- `KeyVault:Enabled` (default `true`) turns the Key Vault provider on; Development sets it to `false`.
- `ConnectionStrings:KeyVault` is the vault URI, which `Program.cs` reads with `GetConnectionString("KeyVault")` when the vault is enabled; in production it is set as the environment variable `ConnectionStrings__KeyVault` on the `DMAuthApi` IIS app pool (see [docs/deployment.md](docs/deployment.md)).
- `KeyVault:DataProtectionKeyId` (default `""`) is the identifier of the Key Vault key that encrypts the ASP.NET Core Data Protection key ring, in the form `https://<vault>.vault.azure.net/keys/<name>` (a version segment may follow the name); in production it is set as the environment variable `KeyVault__DataProtectionKeyId` on the `DMAuthApi` IIS app pool. It is read only when `KeyVault:Enabled` is `true`; Development and the integration test host run with the vault disabled, so the setting is neither read nor validated there. When the vault is enabled and the setting is absent, empty, or not an absolute `https` URI, startup fails with an `InvalidOperationException` whose message is `KeyVault:DataProtectionKeyId must be the absolute https URI of a Key Vault key when KeyVault:Enabled is true.`

### Required startup settings

The API validates its JWT and OAuth settings when it starts and fails at startup, with an `OptionsValidationException` naming each failing value, unless:

- `Jwt:RsaPrivateKeyPem`, `Jwt:Issuer`, `Jwt:Audience` and `OAuth:ClientIdPrefix` are set (a whitespace-only value counts as unset), and
- `Jwt:AccessTokenExpiryMinutes` and `Jwt:IdTokenExpiryMinutes` are each at least `1`.

Non-sensitive settings kept in `appsettings.json`:

```json
{
  "Jwt": {
    "Issuer": "",
    "Audience": "",
    "AccessTokenExpiryMinutes": 15,
    "IdTokenExpiryMinutes": 60
  },
  "AuthorizationCode": {
    "ExpiryMinutes": 5
  },
  "Cors": {
    "AllowedOrigins": []
  },
  "ConnectionStrings": {
    "KeyVault": ""
  },
  "KeyVault": {
    "Enabled": true,
    "DataProtectionKeyId": ""
  }
}
```

## Testing

The project has three test tiers:

| Tier | Stack | Location | Requires live API? |
|------|-------|----------|--------------------|
| .NET unit | xUnit v3 + FluentAssertions + NSubstitute | `tests/DMAuth.Tests.Unit/` | No |
| .NET integration | xUnit v3 + EF Core InMemory + WebApplicationFactory | `tests/DMAuth.Tests.Integration/` | No |
| Frontend unit/component | Vitest + Testing Library | `src/DMAuth.Client/src/**/*.test.{ts,tsx}` | No |
| Frontend e2e | Playwright (Chromium) | `src/DMAuth.Client/tests/e2e/` | Yes |

---

### .NET Unit Tests

Tests domain logic, application handlers, and services in complete isolation using NSubstitute mocks.

```bash
dotnet test tests/DMAuth.Tests.Unit
```

**Validating results:** xUnit v3 prints a summary to the terminal (`X passed, 0 failed`). For a detailed breakdown by test class, add `--logger "console;verbosity=detailed"`.

---

### .NET Integration Tests

Tests HTTP endpoints and the full request pipeline using `WebApplicationFactory` with an EF Core InMemory database and a test RSA key. No external dependencies (SQL Server, Key Vault) required.

```bash
dotnet test tests/DMAuth.Tests.Integration
```

**Code coverage (.NET):**

```bash
dotnet test --collect:"XPlat Code Coverage"
# Coverage reports land in tests/*/TestResults/*/coverage.cobertura.xml
# To generate an HTML report, install reportgenerator first:
dotnet tool install -g dotnet-reportgenerator-globaltool
reportgenerator -reports:"tests/**/coverage.cobertura.xml" -targetdir:"coverage-report" -reporttypes:Html
```

Then open `coverage-report/index.html` in a browser.

---

### Frontend Unit & Component Tests (Vitest)

Tests React components, hooks, and API client functions using jsdom and Testing Library. No browser or live API needed.

#### First-time setup

```bash
cd src/DMAuth.Client
npm install
```

#### Running tests

```bash
# Single run (CI-style)
npm test

# Watch mode (re-runs on file save)
npm run test:watch

# With coverage report
npm run test:coverage
```

**Validating results:** Vitest prints a per-file summary. Pass/fail counts appear at the bottom:

```
Test Files  9 passed (9)
     Tests  43 passed (43)
```

**Coverage report:** After `npm run test:coverage`, open `src/DMAuth.Client/coverage/index.html`. Aim for ≥ 80 % statement coverage on `src/api/` and `src/pages/`.

See [.sir/disciplines/client-tests.md](.sir/disciplines/client-tests.md) for the Vitest conventions, patterns, and anti-patterns used in this project.

---

### Frontend End-to-End Tests (Playwright)

Drives a real Chromium browser against the full running stack (Vite dev server + .NET API). Tests register/login, client CRUD, the OAuth consent flow, and profile management.

#### Prerequisites

1. **Node packages** — `cd src/DMAuth.Client && npm install` (installs `@playwright/test`).
2. **Chromium browser** — run once after installing:
   ```bash
   npx playwright install chromium
   ```
3. **Running .NET API** — start the backend before running e2e tests:
   ```bash
   dotnet run --project src/DMAuth.Web --launch-profile https
   ```
   The API must be reachable at `https://localhost:7259` (the default Vite proxy target).

#### Running tests

All commands run from `src/DMAuth.Client/`:

```bash
# Headless run (all tests)
npm run e2e

# Interactive UI mode — step through tests, inspect trace timeline
npm run e2e:ui

# Single spec file
npx playwright test tests/e2e/auth.spec.ts

# Keep the browser visible (headed mode)
npx playwright test --headed
```

**Validating results:** After a run, Playwright generates an HTML report:

```bash
npx playwright show-report
```

The report opens in your browser and shows pass/fail per test, screenshots on failure, and execution traces. Traces can be opened with the Playwright Trace Viewer for a step-by-step replay of what the browser did.

#### How auth is handled

On the first run, the `setup` project registers a shared e2e test account (`e2e-shared@dmauth.test`) and stores the session in `tests/e2e/.auth/user.json` (gitignored). All subsequent tests in the `chromium` project start pre-authenticated using that stored session, so they never repeat the login flow. Tests in `auth.spec.ts` override this with `test.use({ storageState: { cookies: [], origins: [] } })` so they run unauthenticated. The `profile.spec.ts` tests use a `freshUser` fixture that registers a new unique user per test for full isolation.

#### Overriding the base URL

If the Vite dev server runs on a different port, set `PLAYWRIGHT_BASE_URL`:

```bash
PLAYWRIGHT_BASE_URL=http://localhost:3000 npm run e2e
```

See [.sir/disciplines/client-tests.md](.sir/disciplines/client-tests.md) for the Playwright conventions and fixture patterns used in this project.

## Deployment

Production runs on one shared Windows Server VM in Azure: IIS serves the API (site `DMAuthApi`) and the SPA (site `DMAuthSpa`) under two host names, SQL Server Express on the same VM holds the database, and Key Vault and Application Insights remain Azure services. The environment is defined as Bicep under [`infra/`](infra/), and [docs/deployment.md](docs/deployment.md) is the runbook: prerequisites, deployment order, secret seeding, the API's settings, certificates, migrations, the first deployment and the post-deploy checks. The decision is recorded in ADR-011 of the [Architecture Decision Records](docs/architecture-decisions.md).

## Security

- **PKCE mandatory** for all clients (S256 only) — prevents authorization code interception
- **Authorization codes stored as SHA-256 hashes** — codes cannot be extracted from a database breach
- **Refresh tokens stored as SHA-256 hashes** — same protection as auth codes
- **Refresh token rotation enforced** — each refresh issues a new token and revokes the old one
- **Refresh token reuse detection** — if a revoked token is presented, the entire token family is revoked (indicates theft)
- **Passwords hashed with BCrypt** (work factor 12) — industry standard for password storage
- **Password policy** — minimum 8 characters, at least one number, at least one special character
- **Short-lived access tokens** (15 minutes) — limits window of misuse
- **Redirect URI exact match** — no wildcards or partial matches
- **Client secrets shown once** — displayed only at creation, never retrievable again
- **Session cookies** — HttpOnly, Secure, SameSite=Strict for the dashboard

See the [Architecture Decision Records](docs/architecture-decisions.md) for detailed rationale behind each security decision.

## Commit Message Convention

Commit messages follow the format:

```
type(scope) Summary

Optional body with additional context, reasoning, or details.
```

### Types

| Type | Usage |
|------|-------|
| `feat` | New feature or capability |
| `fix` | Bug fix |
| `refactor` | Code restructuring with no behavior change |
| `docs` | Documentation only |
| `test` | Adding or updating tests |
| `chore` | Build config, dependencies, tooling, CI/CD |
| `style` | Formatting, whitespace, naming (no logic change) |

### Scopes

Scope identifies the area of the codebase affected. Examples:

| Scope | Area |
|-------|------|
| `domain` | DMAuth.Domain (entities, value objects, domain services) |
| `application` | DMAuth.Application (commands, queries, handlers) |
| `infrastructure` | DMAuth.Infrastructure (EF Core, repositories, services) |
| `web` | DMAuth.Web (controllers, middleware, startup) |
| `spa` | dmauth-web React SPA |
| `auth` | OAuth/OIDC flow (cross-cutting across layers) |
| `users` | User account management feature |
| `clients` | Client application management feature |
| `tokens` | Token generation, refresh, revocation |
| `architecture` | Solution structure, project scaffolding |
| `testing` | Test infrastructure, fixtures, helpers |
| `deps` | Dependency changes |

### Examples

```
feat(architecture) Scaffolded .NET solution structure
feat(users) Implemented user registration command and endpoint
feat(auth) Added authorization code exchange with PKCE validation
fix(tokens) Fixed refresh token reuse detection skipping revoked families
refactor(application) Extracted shared validation behavior into pipeline
docs(architecture) Added ADRs for CQRS-lite and JWT decisions
test(auth) Added integration tests for full OAuth authorization flow
chore(deps) Updated MediatR to v13
style(domain) Applied primary constructor convention to entities
```

## Roadmap

- [ ] Multi-factor authentication (TOTP/WebAuthn)
- [ ] External identity providers (Google, GitHub, Microsoft)
- [ ] Rate limiting and throttling
- [ ] Email verification flow
- [ ] Admin dashboard
- [ ] Client Credentials grant type (service-to-service)
- [ ] Breach detection (HaveIBeenPwned integration)
