using System.Net;
using DMAuth.AspNetCore;
using Microsoft.AspNetCore.Authentication;

namespace DMAuth.AspNetCore.Sample;

/// <summary>
///		Renders the sample's only page: the signed-in user's name with a sign-out control, or
///		<c>Signed out</c> with a sign-in link.
/// </summary>
internal static class HomePage
{
	/// <summary>
	///		Renders the page for the request's user.
	///		Every claim and token value written into the page goes through
	///		<see cref="WebUtility.HtmlEncode(string)"/>.
	/// </summary>
	/// <param name="httpContext">
	///		The request's context, authenticated by the authentication middleware.
	/// </param>
	/// <returns>
	///		The page as <c>text/html</c>.
	/// </returns>
	public static IResult Render(HttpContext httpContext)
	{
		ArgumentNullException.ThrowIfNull(httpContext);

		var body = httpContext.User.Identity?.IsAuthenticated == true
			? RenderSignedIn(httpContext)
			: RenderSignedOut();

		return Results.Content(
			RenderDocument(body),
			"text/html; charset=utf-8");
	}

	private static string RenderSignedIn(HttpContext httpContext)
	{
		var name = WebUtility.HtmlEncode(
			httpContext.User.Identity?.Name ?? "(no name claim)");

		// The authentication middleware's result carries the tokens the package saved in the
		// session, already refreshed when the access token had expired.
		var expiresAt = WebUtility.HtmlEncode(
			httpContext.Features
				.Get<IAuthenticateResultFeature>()
				?.AuthenticateResult
				?.Properties
				?.GetTokenValue("expires_at") ?? "(unknown)");

		return $$"""
			<h1>Signed in</h1>
			<p>Signed in as <strong>{{name}}</strong>.</p>
			<p>The access token expires at <code>{{expiresAt}}</code>.</p>
			<form id="sign-out" method="post" action="{{DmAuthDefaults.LogoutPath}}">
				<button type="submit">Sign out</button>
			</form>
			<script>
				// The logout endpoint answers 204 No Content, so a plain form post would leave the
				// page as it was: post with fetch, then reload to render the signed-out page.
				// The endpoint refuses, with 400, a post without X-Requested-With: XMLHttpRequest,
				// its guard against cross-site request forgery: a page on another origin cannot
				// send that header unless the app's CORS policy admits it.
				document.getElementById('sign-out').addEventListener('submit', (event) => {
					event.preventDefault();
					fetch(event.target.action, {
						method: 'POST',
						headers: { 'X-Requested-With': 'XMLHttpRequest' },
					})
						.finally(() => location.reload());
				});
			</script>
			""";
	}

	private static string RenderSignedOut() =>
		$"""
			<h1>Signed out</h1>
			<p><a href="{DmAuthDefaults.LoginPath}">Sign in</a></p>
			""";

	private static string RenderDocument(string body) =>
		$"""
			<!DOCTYPE html>
			<html lang="en">
			<head>
				<meta charset="utf-8">
				<title>DMAuth.AspNetCore sample</title>
			</head>
			<body>
			{body}
			</body>
			</html>
			""";
}
