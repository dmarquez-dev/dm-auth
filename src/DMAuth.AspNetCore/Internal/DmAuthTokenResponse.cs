namespace DMAuth.AspNetCore.Internal;

/// <summary>
///		The tokens DM Auth's token endpoint answered a refresh with.
/// </summary>
/// <param name="AccessToken">
///		The new access token.
/// </param>
/// <param name="RefreshToken">
///		The rotated refresh token, or <see langword="null"/> when the response carried none.
/// </param>
/// <param name="IdToken">
///		The new ID token, or <see langword="null"/> when the response carried none.
/// </param>
/// <param name="ExpiresIn">
///		The access token's lifetime in seconds, or <see langword="null"/> when the response
///		carried no usable <c>expires_in</c>.
/// </param>
internal sealed record DmAuthTokenResponse(
	string AccessToken,
	string? RefreshToken,
	string? IdToken,
	int? ExpiresIn);
