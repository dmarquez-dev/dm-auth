namespace DMAuth.AspNetCore.Internal;

/// <summary>
///		The request feature that marks a request whose session could not be refreshed because DM Auth
///		gave no usable answer. The request is unauthenticated, its session cookie is kept, a
///		challenge in it answers 503, and a sign-out in it still ends the session.
///		It is a class rather than a record so that no generated <c>ToString</c> prints the token.
/// </summary>
/// <param name="refreshToken">
///		The session's saved refresh token, which a sign-out in this request revokes.
/// </param>
internal sealed class DmAuthUnavailableSession(
	string refreshToken)
{
	/// <summary>
	///		Gets the session's saved refresh token.
	/// </summary>
	public string RefreshToken { get; } = refreshToken;
}
