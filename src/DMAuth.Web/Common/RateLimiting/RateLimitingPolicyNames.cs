namespace DMAuth.Web.Common.RateLimiting;

/// <summary>
///		The names of the rate-limiting policies. Each anonymous credential endpoint has its own
///		per-client-IP policy, so each keeps its own counters; the signed-in endpoints that check the
///		current password share one per-account policy, so they draw on one count.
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

	/// <summary>
	///		The policy limiting <c>POST /api/users/me/change-password</c> and
	///		<c>POST /api/users/me/delete</c> together, per signed-in user.
	/// </summary>
	public const string PasswordCheck = "password-check";
}
