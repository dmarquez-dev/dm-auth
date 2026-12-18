using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace DMAuth.AspNetCore.Internal;

/// <summary>
///		Refreshes the session's tokens when the saved access token has expired.
///		A successful refresh saves the new tokens and reissues the session cookie in the response;
///		a failed one, or a session with no refresh token, rejects the session and deletes the cookie.
///		A session whose <c>expires_at</c> is absent or unreadable is left as it is.
/// </summary>
/// <param name="tokenClient">
///		The client that refreshes the token at DM Auth.
/// </param>
/// <param name="timeProvider">
///		The app's clock, against which <c>expires_at</c> is compared.
/// </param>
internal sealed class DmAuthCookieEvents(
	DmAuthTokenClient tokenClient,
	TimeProvider timeProvider)
		: CookieAuthenticationEvents
{
	private const string AccessTokenName = "access_token";
	private const string RefreshTokenName = "refresh_token";
	private const string IdTokenName = "id_token";
	private const string ExpiresAtName = "expires_at";
	private const string RoundTripFormat = "o";

	/// <summary>
	///		Validates the session read from the cookie, refreshing its tokens when the saved access
	///		token has expired.
	/// </summary>
	/// <param name="context">
	///		The context holding the session read from the cookie.
	/// </param>
	/// <returns>
	///		A task that completes when the session has been kept, refreshed or rejected.
	/// </returns>
	public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
	{
		var expiresAtValue = context.Properties.GetTokenValue(ExpiresAtName);

		if (!DateTimeOffset.TryParseExact(
			expiresAtValue,
			RoundTripFormat,
			CultureInfo.InvariantCulture,
			DateTimeStyles.RoundtripKind,
			out var expiresAt))
		{
			return;
		}

		if (expiresAt > timeProvider.GetUtcNow())
		{
			return;
		}

		var refreshToken = context.Properties.GetTokenValue(RefreshTokenName);

		// The framework fixes this override's signature, so the request's own token is passed.
		var refreshed = string.IsNullOrEmpty(refreshToken)
			? null
			: await tokenClient.RefreshAsync(
				refreshToken,
				context.HttpContext.RequestAborted);

		if (refreshed is null)
		{
			context.RejectPrincipal();
			await context.HttpContext.SignOutAsync(context.Scheme.Name);
			return;
		}

		SaveTokens(
			context.Properties,
			refreshed,
			refreshToken!);

		context.ShouldRenew = true;
	}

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

		// A response without expires_in does not say when the new token expires, so expires_at is
		// dropped rather than kept at a past instant that would refresh on every request.
		if (refreshed.ExpiresIn is { } expiresIn)
		{
			tokens.Add(new AuthenticationToken
			{
				Name = ExpiresAtName,
				Value = timeProvider.GetUtcNow()
					.AddSeconds(expiresIn)
					.ToString(RoundTripFormat, CultureInfo.InvariantCulture),
			});
		}

		properties.StoreTokens(tokens);
	}
}
