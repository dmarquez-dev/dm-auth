# DMAuth.AspNetCore

Sign-in, session refresh and sign-out against [DM Auth](https://github.com/dmarquez-dev/dm-auth) for a confidential ASP.NET Core app, from one registration call.

## Install

```shell
dotnet add package DMAuth.AspNetCore
```

## Register

```csharp
builder.Services.AddDmAuth(options =>
	builder.Configuration.GetSection("DmAuth").Bind(options));
builder.Services.AddAuthorization();

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();
app.MapDmAuthEndpoints();
```

`AddDmAuth` needs three settings, and fails the app's startup at the registration line when one is missing or when `Authority` is not an `https` URL:

| Setting | Value |
|---|---|
| `Authority` | DM Auth's issuer URL, for example `https://localhost:7259` |
| `ClientId` | the `client_id` of a **Confidential** client registered at DM Auth |
| `ClientSecret` | that client's secret, from user secrets or a key vault; never commit it |

Register the client at DM Auth with the redirect URI `<app origin>/signin-oidc` and the scopes `openid profile email offline_access`.

## What it registers

- Cookie authentication as the default scheme, with the session cookie `DMAuth.AspNetCore.Session` (HttpOnly, SameSite Lax).
- OpenID Connect against DM Auth as the challenge scheme: authorization code flow with PKCE (S256), client_secret_post, the access, refresh and ID tokens saved in the session, `sub` and `name` claims as DM Auth issues them.
- Every request to DM Auth goes through the named `HttpClient` `DMAuth.AspNetCore` (10 s timeout).

It registers no authorization policy, no fallback policy, no CORS policy and no endpoint.

## Session refresh

When a request's saved access token has expired, the package refreshes it with the refresh token and reissues the session cookie. When the refresh fails, the request is unauthenticated and the session cookie is deleted.

## Sign-out

`MapDmAuthEndpoints()` maps `GET /auth/login?returnUrl=` (only a local return URL is honoured; anything else goes to `/`) and `POST /auth/logout` (204, or 401 with no session). `POST /auth/logout` requires the header `X-Requested-With: XMLHttpRequest` as its guard against cross-site request forgery, and answers 400 Bad Request without it, before looking at the session and leaving any session intact; send it from script:

```javascript
fetch('/auth/logout', { method: 'POST', headers: { 'X-Requested-With': 'XMLHttpRequest' } });
```

An app that maps its own logout endpoint injects `IDmAuthSignOut` and calls `SignOutAsync`. `IDmAuthSignOut` checks no header, so that endpoint owns its own CSRF guard.

Sign-out deletes the session cookie and revokes the refresh token at DM Auth. DM Auth has no end_session endpoint, so the user's DM Auth session survives, and signing in again may not prompt for a password.
