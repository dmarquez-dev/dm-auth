namespace DMAuth.Web.Common.RateLimiting;

/// <summary>
///		The names of the rate-limiting policies applied to the anonymous credential endpoints.
///		Each endpoint has its own policy, so each keeps its own counters.
/// </summary>
public static class RateLimitingPolicyNames
{
	/// <summary>
	///		The policy limiting <c>POST /api/users/login</c>.
	/// </summary>
	public const string Login = "login";

	/// <summary>
	///		The policy limiting <c>POST /api/users/register</c>.
	/// </summary>
	public const string Register = "register";

	/// <summary>
	///		The policy limiting <c>POST /connect/token</c>.
	/// </summary>
	public const string Token = "token";

	/// <summary>
	///		The policy limiting <c>POST /connect/revoke</c>.
	/// </summary>
	public const string Revoke = "revoke";
}
