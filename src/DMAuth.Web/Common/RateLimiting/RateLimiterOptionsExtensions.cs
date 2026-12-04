using System.Globalization;
using System.Threading.RateLimiting;
using DMAuth.Web.Common.Settings;
using Microsoft.AspNetCore.RateLimiting;

namespace DMAuth.Web.Common.RateLimiting;

/// <summary>
///		Registers the per-client-IP fixed-window policies and the 429 rejection response on
///		<see cref="RateLimiterOptions"/>.
/// </summary>
public static class RateLimiterOptionsExtensions
{
	/// <summary>
	///		The partition shared by every request whose remote IP address is unknown. It is not a
	///		valid IP address, so it never collides with the partition of a known address.
	/// </summary>
	private const string UnknownAddressPartitionKey = "unknown";

	/// <summary>
	///		Adds a named fixed-window policy that partitions requests by the client's remote IP
	///		address and never queues a request over the limit.
	/// </summary>
	/// <param name="options">
	///		The rate limiter options to add the policy to.
	/// </param>
	/// <param name="policyName">
	///		The name endpoints use to opt into the policy.
	/// </param>
	/// <param name="policySettings">
	///		The permit limit and window length of the policy.
	/// </param>
	/// <returns>
	///		The same options, so further policies can be chained.
	/// </returns>
	public static RateLimiterOptions AddIpFixedWindowPolicy(
		this RateLimiterOptions options,
		string policyName,
		FixedWindowPolicySettings policySettings)
	{
		options.AddPolicy(
			policyName,
			httpContext =>
				RateLimitPartition.GetFixedWindowLimiter(
					GetPartitionKey(httpContext),
					partitionKey =>
						new FixedWindowRateLimiterOptions
						{
							PermitLimit = policySettings.PermitLimit,
							Window = TimeSpan.FromSeconds(policySettings.WindowSeconds),
							QueueLimit = 0,
						}));

		return options;
	}

	/// <summary>
	///		Answers every rejected request with 429 Too Many Requests, an empty body and a
	///		<c>Retry-After</c> header in whole delta-seconds.
	/// </summary>
	/// <param name="options">
	///		The rate limiter options to configure.
	/// </param>
	/// <returns>
	///		The same options, so further configuration can be chained.
	/// </returns>
	public static RateLimiterOptions RejectWithRetryAfter(this RateLimiterOptions options)
	{
		options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
		options.OnRejected = WriteRetryAfterAsync;

		return options;
	}

	private static string GetPartitionKey(HttpContext httpContext)
	{
		var remoteIpAddress = httpContext.Connection.RemoteIpAddress;

		if (remoteIpAddress is null)
		{
			return UnknownAddressPartitionKey;
		}

		return remoteIpAddress.ToString();
	}

	private static ValueTask WriteRetryAfterAsync(
		OnRejectedContext context,
		CancellationToken cancellationToken)
	{
		if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
		{
			context.HttpContext.Response.Headers.RetryAfter = ToDeltaSeconds(retryAfter);
		}

		return ValueTask.CompletedTask;
	}

	private static string ToDeltaSeconds(TimeSpan retryAfter) =>
		Math.Max(1L, (long)Math.Ceiling(retryAfter.TotalSeconds))
			.ToString(CultureInfo.InvariantCulture);
}
