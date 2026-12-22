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

`AddDmAuth` needs the first three settings below; the others are optional. It fails the app's startup at the registration line when a required setting is missing, when `Authority` is not an `https` URL, or when an optional setting is invalid:

| Setting | Default | Value |
|---|---|---|
| `Authority` | required | DM Auth's issuer URL, for example `https://localhost:7259` |
| `ClientId` | required | the `client_id` of a **Confidential** client registered at DM Auth |
| `ClientSecret` | required | that client's secret, from user secrets or a key vault; never commit it |
| `SessionCookieName` | unset: `DMAuth.AspNetCore.Session` | the session cookie's name: printable ASCII with no space and none of `( ) < > @ , ; : \ " / [ ] ? = { }` |
| `RequireSecureCookies` | `false`: Secure on https requests only (`SameAsRequest`) | `true` makes the session, correlation and nonce cookies always Secure |
| `SignInFailureRedirectUri` | unset: the OpenID Connect handler's exception surfaces | where a denied or failed sign-in callback is redirected: an absolute `http` or `https` URI, or a local path such as `/sign-in-failed` |
| `ApiMode` | `false`: redirects, to DM Auth when unauthenticated and to the cookie handler's access-denied path when forbidden | `true` answers 401 (`Sign-in is required.`) and 403 (`Access is denied.`) as `application/problem+json` with no redirect, except that a request whose refresh was unavailable answers 503 (see Session refresh below); `GET /auth/login` still signs in through DM Auth |
| `AllowedReturnOrigins` | empty: only local return URLs are honoured | a list of the other origins `GET /auth/login` may return to (see Separate front end below); each entry is an absolute `http` or `https` origin, such as `http://localhost:5173`, with no path, query, fragment or userinfo, and no trailing slash |

A null or empty optional setting counts as unset, and so does a null or empty `AllowedReturnOrigins` list. An entry in that list that is not such an origin, an empty entry included, is invalid and fails startup. The package does not read the host environment, so an app that wants Secure cookies outside development sets that itself, inside the `AddDmAuth` call: `options.RequireSecureCookies = !builder.Environment.IsDevelopment();`.

Register the client at DM Auth with the redirect URI `<app origin>/signin-oidc` and the scopes `openid profile email offline_access`.

## What it registers

- Cookie authentication as the default scheme, with the session cookie `DMAuth.AspNetCore.Session` unless `SessionCookieName` renames it (HttpOnly, SameSite Lax).
- OpenID Connect against DM Auth as the default challenge scheme (with `ApiMode`, the cookie scheme takes that role and `GET /auth/login` starts the sign-in): authorization code flow with PKCE (S256), client_secret_post, the access, refresh and ID tokens saved in the session, `sub` and `name` claims as DM Auth issues them.
- Every request to DM Auth goes through the named `HttpClient` `DMAuth.AspNetCore` (10 s timeout).

It registers no authorization policy, no fallback policy, no CORS policy and no endpoint.

## Session refresh

When a request's saved access token has expired, the package refreshes it with the refresh token and reissues the session cookie. A session whose saved `expires_at` is missing or unreadable refreshes too, and when DM Auth's answer carries no usable `expires_in`, the package saves an `expires_at` 5 minutes ahead.

A refresh that does not succeed has one of two outcomes:

- **Refused**: DM Auth answers the refresh with 400 or 401, or the session has no refresh token. The session ends: the cookie is deleted and the request is unauthenticated.
- **Unavailable**: DM Auth cannot be reached, its discovery document cannot be read, the 10-second timeout elapses, or DM Auth answers the refresh with any other status or a malformed answer. The cookie is kept and only this request is unauthenticated. A challenge in it, including the one `GET /auth/login` makes, answers 503 `application/problem+json` titled `The session could not be refreshed.`, with or without `ApiMode`. An endpoint that allows anonymous access runs as for an anonymous user. The next request refreshes again.

Concurrent requests that carry the same refresh token share one refresh at DM Auth, and an aborted request does not end it for the others. A request that still carries the old cookie within 30 seconds after a successful refresh reuses its result, unless the same process has signed the session out since. The shared refresh is held in process memory, keyed by a SHA-256 hash of the refresh token and never by the token itself, so several instances of an app do not share it. Even on a single instance, an old cookie that arrives after those 30 seconds, or after that sign-out, starts a new refresh with a spent refresh token. With several instances, the same happens when two of them refresh the same session at once, or when an old cookie reaches a second instance after the first has already refreshed. DM Auth refuses a spent token, and its reuse detection can then end the session.

## Sign-out

`MapDmAuthEndpoints()` maps `GET /auth/login?returnUrl=` and `POST /auth/logout` (204, or 401 with no session or a refused refresh).

`GET /auth/login` honours a local return URL with no control character, such as `/orders`. It honours an absolute one only when its scheme, host and port equal an origin listed in `AllowedReturnOrigins`, and not when it holds userinfo, a backslash, whitespace or a control character. Anything else goes to `/`.

`POST /auth/logout` requires the header `X-Requested-With: XMLHttpRequest` as its guard against cross-site request forgery, and answers 400 Bad Request without it, before looking at the session and leaving any session intact; send it from script (from a front end on another origin, see Separate front end below):

```javascript
fetch('/auth/logout', { method: 'POST', headers: { 'X-Requested-With': 'XMLHttpRequest' } });
```

An app that maps its own logout endpoint injects `IDmAuthSignOut` and calls `SignOutAsync`. `IDmAuthSignOut` checks no header, so that endpoint owns its own CSRF guard.

Sign-out deletes the session cookie, drops the refresh result this process still holds for the session, and revokes the refresh token at DM Auth. While the session's refresh is unavailable, it still deletes the cookie and attempts the revocation, and `POST /auth/logout` answers 204. DM Auth has no end_session endpoint, so the user's DM Auth session survives, and signing in again may not prompt for a password.

## Separate front end

A front end on an origin of its own, such as a Vite or Angular development server, can use the same endpoints. List its origin in `AllowedReturnOrigins`, in `appsettings.Development.json` for development. `http://localhost:5173` is Vite's default and `http://localhost:4200` is Angular's; keep the one you use:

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

The `Bind` call in Register above binds the list with the rest of the `DmAuth` section. To sign in, the front end sends the browser to the app's `/auth/login`, here with the app on `http://localhost:5080`, and passes the return URL through `encodeURIComponent`:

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
