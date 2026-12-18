namespace DMAuth.Tests.Integration.AspNetCore.Common;

/// <summary>
///		The tokens saved in the session, as the app reads them with <c>GetTokenAsync</c>.
/// </summary>
/// <param name="AccessToken">
///		The saved <c>access_token</c>.
/// </param>
/// <param name="RefreshToken">
///		The saved <c>refresh_token</c>.
/// </param>
/// <param name="IdToken">
///		The saved <c>id_token</c>.
/// </param>
/// <param name="ExpiresAt">
///		The saved <c>expires_at</c>, as stored.
/// </param>
public sealed record SavedTokens(
	string? AccessToken,
	string? RefreshToken,
	string? IdToken,
	string? ExpiresAt);
