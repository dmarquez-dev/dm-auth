using System.Diagnostics.CodeAnalysis;

namespace DMAuth.AspNetCore;

/// <summary>
///		The settings an app gives <see cref="DmAuthServiceCollectionExtensions.AddDmAuth"/> to sign
///		users in against DM Auth as a confidential client.
///		<see cref="Authority"/>, <see cref="ClientId"/> and <see cref="ClientSecret"/> are required:
///		they default to <see langword="null"/>, so a configuration section that omits one of them
///		fails validation at registration. The other settings are optional.
/// </summary>
public sealed class DmAuthOptions
{
	/// <summary>
	///		Gets or sets DM Auth's issuer URL, for example <c>https://localhost:7259</c>.
	///		It must be an absolute URI whose scheme is <c>https</c>.
	/// </summary>
	public string? Authority { get; set; }

	/// <summary>
	///		Gets or sets the <c>client_id</c> DM Auth issued to the confidential client.
	/// </summary>
	public string? ClientId { get; set; }

	/// <summary>
	///		Gets or sets the client's secret.
	///		Supply it from user secrets or a key vault; never commit it.
	/// </summary>
	public string? ClientSecret { get; set; }

	/// <summary>
	///		Gets or sets the name of the session cookie.
	///		The default is <see langword="null"/>; <see langword="null"/> or an empty string names the
	///		cookie <see cref="DmAuthDefaults.SessionCookieName"/>.
	///		Any other value must be a cookie name as RFC 6265 defines it: visible ASCII characters
	///		only, with no space and none of <c>( ) &lt; &gt; @ , ; : \ " / [ ] ? = { }</c>. Another
	///		value fails validation at registration.
	/// </summary>
	public string? SessionCookieName { get; set; }

	/// <summary>
	///		Gets or sets whether the session, correlation and nonce cookies are always Secure.
	///		The default is <see langword="false"/>: each is Secure only when the request that sets it
	///		is https. When <see langword="true"/>, all three are Secure over http too, so a browser
	///		returns them only over https.
	///		The package reads no host environment. An app that wants Secure cookies outside
	///		Development sets this from its own environment check.
	/// </summary>
	public bool RequireSecureCookies { get; set; }

	/// <summary>
	///		Gets or sets where a failed <c>/signin-oidc</c> callback is redirected, for example when
	///		the user denies the sign-in or the code exchange fails.
	///		The default is <see langword="null"/>; with <see langword="null"/> or an empty string the
	///		failure surfaces as the OpenID Connect handler's exception. When set, the callback answers
	///		<c>302 Found</c> with exactly this value as its location, and the failure is logged as a
	///		warning.
	///		The value must be an absolute URI whose scheme is <c>http</c> or <c>https</c>, or a local
	///		path: exactly <c>/</c>, or a <c>/</c> followed by neither <c>/</c> nor <c>\</c>, with no
	///		control character. Another value fails validation at registration.
	/// </summary>
	public string? SignInFailureRedirectUri { get; set; }

	/// <summary>
	///		Gets or sets the origins, other than the app's own, that
	///		<see cref="DmAuthDefaults.LoginPath"/> may return to, for example
	///		<c>http://localhost:5173</c> for a front end on its own development server.
	///		The default is an empty list, and <see langword="null"/> counts as one: only a local
	///		return URL is honoured then. With origins listed, an absolute return URL on one of them is
	///		honoured too, and one on any other origin resolves to <c>/</c>. Origins are compared by
	///		scheme, host and port, so neither letter case nor an explicit default port matters.
	///		Each entry must be a bare origin: the scheme <c>http</c> or <c>https</c>, a host and an
	///		optional port, with no user information, path, query or fragment. Any other entry fails
	///		validation at registration, including one that ends in a slash and one that is empty.
	///		The list is read once, at registration.
	/// </summary>
	[AllowNull]
	public IList<string> AllowedReturnOrigins
	{
		get;
		set =>
			field = value ?? [];
	} = [];

	/// <summary>
	///		Gets or sets whether the app answers as an API instead of redirecting.
	///		The default is <see langword="false"/>: an unauthenticated request to a protected endpoint
	///		is redirected to DM Auth, and a forbidden one gets the cookie handler's access-denied
	///		redirect.
	///		When <see langword="true"/>, the cookie scheme is the default challenge scheme: an
	///		unauthenticated request answers 401 and a forbidden one 403, each with an
	///		<c>application/problem+json</c> body titled <c>Sign-in is required.</c> or
	///		<c>Access is denied.</c>. The endpoint <see cref="DmAuthDefaults.LoginPath"/> still signs
	///		in through DM Auth.
	///		With either value, a request to a protected endpoint whose session could not be refreshed
	///		because DM Auth was unavailable answers 503 instead, with an
	///		<c>application/problem+json</c> body titled <c>The session could not be refreshed.</c>, and
	///		keeps its session cookie.
	/// </summary>
	public bool ApiMode { get; set; }
}
