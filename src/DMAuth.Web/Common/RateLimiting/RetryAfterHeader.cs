using System.Globalization;

namespace DMAuth.Web.Common.RateLimiting;

/// <summary>
///		Formats the <c>Retry-After</c> header value sent with every 429 Too Many Requests response,
///		whether the per-client-IP policies or the per-account login limit rejected the request.
/// </summary>
public static class RetryAfterHeader
{
	/// <summary>
	///		Converts a retry delay to whole delta-seconds, rounded up and never less than one second.
	/// </summary>
	/// <param name="retryAfter">
	///		The delay the rejected lease reports before a permit is available again.
	/// </param>
	/// <returns>
	///		The delay in whole seconds, formatted with the invariant culture.
	/// </returns>
	public static string ToDeltaSeconds(TimeSpan retryAfter) =>
		Math.Max(1L, (long)Math.Ceiling(retryAfter.TotalSeconds))
			.ToString(CultureInfo.InvariantCulture);
}
