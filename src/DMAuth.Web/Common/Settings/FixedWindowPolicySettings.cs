namespace DMAuth.Web.Common.Settings;

/// <summary>
///		One fixed-window limit: at most <see cref="PermitLimit"/> requests per partition, a client
///		address or an account, in each window of <see cref="WindowSeconds"/> seconds.
/// </summary>
public class FixedWindowPolicySettings
{
	/// <summary>
	///		The number of requests one partition may make in one window. Must be at least 1.
	/// </summary>
	public int PermitLimit { get; set; }

	/// <summary>
	///		The length of the window in seconds. Must be at least 1.
	/// </summary>
	public int WindowSeconds { get; set; }
}
