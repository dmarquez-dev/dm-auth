namespace DMAuth.AspNetCore.Internal;

/// <summary>
///		A refresh <see cref="DmAuthSharedRefresh"/> holds: one that still runs, or one whose new
///		tokens are still reused. It holds the outcome only, never the refresh token that was redeemed.
/// </summary>
internal sealed class DmAuthHeldRefresh
{
	/// <summary>
	///		Gets the completion every waiting request awaits.
	/// </summary>
	public TaskCompletionSource<DmAuthRefreshOutcome> Completion { get; } =
		new(TaskCreationOptions.RunContinuationsAsynchronously);

	/// <summary>
	///		Gets or sets the new tokens that are reused, by which a sign-out finds the entry, or
	///		<see langword="null"/> while the refresh runs.
	/// </summary>
	public DmAuthTokenResponse? Tokens { get; set; }

	/// <summary>
	///		Gets or sets the instant from which the outcome is no longer reused, or
	///		<see langword="null"/> while the refresh runs.
	/// </summary>
	public DateTimeOffset? ReusableUntil { get; set; }

	/// <summary>
	///		Gets or sets the timer that drops the entry when its reuse window ends, or
	///		<see langword="null"/> while the refresh runs.
	/// </summary>
	public ITimer? Expiry { get; set; }

	/// <summary>
	///		Gets whether the entry's reuse window has ended.
	/// </summary>
	/// <param name="now">
	///		The current instant.
	/// </param>
	/// <returns>
	///		<see langword="true"/> when the refresh has completed and its outcome is no longer reused.
	/// </returns>
	public bool HasEnded(DateTimeOffset now) =>
		ReusableUntil <= now;
}
