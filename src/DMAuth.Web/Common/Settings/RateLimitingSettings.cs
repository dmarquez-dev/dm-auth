namespace DMAuth.Web.Common.Settings;

/// <summary>
///		Fixed-window limits for the anonymous credential endpoints, bound from the
///		<c>RateLimiting</c> configuration section: one per-client-IP limit per endpoint, and a
///		per-account limit on login.
/// </summary>
public class RateLimitingSettings
{
	/// <summary>
	///		The name of the configuration section these settings are bound from.
	/// </summary>
	public const string SectionName = "RateLimiting";

	/// <summary>
	///		The per-client-IP limit for <c>POST /api/users/login</c>.
	/// </summary>
	public FixedWindowPolicySettings Login { get; set; } = new();

	/// <summary>
	///		The per-account limit for <c>POST /api/users/login</c>, counted per email address
	///		whatever client address the attempts come from.
	/// </summary>
	public FixedWindowPolicySettings LoginAccount { get; set; } = new();

	/// <summary>
	///		The limit for <c>POST /api/users/register</c>.
	/// </summary>
	public FixedWindowPolicySettings Register { get; set; } = new();

	/// <summary>
	///		The limit for <c>POST /connect/token</c>.
	/// </summary>
	public FixedWindowPolicySettings Token { get; set; } = new();

	/// <summary>
	///		The limit for <c>POST /connect/revoke</c>.
	/// </summary>
	public FixedWindowPolicySettings Revoke { get; set; } = new();
}
