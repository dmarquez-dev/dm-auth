<!-- frozen: 20261218-0016-dotnet-client-package, Gate 2 -->

# C1 — `DMAuth.AspNetCore` public API

Defined by T1 (registration, options, defaults, sign-out) and T2 (endpoint mapping). Called by T2 (sign-out, defaults), T3 (the sample app) and documented by T5 (README).
Markdown fallback: C# extension methods cannot be declared without bodies, so no compilable declaration-only form exists.

Every type below is `public`, in namespace `DMAuth.AspNetCore`, in assembly `DMAuth.AspNetCore` (project `src/DMAuth.AspNetCore/DMAuth.AspNetCore.csproj`). The file that declares each one is named, per the C# style discipline's one-type-per-file rule; consumers import the namespace, never redeclare a member. Every other type the package needs is `internal`.

## O1. `DmAuthOptions` — declared in `src/DMAuth.AspNetCore/DmAuthOptions.cs` (T1)

```csharp
public sealed class DmAuthOptions
{
	public string? Authority { get; set; }
	public string? ClientId { get; set; }
	public string? ClientSecret { get; set; }
}
```

| Member | Meaning | Valid value |
|---|---|---|
| `Authority` | DM Auth's issuer URL, e.g. `https://localhost:7259` | an absolute URI whose scheme is `https` |
| `ClientId` | the `client_id` DM Auth issued to the confidential client | not null, not empty, not whitespace |
| `ClientSecret` | that client's secret | not null, not empty, not whitespace |

All three default to `null`, so a configuration section that omits a key binds to `null`.

## O2. `DmAuthDefaults` — declared in `src/DMAuth.AspNetCore/DmAuthDefaults.cs` (T1)

```csharp
public static class DmAuthDefaults
{
	public const string HttpClientName = "DMAuth.AspNetCore";
	public const string SessionCookieName = "DMAuth.AspNetCore.Session";
	public const string LoginPath = "/auth/login";
	public const string LogoutPath = "/auth/logout";
}
```

- `HttpClientName`: the `IHttpClientFactory` named client every request to DM Auth goes through — discovery, JWKS, the code exchange, refresh and revocation. Its `Timeout` is 10 seconds. An app (or a test) adds handlers or a primary handler to this name with the ordinary `AddHttpClient(DmAuthDefaults.HttpClientName)` builder.
- `SessionCookieName`: the name of the session cookie. It differs from DM Auth's own `dm_auth_session`, because cookies on `localhost` are shared across ports.
- `LoginPath`, `LogoutPath`: the paths O5 maps.

## O3. `AddDmAuth` — declared in `src/DMAuth.AspNetCore/DmAuthServiceCollectionExtensions.cs` (T1)

```csharp
public static class DmAuthServiceCollectionExtensions
{
	public static IServiceCollection AddDmAuth(
		this IServiceCollection services,
		Action<DmAuthOptions> configure);
}
```

Returns `services`, for chaining.

### Validation (runs inside the call, before anything is registered)

`AddDmAuth` invokes `configure` once on a new `DmAuthOptions` and validates the result immediately, so a bad configuration fails the app's startup at the registration line, never at the first sign-in.

| Condition | Outcome |
|---|---|
| `services` or `configure` is `null` | `ArgumentNullException` |
| `Authority`, `ClientId` or `ClientSecret` is `null`, empty or whitespace | `InvalidOperationException`; the message contains the property name (`Authority`, `ClientId` or `ClientSecret`) of the first failing property in that order |
| `Authority` is not an absolute URI, or its scheme is not `https` | `InvalidOperationException`; the message contains `Authority` |

No exception message or log line ever contains the value of `ClientSecret`.

### What it registers

| Item | Value |
|---|---|
| Default scheme (authenticate, sign-in, sign-out) | `CookieAuthenticationDefaults.AuthenticationScheme` (`Cookies`) |
| Default challenge scheme | `OpenIdConnectDefaults.AuthenticationScheme` (`OpenIdConnect`) |
| Session cookie | name `DmAuthDefaults.SessionCookieName`, `HttpOnly = true`, `SameSite = Lax`, `SecurePolicy = SameAsRequest` |
| OIDC `Authority`, `ClientId`, `ClientSecret` | the validated option values |
| OIDC `SignInScheme` | `Cookies` |
| OIDC `ResponseType` | `code` |
| OIDC `ResponseMode` | `query` |
| OIDC `UsePkce` | `true` (the handler always sends `code_challenge_method=S256`) |
| OIDC client authentication | client_secret_post: the handler sends `client_id` and `client_secret` in the token request body; no `Authorization` header |
| OIDC `SaveTokens` | `true` (`access_token`, `refresh_token`, `id_token`, `token_type`, `expires_at` saved in the session cookie) |
| OIDC `MapInboundClaims` | `false` |
| OIDC `GetClaimsFromUserInfoEndpoint` | `false` |
| OIDC `TokenValidationParameters.NameClaimType` | `name` |
| OIDC `Scope` | exactly `openid`, `profile`, `email`, `offline_access` |
| OIDC `CallbackPath` | the handler default, `/signin-oidc` |
| OIDC correlation and nonce cookies | `HttpOnly = true`, `SameSite = Lax`, `SecurePolicy = SameAsRequest` |
| OIDC `Backchannel` | a client created from the named client `DmAuthDefaults.HttpClientName` (10 s timeout) |
| `TimeProvider` | `TimeProvider.System`, added only if no `TimeProvider` is registered; every expiry comparison the package makes reads the `TimeProvider` resolved from the app's services |

