namespace DMAuth.Web.Auth.ClientAuthentication;

/// <summary>
///		The client credentials resolved from a token or revocation request, before any command
///		is dispatched.
/// </summary>
/// <param name="ClientId">
///		The resolved OAuth 2.0 client identifier, or an empty string when the request named none.
/// </param>
/// <param name="ClientSecret">
///		The resolved plain client secret, or <see langword="null"/> when the request carried none.
/// </param>
/// <param name="UsedBasicHeader">
///		Whether the credentials came from an <c>Authorization</c> header with the <c>Basic</c>
///		scheme (client_secret_basic), so every 401 answered to the request must carry a
///		<c>WWW-Authenticate</c> challenge with that scheme.
/// </param>
public sealed record ClientCredentials(
	string ClientId,
	string? ClientSecret,
	bool UsedBasicHeader);
