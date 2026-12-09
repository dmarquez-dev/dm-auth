using System.Threading.RateLimiting;
using DMAuth.Domain.ValueObjects;
using DMAuth.Web.Common.Settings;
using DMAuth.Web.Users.Requests;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Options;

namespace DMAuth.Web.Common.RateLimiting;

/// <summary>
///		Limits login attempts per account: a fixed window per canonical email, the
///		<see cref="Email.Value"/> of the <see cref="Email"/> that <see cref="Email.TryCreate"/>
///		yields for the bound <see cref="LoginRequest"/>, with the limit and window of
///		<see cref="RateLimitingSettings.LoginAccount"/>. Every request that reaches the filter with
///		an email that canonicalizes consumes one permit before the action runs, whatever the action
///		then answers. A request over the limit is answered 429 Too Many Requests with an
///		empty body and a <c>Retry-After</c> header, and the action does not run. Registered as a
///		singleton, so one limiter holds the counters for the process lifetime; the container
///		disposes it.
/// </summary>
/// <param name="rateLimitingOptions">
///		The rate-limiting settings whose <see cref="RateLimitingSettings.LoginAccount"/> entry sets
///		the per-account limit and window.
/// </param>
public sealed class LoginAccountRateLimitFilter(
	IOptions<RateLimitingSettings> rateLimitingOptions)
		: IAsyncActionFilter, IDisposable
{
	/// <summary>
	///		The per-account limiter, partitioned by the canonical email, <see cref="Email.Value"/>.
	/// </summary>
	private readonly PartitionedRateLimiter<string> _limiter =
		CreateLimiter(rateLimitingOptions.Value.LoginAccount);

	/// <summary>
	///		Consumes one permit for the account named by the bound <see cref="LoginRequest"/> and
	///		runs the action, or answers 429 Too Many Requests when no permit is available. A request
	///		with no bound <see cref="LoginRequest"/>, or whose email does not canonicalize because
	///		<see cref="Email.TryCreate"/> returns <see langword="false"/> for it (a null, empty or
	///		invalid email), runs the action without consuming a permit.
	/// </summary>
	/// <param name="context">
	///		The context of the action about to run.
	/// </param>
	/// <param name="next">
	///		The delegate that runs the action.
	/// </param>
	/// <returns>
	///		A task that completes when the action has run or the rejection has been set.
	/// </returns>
	public async Task OnActionExecutionAsync(
		ActionExecutingContext context,
		ActionExecutionDelegate next)
	{
		var loginRequest = context.ActionArguments.Values
			.OfType<LoginRequest>()
			.FirstOrDefault();

		if (loginRequest is null || !Email.TryCreate(loginRequest.Email, out var email))
		{
			await next();
			return;
		}

		using var lease = _limiter.AttemptAcquire(email.Value);

		if (!lease.IsAcquired)
		{
			Reject(
				context,
				lease);
			return;
		}

		await next();
	}

	/// <summary>
	///		Disposes the per-account limiter and its partitions.
	/// </summary>
	public void Dispose() =>
		_limiter.Dispose();

	/// <summary>
	///		Creates the partitioned limiter: a fixed window per email address that never queues a
	///		request over the limit.
	/// </summary>
	/// <param name="policySettings">
	///		The permit limit and window length of each account's window.
	/// </param>
	/// <returns>
	///		The partitioned limiter.
	/// </returns>
	private static PartitionedRateLimiter<string> CreateLimiter(FixedWindowPolicySettings policySettings) =>
		PartitionedRateLimiter.Create<string, string>(email =>
			RateLimitPartition.GetFixedWindowLimiter(
				email,
				partitionKey =>
					new FixedWindowRateLimiterOptions
					{
						PermitLimit = policySettings.PermitLimit,
						Window = TimeSpan.FromSeconds(policySettings.WindowSeconds),
						QueueLimit = 0,
					}));

	/// <summary>
	///		Short-circuits the action with 429 Too Many Requests, an empty body and, when the lease
	///		reports one, a <c>Retry-After</c> header in whole delta-seconds.
	/// </summary>
	/// <param name="context">
	///		The context of the action being rejected.
	/// </param>
	/// <param name="lease">
	///		The rejected lease.
	/// </param>
	private static void Reject(
		ActionExecutingContext context,
		RateLimitLease lease)
	{
		var response = context.HttpContext.Response;

		response.StatusCode = StatusCodes.Status429TooManyRequests;

		if (lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
		{
			response.Headers.RetryAfter = RetryAfterHeader.ToDeltaSeconds(retryAfter);
		}

		// An EmptyResult keeps the status set above and writes no body. A StatusCodeResult would be
		// turned into a ProblemDetails body by [ApiController]'s client-error mapping.
		context.Result = new EmptyResult();
	}
}
