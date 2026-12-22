<!-- frozen: 20261221-2131-aspnetcore-adoption-readiness, Gate 2 -->

# C1: DMAuth.AspNetCore 0.3.0 settings and session refresh

The boundary between T1, which implements it in `src/DMAuth.AspNetCore/`, and T3, which documents it in
the root `README.md` package section and `src/DMAuth.AspNetCore/README.md`. T3 writes its documentation
from this file while T1 builds it, so every name, default, status and title below is exact.

The declarations ship in `src/DMAuth.AspNetCore/DmAuthOptions.cs` (owned by T1). Nothing else in this
contract is a type a consumer imports.

## O1–O4. New `DmAuthOptions` properties

```csharp
namespace DMAuth.AspNetCore;

public sealed class DmAuthOptions
{
	// Unchanged: Authority, ClientId, ClientSecret (string?, default null, required).
	public string? Authority { get; set; }
	public string? ClientId { get; set; }
	public string? ClientSecret { get; set; }

	// O1. Default null.
	public string? SessionCookieName { get; set; }

	// O2. Default false.
	public bool RequireSecureCookies { get; set; }

	// O3. Default null.
	public string? SignInFailureRedirectUri { get; set; }

	// O4. Default false.
	public bool ApiMode { get; set; }
}
```

No other public type, member or constant is added, removed or renamed. `AddDmAuth(IServiceCollection,
Action<DmAuthOptions>)`, `MapDmAuthEndpoints`, `IDmAuthSignOut` and the values of every `DmAuthDefaults`
constant are unchanged. `DmAuthDefaults.SessionCookieName` (`DMAuth.AspNetCore.Session`) becomes the
default session cookie name rather than the only one.

| Property | When null or empty (`""`) / false | When set / true |
|---|---|---|
| `SessionCookieName` | the session cookie is named `DmAuthDefaults.SessionCookieName`, as in 0.2.0 | the session cookie (`CookieAuthenticationOptions.Cookie.Name` of the `Cookies` scheme) is named this value |
| `RequireSecureCookies` | the session, correlation and nonce cookies use `CookieSecurePolicy.SameAsRequest`, as in 0.2.0 | all three use `CookieSecurePolicy.Always`, so every `Set-Cookie` for them carries `secure`, over http too. HttpOnly and SameSite Lax are unchanged either way |
| `SignInFailureRedirectUri` | the package sets no OpenID Connect event; a failed `/signin-oidc` callback fails as in 0.2.0 (the handler's exception) | see O5 |
| `ApiMode` | the default challenge scheme is OpenID Connect (an unauthenticated request to a protected endpoint is redirected to DM Auth) and a forbidden request gets the cookie handler's access-denied redirect, as in 0.2.0 | see O6 |

The package reads no host environment. An app that wants Secure cookies outside Development sets
`RequireSecureCookies` from its own environment check.

## O5. Sign-in failure redirect (`SignInFailureRedirectUri` set)

When the OpenID Connect handler raises `RemoteFailure` for a `/signin-oidc` callback (any failure: an
`error=access_denied` answer, a state that cannot be read, a failed correlation, a failed code exchange),
the response is `302 Found` with `Location` exactly the configured value, nothing appended, and the
failure is handled (no exception escapes). It logs one entry at `Warning`, under a category starting
`DMAuth.AspNetCore`, carrying the failure's exception type name and never a token, a code or the client
secret.

The package attaches this as `OpenIdConnectOptions.Events.OnRemoteFailure` only. It sets no
`OpenIdConnectOptions.EventsType` and no other OpenID Connect event, so an app can still add its own.

## O6. API mode (`ApiMode` true)

- `AuthenticationOptions.DefaultChallengeScheme` is the cookie scheme (`Cookies`). The default
  authenticate, sign-in and forbid schemes are unchanged (`Cookies`).
- A challenge of the cookie scheme answers `401` with a ProblemDetails body (below), title
  `Sign-in is required.`, and no `Location` header.
- A forbid of the cookie scheme answers `403` with a ProblemDetails body, title `Access is denied.`, and
  no `Location` header.
- `GET /auth/login` still challenges OpenID Connect explicitly, so sign-in through it redirects to DM
  Auth's authorize endpoint exactly as without API mode.
- A request whose refresh was unavailable answers per O8, not 401.

**ProblemDetails body**, wherever this contract names one: status code as stated, response
`Content-Type` media type `application/problem+json`, and a JSON object holding at least `status` (a
number equal to the status code) and `title` (the exact string stated). Other members (`type`,
`traceId`, ...) may appear.

## O7. Startup validation of the new settings

`AddDmAuth` keeps throwing `InvalidOperationException` at the registration line for an invalid setting.
It checks, in this order, stopping at the first failure: `Authority`, `ClientId`, `ClientSecret` for a
value; then `Authority`'s form (all four unchanged); then `SessionCookieName`; then
`SignInFailureRedirectUri`. Each message names the setting (`SessionCookieName`,
`SignInFailureRedirectUri`) and carries no setting's value.

- `SessionCookieName`: null or `""` is valid (default name). Any other value is valid only when every
  character is in U+0021–U+007E and none is one of `( ) < > @ , ; : \ " / [ ] ? = { }` (an RFC 6265
  cookie-name token). So a value with a space, a control character, a non-ASCII character or a
  separator throws, and so does a whitespace-only value.
- `SignInFailureRedirectUri`: null or `""` is valid (unset). A value starting with `/` is valid only
  when it is local: exactly `/`, or a `/` followed by neither `/` nor `\`, and no control character
  (U+0000–U+001F, U+007F) anywhere. Any other value is valid only when it is an absolute URI whose
  scheme is `http` or `https`. Everything else throws (for example `//evil.example`, `/\evil.example`,
  `ftp://files.example/`, `relative/path`, `" "`).

