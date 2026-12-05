// frozen: 20261204-2140-rate-limiting, Gate 2
// Source home: src/DMAuth.Web/Common/Settings/RateLimitingSettings.cs, owned by T1.
// Consumers import that file; nothing re-declares this type.
// Binding, validation and default values: rate-limiting.md in this directory.

namespace DMAuth.Web.Common.Settings;

/// <summary>
///		Per-endpoint fixed-window limits for the anonymous credential endpoints, bound from the
///		<c>RateLimiting</c> configuration section.
/// </summary>
public class RateLimitingSettings
{
	/// <summary>
	///		The name of the configuration section these settings are bound from.
	/// </summary>
	public const string SectionName = "RateLimiting";

	/// <summary>
	///		The limit for <c>POST /api/users/login</c>.
	/// </summary>
	public FixedWindowPolicySettings Login { get; set; } = new();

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
