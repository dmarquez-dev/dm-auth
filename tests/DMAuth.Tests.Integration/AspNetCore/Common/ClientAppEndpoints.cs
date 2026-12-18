using DMAuth.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace DMAuth.Tests.Integration.AspNetCore.Common;

/// <summary>
///		The app endpoints the package tests map in a <see cref="ClientAppHost"/>. Each answers JSON
///		describing what the package gave the request.
/// </summary>
public static class ClientAppEndpoints
{
	/// <summary>
	///		An endpoint requiring an authenticated user; answers the user's <c>sub</c> claim and
	///		<c>Identity.Name</c>.
	/// </summary>
	public const string ProtectedPath = "/protected";

	/// <summary>
	///		An endpoint requiring an authenticated user; answers the tokens saved in the session.
	/// </summary>
	public const string TokensPath = "/tokens";

	/// <summary>
	///		An endpoint allowing anonymous access; answers whether the request authenticated and
	///		whether it carried the session cookie.
	/// </summary>
	public const string AnonymousPath = "/anonymous";

	/// <summary>
	///		A <c>POST</c> endpoint that calls <see cref="IDmAuthSignOut.SignOutAsync"/>, received as
	///		a handler parameter, and answers what it returned.
	/// </summary>
	public const string SignOutPath = "/sign-out";

	/// <summary>
	///		Maps the endpoints on <paramref name="app"/>.
	/// </summary>
	/// <param name="app">
	///		The client-app host's application.
	/// </param>
	public static void Map(WebApplication app)
	{
		app.MapGet(
				ProtectedPath,
				(HttpContext httpContext) =>
					Results.Json(new
					{
						sub = httpContext.User.FindFirst("sub")?.Value,
						name = httpContext.User.Identity?.Name,
					}))
			.RequireAuthorization();

		// The explicit return type keeps this lambda from binding as a RequestDelegate, which would
		// discard the result and answer an empty 200.
		app.MapGet(
				TokensPath,
				async Task<IResult> (HttpContext httpContext) =>
					Results.Json(new
					{
						accessToken = await httpContext.GetTokenAsync("access_token"),
						refreshToken = await httpContext.GetTokenAsync("refresh_token"),
						idToken = await httpContext.GetTokenAsync("id_token"),
						expiresAt = await httpContext.GetTokenAsync("expires_at"),
					}))
			.RequireAuthorization();

		app.MapGet(
			AnonymousPath,
			(HttpContext httpContext) =>
				Results.Json(new
				{
					isAuthenticated = httpContext.User.Identity?.IsAuthenticated ?? false,
					hasSessionCookie = httpContext.Request.Cookies.ContainsKey(DmAuthDefaults.SessionCookieName),
				}));

		app.MapPost(
			SignOutPath,
			async (
				HttpContext httpContext,
				IDmAuthSignOut signOut) =>
				Results.Json(new
				{
					signedOut = await signOut.SignOutAsync(
						httpContext,
						httpContext.RequestAborted),
				}));
	}
}
