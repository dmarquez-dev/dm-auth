using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;

namespace DMAuth.AspNetCore.Endpoints;

/// <summary>
///		The handler of <c>GET /auth/login</c>: it redirects a signed-in user to the resolved return
///		URL at once, and challenges DM Auth for anyone else. The challenge of a request whose session
///		could not be refreshed because DM Auth was unavailable answers 503 instead.
/// </summary>
internal static class DmAuthLoginEndpoint
{
	/// <summary>
	///		Redirects to the resolved return URL when the cookie scheme authenticates the request;
	///		otherwise challenges DM Auth with that URL as the redirect after the callback.
	/// </summary>
	/// <param name="httpContext">
	///		The request's context.
	/// </param>
	/// <param name="returnUrl">
	///		The <c>returnUrl</c> query parameter, or <see langword="null"/> when the request has none.
	///		Only a local return URL is honoured; anything else resolves to <c>/</c>.
	/// </param>
	/// <returns>
	///		A <c>302</c> to the resolved return URL, or an OpenID Connect challenge to DM Auth, which
	///		answers <c>503 Service Unavailable</c> with a ProblemDetails body when the request's
	///		refresh was unavailable.
	/// </returns>
	public static async Task<IResult> HandleAsync(
		HttpContext httpContext,
		string? returnUrl)
	{
		var resolvedReturnUrl = DmAuthReturnUrl.Resolve(returnUrl);

		var authentication = await httpContext.AuthenticateAsync(
			CookieAuthenticationDefaults.AuthenticationScheme);

		if (authentication.Succeeded)
		{
			return Results.Redirect(resolvedReturnUrl);
		}

		return Results.Challenge(
			new AuthenticationProperties
			{
				RedirectUri = resolvedReturnUrl,
			},
			[OpenIdConnectDefaults.AuthenticationScheme]);
	}
}
