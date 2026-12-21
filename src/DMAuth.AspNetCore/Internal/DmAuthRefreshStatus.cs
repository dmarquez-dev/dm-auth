namespace DMAuth.AspNetCore.Internal;

/// <summary>
///		How a refresh at DM Auth ended.
/// </summary>
internal enum DmAuthRefreshStatus
{
	/// <summary>
	///		DM Auth answered new tokens.
	/// </summary>
	Refreshed,

	/// <summary>
	///		DM Auth refused the grant, so the session is over.
	/// </summary>
	Refused,

	/// <summary>
	///		DM Auth gave no usable answer, so the session may still be good.
	/// </summary>
	Unavailable,
}