It registers no authorization policy, no fallback policy, no CORS policy and no endpoint.

### Session refresh (every request that authenticates with the session cookie)

| Condition | Effect |
|---|---|
| saved `expires_at` is absent or does not parse as a round-trip date | nothing; the request authenticates as before |
| saved `expires_at` is later than now | nothing |
| saved `expires_at` is at or before now, and the refresh succeeds | the request authenticates; the saved `access_token` and `refresh_token` are replaced by the response's (the old refresh token is kept only when the response carries none), `id_token` is replaced when the response carries one, `expires_at` becomes now plus the response's `expires_in` seconds in round-trip (`o`) format, and the session cookie is reissued in this response |
| saved `expires_at` is at or before now, and there is no saved refresh token or the refresh fails | the request is unauthenticated and this response deletes the session cookie |

The refresh is a `POST` to the `token_endpoint` from DM Auth's discovery document (read through the OIDC handler's configuration manager) through the named client, with form fields `grant_type=refresh_token`, `refresh_token`, `client_id` and `client_secret`, and no `Authorization` header.

A refresh **fails** when DM Auth answers a non-success status, when the call throws `HttpRequestException`, when the named client's timeout elapses, or when the response has no `access_token`. Each failure is logged once at `Warning` with the endpoint and status (or exception type) and never a token or the secret. A cancellation of the request's own token propagates as `OperationCanceledException`.

## O4. `IDmAuthSignOut` — declared in `src/DMAuth.AspNetCore/IDmAuthSignOut.cs` (T1)

```csharp
public interface IDmAuthSignOut
{
	Task<bool> SignOutAsync(
		HttpContext httpContext,
		CancellationToken cancellationToken);
}
```

`AddDmAuth` registers an internal implementation as a singleton. An app (and O5's logout endpoint) receives it by injection — a constructor parameter or a minimal-API handler parameter — never by resolving it from a service provider.

| Condition | Effect | Returns |
|---|---|---|
| `httpContext` is `null` | `ArgumentNullException` | — |
| the cookie scheme does not authenticate the request | no cookie written, no request to DM Auth | `false` |
| the request authenticates | 1. the session cookie is deleted in this response; 2. if a refresh token is saved, it is revoked at DM Auth | `true` |

The method authenticates the request with the cookie scheme itself, so it needs no endpoint authorization in front of it.

Revocation is a `POST` to the `revocation_endpoint` from DM Auth's discovery document through the named client, with form fields `token` (the saved refresh token), `client_id` and `client_secret`, and no `Authorization` header.

The cookie is deleted **before** the revocation call. A revocation that DM Auth refuses (non-success status), that throws `HttpRequestException`, that times out, or that cannot run because the discovery document names no `revocation_endpoint`, is logged once at `Warning` (never with a token or the secret) and the method still returns `true`. Only a cancellation of `cancellationToken` escapes, as `OperationCanceledException`, after the cookie is already deleted.

DM Auth has no end_session endpoint, so the user's DM Auth session survives; signing in again reaches DM Auth's authorize endpoint and DM Auth may answer it without a login prompt.

## O5. `MapDmAuthEndpoints` — declared in `src/DMAuth.AspNetCore/DmAuthEndpointRouteBuilderExtensions.cs` (T2)

```csharp
public static class DmAuthEndpointRouteBuilderExtensions
{
	public static IEndpointConventionBuilder MapDmAuthEndpoints(
		this IEndpointRouteBuilder endpoints);
}
```

Maps the two endpoints below, both carrying `AllowAnonymous` metadata so an app's fallback policy cannot turn them into challenges. Returns a convention builder covering both. `endpoints` `null` throws `ArgumentNullException`.

### `GET /auth/login?returnUrl=<url>`

A return URL is **local** when it starts with a single `/` followed by neither `/` nor `\`, or is exactly `/`, and it contains no control character (U+0000–U+001F or U+007F) anywhere. Anything else — absent, empty, absolute (`https://…`, `file:///…`, `javascript:…`), protocol-relative (`//host`), `/\host`, or carrying a control character (`/<TAB>/host`, which a browser's URL parser reads as `//host`) — resolves to `/`. *(Amended A1, E4.)*

| Condition | Response |
|---|---|
| the cookie scheme authenticates the request | `302 Found`, `Location` = the resolved return URL; no request to DM Auth |
| it does not | an OIDC challenge (`302 Found` to DM Auth's `authorization_endpoint`) whose `AuthenticationProperties.RedirectUri` is the resolved return URL, so after the callback the app redirects there |

### `POST /auth/logout`

No body is read. The handler takes `IDmAuthSignOut` as a parameter and calls `SignOutAsync` with the request's `HttpContext` and its `RequestAborted` token.

| Condition | Response |
|---|---|
| `SignOutAsync` returns `true` | `204 No Content` |
| it returns `false` | `401 Unauthorized`, no body |
