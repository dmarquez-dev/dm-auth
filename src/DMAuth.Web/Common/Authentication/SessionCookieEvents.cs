using System.Security.Claims;
using DMAuth.Application.Features.Users.Exists;
using MediatR;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace DMAuth.Web.Common.Authentication;

/// <summary>
///		Handles the events of the <c>dm_auth_session</c> cookie scheme.
///		On every cookie-authenticated request it checks that the session's user still exists, and
///		rejects and signs out a session whose user is gone, so the response expires the cookie.
///		Because this is an API rather than a server-rendered web app, it answers a login challenge
///		with 401 and an access-denied forbid with 403 instead of redirecting.
/// </summary>
/// <param name="mediator">
///		The mediator that dispatches the user existence lookup through the request pipeline.
/// </param>
/// <param name="logger">
///		The logger that records each session rejected because its user no longer exists.
/// </param>
public sealed class SessionCookieEvents(
	IMediator mediator,
	ILogger<SessionCookieEvents> logger)
		: CookieAuthenticationEvents
{
	/// <summary>
	///		Looks up the user named by the session's <see cref="ClaimTypes.NameIdentifier"/> claim and,
	///		when the claim is missing or malformed or the user no longer exists, rejects the principal
	///		and signs the session out.
	/// </summary>
	/// <param name="context">
	///		The context holding the principal read from the session cookie.
	/// </param>
	/// <returns>
	///		A task that completes when the principal has been validated or rejected.
	/// </returns>
	public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
	{
		var userIdValue = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);

		if (!Guid.TryParse(userIdValue, out var userId) || userId == Guid.Empty)
		{
			await RejectAsync(context);
			return;
		}

		// The framework override takes no cancellation token, so the request's own token is passed.
		// The existence query loads no user, so it leaves no stale instance in the request's
		// database context for a later read of the same user (the token handlers' stamp checks).
		var result = await mediator.Send(
			new UserExistsQuery(userId),
			context.HttpContext.RequestAborted);

		if (!result.IsSuccess)
		{
			logger.LogInformation(
				"Rejected the session cookie of user {UserId}: {Error}",
				userId,
				result.Error);

			await RejectAsync(context);
		}
	}

	/// <summary>
	///		Answers a login challenge with 401 instead of redirecting to a login page.
	/// </summary>
	/// <param name="context">
	///		The context of the redirect the cookie handler would otherwise issue.
	/// </param>
	/// <returns>
	///		A completed task.
	/// </returns>
	public override Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context)
	{
		context.Response.StatusCode = StatusCodes.Status401Unauthorized;
		return Task.CompletedTask;
	}

	/// <summary>
	///		Answers an access-denied forbid with 403 instead of redirecting to an access-denied page.
	/// </summary>
	/// <param name="context">
	///		The context of the redirect the cookie handler would otherwise issue.
	/// </param>
	/// <returns>
	///		A completed task.
	/// </returns>
	public override Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context)
	{
		context.Response.StatusCode = StatusCodes.Status403Forbidden;
		return Task.CompletedTask;
	}

	private static async Task RejectAsync(CookieValidatePrincipalContext context)
	{
		context.RejectPrincipal();

		await context.HttpContext.SignOutAsync(context.Scheme.Name);
	}
}
