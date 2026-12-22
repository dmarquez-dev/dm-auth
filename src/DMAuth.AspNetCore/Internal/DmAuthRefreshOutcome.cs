namespace DMAuth.AspNetCore.Internal;

/// <summary>
///		The outcome of a refresh at DM Auth. It never carries the refresh token that was redeemed.
///		It is a class rather than a record so that no generated <c>ToString</c> prints its tokens.
/// </summary>
internal sealed class DmAuthRefreshOutcome
{
	/// <summary>
	///		The outcome of a grant DM Auth refused, or of a session with no refresh token.
	/// </summary>
	public static readonly DmAuthRefreshOutcome Refused = new(
		DmAuthRefreshStatus.Refused,
		tokens: null);

	/// <summary>
	///		The outcome of a refresh DM Auth gave no usable answer to.
	/// </summary>
	public static readonly DmAuthRefreshOutcome Unavailable = new(
		DmAuthRefreshStatus.Unavailable,
		tokens: null);

	private DmAuthRefreshOutcome(
		DmAuthRefreshStatus status,
		DmAuthTokenResponse? tokens)
	{
		Status = status;
		Tokens = tokens;
	}

	/// <summary>
	///		Gets how the refresh ended.
	/// </summary>
	public DmAuthRefreshStatus Status { get; }

	/// <summary>
	///		Gets the new tokens, or <see langword="null"/> unless <see cref="Status"/> is
	///		<see cref="DmAuthRefreshStatus.Refreshed"/>.
	/// </summary>
	public DmAuthTokenResponse? Tokens { get; }

	/// <summary>
	///		Creates the outcome of a refresh DM Auth answered with new tokens.
	/// </summary>
	/// <param name="tokens">
	///		The new tokens.
	/// </param>
	/// <returns>
	///		The outcome holding them.
	/// </returns>
	public static DmAuthRefreshOutcome Refreshed(DmAuthTokenResponse tokens) =>
		new(
			DmAuthRefreshStatus.Refreshed,
			tokens);
}
