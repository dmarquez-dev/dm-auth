using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;

namespace DMAuth.AspNetCore.Internal;

/// <summary>
///		Ends the app's DM Auth session: deletes the session cookie, ends the reuse of the refresh
///		that saved its tokens, then revokes the saved refresh token at DM Auth.
/// </summary>
/// <param name="sharedRefresh">
///		The shared refresh, which may still hold the session's tokens for reuse.
/// </param>
/// <param name="tokenClient">
///		The client that revokes the refresh token at DM Auth.
/// </param>
internal sealed class DmAuthSignOut(
	DmAuthSharedRefresh sharedRefresh,
	DmAuthTokenClient tokenClient)
		: IDmAuthSignOut
{
	private const string RefreshTokenName = "refresh_token";

	/// <inheritdoc />
	public async Task<bool> SignOutAsync(
		HttpContext httpContext,
		CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(httpContext);

		var authentication = await httpContext.AuthenticateAsync(
			CookieAuthenticationDefaults.AuthenticationScheme);

		// A session whose refresh was unavailable does not authenticate the request, but the cookie
		// is still there, so the user can still end it.
		var unavailableSession = httpContext.Features.Get<DmAuthUnavailableSession>();

		if (!authentication.Succeeded
			&& unavailableSession is null)
		{
			return false;
		}

		var refreshToken = authentication.Succeeded
			? authentication.Properties.GetTokenValue(RefreshTokenName)
			: unavailableSession!.RefreshToken;

		// The cookie is deleted before DM Auth is called, so the app's session ends whatever the
		// revocation does.
		await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

		if (!string.IsNullOrEmpty(refreshToken))
		{
			// Before DM Auth is called, so a slow or failed revocation does not leave the session's
			// tokens to a request that still carries the cookie from before the refresh.
			sharedRefresh.EndReuse(refreshToken);

			await tokenClient.RevokeAsync(
				refreshToken,
				cancellationToken);
		}

		return true;
	}
}
