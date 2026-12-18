<!-- frozen: 20261218-0016-dotnet-client-package, Gate 2 -->

# C2 — client-app test harness

Defined by T1, in `tests/DMAuth.Tests.Integration/AspNetCore/Common/`. Called by T2's endpoint tests.
Markdown fallback: the members below are test code with bodies, which no declaration-only C# form can hold.

Namespace `DMAuth.Tests.Integration.AspNetCore.Common`. T1 may add members and types beyond these; T2 relies only on what is declared here. One type per file, the file named after the type.

## O1. `DmAuthTestAccount` — `DmAuthTestAccount.cs`

```csharp
public sealed record DmAuthTestAccount(
	Guid UserId,
	string Email,
	string Password,
	string DisplayName,
	string OAuthClientId,
	string ClientSecret);
```

A user and a confidential client registered at the DM Auth host for one harness. `UserId` is the `userId` that DM Auth's `GET /api/users/me` answers for that user. The client's redirect URI is `https://app.test/signin-oidc` and its allowed scopes are `openid`, `profile`, `email` and `offline_access`. Email and username carry a fresh random suffix, so harnesses never share rows.

## O2. `ClientAppHost` — `ClientAppHost.cs`

```csharp
public sealed class ClientAppHost
	: IAsyncDisposable
{
	public const string AppOrigin = "https://app.test";
	public const string DmAuthOrigin = "https://test.dmauth.local";

	public static Task<ClientAppHost> StartAsync(
		IntegrationTestFactory dmAuth,
		Action<IServiceCollection> configureServices,
		Action<WebApplication> mapEndpoints,
		CancellationToken cancellationToken);

	public DmAuthTestAccount Account { get; }
	public HttpClient Browser { get; }

	public Task<HttpResponseMessage> SignInAsync(
		string appPathAndQuery,
		CancellationToken cancellationToken);

	public ValueTask DisposeAsync();
}
```

`DmAuthOrigin` equals the issuer `IntegrationTestFactory` gives DM Auth's `JwtSettings`, from which DM Auth's discovery document builds every endpoint URL.

### `StartAsync`

1. Registers a `DmAuthTestAccount` at `dmAuth` (a user through `POST /api/users/register`, then a confidential client through `POST /api/clients` while signed in as that user).
2. Builds and starts a client-app host on an in-memory `TestServer`, which:
   - calls `AddDmAuth` with `Authority = DmAuthOrigin` and the account's `OAuthClientId` and `ClientSecret`;
   - routes the named client `DmAuthDefaults.HttpClientName` to `dmAuth`'s in-memory server, so every request the package makes to DM Auth reaches the DM Auth host in-process and through nothing else;
   - registers a `TimeProvider` frozen at the real time `StartAsync` read, which only the harness moves;
   - then calls `configureServices(services)` (after `AddDmAuth`, so it can add policies or replace services);
   - then runs `UseAuthentication()` and `UseAuthorization()`, then `mapEndpoints(app)`.
3. Returns the started harness. Any failed step throws.

### `Browser`

An `HttpClient` that follows no redirect, keeps one cookie container for both hosts, and sends a request for `AppOrigin` to the client-app host and a request for `DmAuthOrigin` to the DM Auth host. It has no `BaseAddress`: callers pass absolute URIs.

### `SignInAsync`

Sends `GET {AppOrigin}{appPathAndQuery}` with `Browser`, which must answer `302` to `{DmAuthOrigin}/connect/authorize`. It then completes sign-in at DM Auth the way a browser would, whichever of these DM Auth answers the authorize request with:

- `302` to `/login?returnUrl=…`: posts the account's credentials to `POST /api/users/login` and requests the authorize URL again;
- `302` to `/consent?…`: reads the consent query, fetches the antiforgery field from `GET /connect/consent/antiforgery`, and posts the consent form (every requested scope) to `POST /connect/consent`;
- `302` to `{AppOrigin}/signin-oidc?code=…&state=…`: sends that request to the client-app host.

It returns the client-app host's response to the `/signin-oidc` request, unfollowed (a `302` to the challenge's return URL when sign-in succeeded). An answer outside these throws, with the status and body in the message. It works for a first sign-in and for a repeat sign-in in the same `Browser`.

### `DisposeAsync`

Stops and disposes the client-app host and `Browser`. It does not dispose `dmAuth`, which the test class fixture owns.
