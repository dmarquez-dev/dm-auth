using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;

namespace DMAuth.AspNetCore.Internal;

/// <summary>
///		Refreshes the session's tokens when the saved access token has expired, or when the session's
///		<c>expires_at</c> is absent or unreadable, and answers the cookie scheme's challenges.
///		A refresh DM Auth answers saves the new tokens and reissues the session cookie in the
///		response. A refused one, or a session with no refresh token, rejects the session and deletes
///		the cookie. An unavailable one leaves the request unauthenticated and the cookie as it is, and
///		a challenge in that request answers 503 ProblemDetails.
/// </summary>
/// <param name="sharedRefresh">
///		The refresh that requests carrying the same refresh token share.
/// </param>
/// <param name="timeProvider">
///		The app's clock, against which <c>expires_at</c> is compared.
/// </param>
/// <param name="apiMode">
///		Whether a challenge and a forbid answer 401 and 403 ProblemDetails instead of a redirect.
///		A challenge in a request whose refresh was unavailable answers 503 either way.
/// </param>
internal sealed class DmAuthCookieEvents(
	DmAuthSharedRefresh sharedRefresh,
	TimeProvider timeProvider,
	bool apiMode)
		: CookieAuthenticationEvents
{
	private const string AccessTokenName = "access_token";
	private const string RefreshTokenName = "refresh_token";
	private const string IdTokenName = "id_token";
	private const string ExpiresAtName = "expires_at";
	private const string RoundTripFormat = "o";

	private static readonly TimeSpan _fallbackLifetime = TimeSpan.FromMinutes(5);

	/// <summary>
	///		Keeps the cookie handler's sliding expiration from reissuing the cookie of a session that
	///		is about to be refreshed. A refreshed session is reissued anyway, and one whose refresh is
	///		unavailable must keep its cookie as it is.
	/// </summary>
	/// <param name="context">
	///		The context holding the session read from the cookie.
	/// </param>
	/// <returns>
	///		A task that completes when the renewal has been decided.
	/// </returns>
	public override Task CheckSlidingExpiration(CookieSlidingExpirationContext context)
	{
		if (NeedsRefresh(context.Properties))
		{
			context.ShouldRenew = false;
			return Task.CompletedTask;
		}

		return base.CheckSlidingExpiration(context);
	}

	/// <summary>
	///		Validates the session read from the cookie, refreshing its tokens when the saved access
	///		token has expired or the session does not say when it expires.
	/// </summary>
	/// <param name="context">
	///		The context holding the session read from the cookie.
	/// </param>
	/// <returns>
	///		A task that completes when the session has been kept, refreshed or rejected.
	/// </returns>
	public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
	{
		if (!NeedsRefresh(context.Properties))
		{
			return;
		}

		var refreshToken = context.Properties.GetTokenValue(RefreshTokenName);

		if (string.IsNullOrEmpty(refreshToken))
		{
			await EndSessionAsync(context);
			return;
		}

		// The framework fixes this override's signature, so the request's own token is passed. It
		// ends this request's wait only.
		var outcome = await sharedRefresh.RefreshAsync(
			refreshToken,
			context.HttpContext.RequestAborted);

		switch (outcome.Status)
		{
			case DmAuthRefreshStatus.Refreshed:
				SaveTokens(
					context.Properties,
					outcome.Tokens!,
					refreshToken);
				context.ShouldRenew = true;
				break;
			case DmAuthRefreshStatus.Refused:
				await EndSessionAsync(context);
				break;
			default:
				context.RejectPrincipal();
				context.HttpContext.Features.Set(new DmAuthUnavailableSession(refreshToken));
				break;
		}
	}

	/// <summary>
	///		Answers a challenge of the cookie scheme: 503 ProblemDetails when the request's refresh was
	///		unavailable, 401 ProblemDetails in API mode, and the cookie handler's own answer otherwise.
	/// </summary>
	/// <param name="context">
	///		The context of the challenge.
	/// </param>
	/// <returns>
	///		A task that completes when the challenge has been answered.
	/// </returns>
	public override Task RedirectToLogin(RedirectContext<CookieAuthenticationOptions> context)
	{
		if (context.HttpContext.Features.Get<DmAuthUnavailableSession>() is not null)
		{
			return WriteProblemAsync(
				context.HttpContext,
				StatusCodes.Status503ServiceUnavailable,
				"The session could not be refreshed.");
		}

		return apiMode
			? WriteProblemAsync(
				context.HttpContext,
				StatusCodes.Status401Unauthorized,
				"Sign-in is required.")
			: base.RedirectToLogin(context);
	}

	/// <summary>
	///		Answers a forbid of the cookie scheme: 403 ProblemDetails in API mode, and the cookie
	///		handler's access-denied redirect otherwise.
	/// </summary>
	/// <param name="context">
	///		The context of the forbidden request.
	/// </param>
	/// <returns>
	///		A task that completes when the forbid has been answered.
	/// </returns>
	public override Task RedirectToAccessDenied(RedirectContext<CookieAuthenticationOptions> context) =>
		apiMode
			? WriteProblemAsync(
				context.HttpContext,
				StatusCodes.Status403Forbidden,
				"Access is denied.")
			: base.RedirectToAccessDenied(context);

	private static async Task EndSessionAsync(CookieValidatePrincipalContext context)
	{
		context.RejectPrincipal();
		await context.HttpContext.SignOutAsync(context.Scheme.Name);
	}

	// The framework's own ProblemDetails answer, which needs no AddProblemDetails in the app.
	private static Task WriteProblemAsync(
		HttpContext httpContext,
		int statusCode,
		string title) =>
		Results.Problem(
				statusCode: statusCode,
				title: title)
			.ExecuteAsync(httpContext);

	private bool NeedsRefresh(AuthenticationProperties properties) =>
		!DateTimeOffset.TryParseExact(
			properties.GetTokenValue(ExpiresAtName),
			RoundTripFormat,
			CultureInfo.InvariantCulture,
			DateTimeStyles.RoundtripKind,
			out var expiresAt)
			|| expiresAt <= timeProvider.GetUtcNow();

	private void SaveTokens(
		AuthenticationProperties properties,
		DmAuthTokenResponse refreshed,
		string previousRefreshToken)
	{
		var tokens = properties.GetTokens()
			.Where(token =>
				token.Name is not (AccessTokenName or RefreshTokenName or ExpiresAtName)
					&& !(token.Name == IdTokenName && refreshed.IdToken is not null))
			.ToList();

		tokens.Add(new AuthenticationToken
		{
			Name = AccessTokenName,
			Value = refreshed.AccessToken,
		});

		tokens.Add(new AuthenticationToken
		{
			Name = RefreshTokenName,
			Value = refreshed.RefreshToken ?? previousRefreshToken,
		});

		if (refreshed.IdToken is not null)
		{
			tokens.Add(new AuthenticationToken
			{
				Name = IdTokenName,
				Value = refreshed.IdToken,
			});
		}

		// A response without a usable expires_in does not say when the new token expires, so the
		// session is given a short lifetime, after which it refreshes again.
		var lifetime = refreshed.ExpiresIn is { } expiresIn
			? TimeSpan.FromSeconds(expiresIn)
			: _fallbackLifetime;

		tokens.Add(new AuthenticationToken
		{
			Name = ExpiresAtName,
			Value = (timeProvider.GetUtcNow() + lifetime)
				.ToString(RoundTripFormat, CultureInfo.InvariantCulture),
		});

		properties.StoreTokens(tokens);
	}
}
