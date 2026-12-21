namespace DMAuth.AspNetCore;

/// <summary>
///		The names and paths the package uses.
/// </summary>
public static class DmAuthDefaults
{
	/// <summary>
	///		The <see cref="System.Net.Http.IHttpClientFactory"/> named client every request to DM Auth
	///		goes through: discovery, JWKS, the code exchange, refresh and revocation.
	///		Its timeout is 10 seconds. Add handlers or a primary handler to it with
	///		<c>AddHttpClient(DmAuthDefaults.HttpClientName)</c>.
	/// </summary>
	public const string HttpClientName = "DMAuth.AspNetCore";

	/// <summary>
	///		The default name of the session cookie, used unless
	///		<see cref="DmAuthOptions.SessionCookieName"/> sets another.
	///		It differs from DM Auth's own <c>dm_auth_session</c>, because cookies on <c>localhost</c>
	///		are shared across ports.
	/// </summary>
	public const string SessionCookieName = "DMAuth.AspNetCore.Session";

	/// <summary>
	///		The path of the login endpoint that <c>MapDmAuthEndpoints</c> maps.
	/// </summary>
	public const string LoginPath = "/auth/login";

	/// <summary>
	///		The path of the logout endpoint that <c>MapDmAuthEndpoints</c> maps.
	/// </summary>
	public const string LogoutPath = "/auth/logout";
}