`RequireSecureCookies` and `ApiMode` have no invalid value.

## O8. Session refresh, on every request the session cookie authenticates

The cookie handler's `ValidatePrincipal` runs these steps in this order:

1. Read the saved `expires_at` with the round-trip format `o`, invariant culture.
2. If it is present, readable and later than the registered `TimeProvider`'s `GetUtcNow()`, keep the
   session as it is. Stop.
3. Otherwise (expired, absent or unreadable), read the saved refresh token. If there is none, the
   outcome is **refused**; go to step 5.
4. Get the outcome of the shared refresh for that refresh token (O9).
5. Apply the outcome:
   - **refreshed**: save the access token, the rotated refresh token (or the previous one when the
     response carried none), the new ID token when the response carried one (the previous one
     otherwise), and `expires_at` = `GetUtcNow()` + `expires_in` seconds, or `GetUtcNow()` + 5 minutes
     when the response carried no usable `expires_in`; reissue the cookie in this response. The request
     is authenticated.
   - **refused**: reject the principal and delete the session cookie in this response, as in 0.2.0. The
     request is unauthenticated; a challenge in it behaves as for any unauthenticated request (an
     OpenID Connect redirect, or 401 under API mode).
   - **unavailable**: reject the principal and leave the session cookie as it is: this response
     carries no `Set-Cookie` for the session cookie, unless a sign-out in this request deletes it
     (O10). The request is unauthenticated. Any challenge in
     this request, whichever scheme is challenged (the default challenge or an explicit OpenID Connect
     challenge) and with or without API mode, answers `503` with a ProblemDetails body, title
     `The session could not be refreshed.`, and no `Location` header. An endpoint that allows
     anonymous access runs as for an anonymous request. The next request carrying the same cookie
     refreshes again from step 1.

Which outcome a refresh call has:

| Outcome | When |
|---|---|
| refreshed | DM Auth's token endpoint answered 2xx with a JSON object holding a non-empty string `access_token` |
| refused | the token endpoint answered `400` or `401` (DM Auth's `invalid_grant`, `invalid_request`, `unsupported_grant_type` and `invalid_client` answers); or the session had no refresh token (step 3) |
| unavailable | everything else: the discovery document could not be read or names no `token_endpoint`; the call threw `HttpRequestException`; the named client's timeout elapsed; the token endpoint answered any other status (`429`, any `5xx`, ...); or a 2xx body that is not JSON, not a JSON object, or has no non-empty string `access_token` |

Each failed call is logged once at `Warning` with the endpoint and the status or exception type, never
a token, the secret or the shared-refresh key (as in 0.2.0). A cancellation of the waiting request's own
`RequestAborted` ends only that request's wait and escapes it as `OperationCanceledException`.

## O9. Shared refresh

Held in process memory by a singleton.

- **Key.** The uppercase hexadecimal SHA-256 of the refresh token's UTF-8 bytes. The held entry keeps
  the outcome only: no field, closure or log line keeps the refresh token that was redeemed after the
  call to DM Auth returns.
- **One call for concurrent requests.** While a refresh for a key runs, every other request whose
  session carries the same refresh token waits for it and receives its outcome. DM Auth receives one
  `refresh_token` grant for them all.
- **Belongs to no request.** The call to DM Auth runs with a token no request can cancel; the named
  client's 10-second timeout bounds it. A waiting request that is aborted stops waiting; the refresh
  goes on and every other waiting request receives its outcome.
- **Reuse window.** A **refreshed** outcome is reused for 30 seconds from the instant the refresh
  completed, both read from the registered `TimeProvider`'s `GetUtcNow()`: a request carrying the same
  refresh token (an old cookie) while `GetUtcNow()` is earlier than that instant plus 30 seconds
  receives the held outcome without a call to DM Auth, and applies it (O8 step 5, cookie reissued). At
  or after that instant plus 30 seconds it is not reused: the request starts a new refresh.
- **Sign-out ends reuse.** `IDmAuthSignOut.SignOutAsync` drops, before it calls DM Auth's revocation
  endpoint, every held **refreshed** outcome that saved the refresh token it is about to revoke (the
  rotated one, or the redeemed one where the answer carried none). A request still carrying the old
  cookie after that starts a new refresh, which DM Auth refuses because the token is spent, so it gets no
  session. This holds in the process that signs out; a request that received the outcome before the
  sign-out is not affected. (Amendment A1)
- **Failures are not held.** A **refused** or **unavailable** outcome is delivered to the requests
  already waiting and then dropped; a request arriving after it completed starts a new refresh.
- **Unexpected exceptions.** An exception other than the failures in the O8 table is logged once at
  `Error`, rethrown to every request already waiting, and not held.
- **Bounded.** An entry leaves memory when its reuse window ends (failures at once), so held entries do
  not accumulate.

## O10. Sign-out while the refresh is unavailable

`IDmAuthSignOut.SignOutAsync` (signature unchanged) on a request whose session cookie O8 left
**unavailable** ends the session as it does for a signed-in session: it deletes the session cookie in
this response, then attempts to revoke the session's saved refresh token at DM Auth (a revocation that
fails does not undo the sign-out, as in 0.2.0), and returns `true`. `POST /auth/logout` therefore answers
`204 No Content` for such a request, carrying the required `X-Requested-With` header. A request with no
session cookie, or whose refresh was **refused**, still gets `false` and `401`, as in 0.2.0. The XML docs
of `IDmAuthSignOut.SignOutAsync`, the logout endpoint and `MapDmAuthEndpoints` say so.

## Not in this contract

Internal type names, how the request is marked as unavailable, and how the 503 reaches an OpenID Connect
challenge are T1's to choose within the behaviour above.
