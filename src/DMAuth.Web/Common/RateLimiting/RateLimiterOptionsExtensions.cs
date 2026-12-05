using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using DMAuth.Web.Common.Settings;
using Microsoft.AspNetCore.RateLimiting;

namespace DMAuth.Web.Common.RateLimiting;

/// <summary>
///		Registers the per-client-IP fixed-window policies and the 429 rejection response on
///		<see cref="RateLimiterOptions"/>. A client is identified by its IPv4 address, with an
///		IPv4-mapped IPv6 address mapped to its IPv4 form, or by the /64 prefix of its IPv6 address.
/// </summary>
public static class RateLimiterOptionsExtensions
{
	/// <summary>
	///		The partition shared by every request whose remote IP address is unknown. It is not a
	///		valid IP address, so it never collides with the partition of a known address.
	/// </summary>
	private const string UnknownAddressPartitionKey = "unknown";

	/// <summary>
	///		The length in bits of the network prefix that keys an IPv6 address's partition.
	/// </summary>
	private const int Ipv6PrefixLength = 64;

	/// <summary>
	///		The length in bytes of an IPv6 address.
	/// </summary>
	private const int Ipv6AddressByteCount = 16;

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

	/// <summary>
	///		Computes the partition key of a request from its remote IP address. An IPv4 address is
	///		its own key, and an IPv4-mapped IPv6 address is keyed by the IPv4 address it maps, so one
	///		client seen in both forms shares one partition. Any other IPv6 address is keyed by its
	///		/64 network prefix, so a client cannot step through its delegated /64 for a fresh window
	///		at each address. A request with no remote address shares the unknown-address partition.
	/// </summary>
	/// <param name="httpContext">
	///		The request whose partition key is computed.
	/// </param>
	/// <returns>
	///		The partition key of the request.
	/// </returns>
	private static string GetPartitionKey(HttpContext httpContext)
	{
		var remoteIpAddress = httpContext.Connection.RemoteIpAddress;

		if (remoteIpAddress is null)
		{
			return UnknownAddressPartitionKey;
		}

		if (remoteIpAddress.IsIPv4MappedToIPv6)
		{
			return remoteIpAddress.MapToIPv4().ToString();
		}

		if (remoteIpAddress.AddressFamily == AddressFamily.InterNetworkV6)
		{
			return ToIpv6NetworkPrefix(remoteIpAddress);
		}

		return remoteIpAddress.ToString();
	}

	/// <summary>
	///		Writes the /64 network prefix of an IPv6 address in CIDR notation, such as
	///		<c>2001:db8:1:2::/64</c>. The interface identifier and any scope id are dropped.
	/// </summary>
	/// <param name="ipv6Address">
	///		The IPv6 address whose network prefix is written.
	/// </param>
	/// <returns>
	///		The network prefix followed by its length.
	/// </returns>
	private static string ToIpv6NetworkPrefix(IPAddress ipv6Address)
	{
		Span<byte> addressBytes = stackalloc byte[Ipv6AddressByteCount];
		ipv6Address.TryWriteBytes(addressBytes, out _);
		addressBytes[(Ipv6PrefixLength / 8)..].Clear();

		var networkPrefix = new IPAddress(addressBytes);

		return string.Create(
			CultureInfo.InvariantCulture,
			$"{networkPrefix}/{Ipv6PrefixLength}");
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
