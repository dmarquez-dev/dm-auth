using Microsoft.AspNetCore.Http;

namespace DMAuth.AspNetCore.Endpoints;

/// <summary>
///		The handler of <c>POST /auth/logout</c>: it ends the app's DM Auth session through
///		<see cref="IDmAuthSignOut"/>. It reads no body.
///		It requires the request header <c>X-Requested-With: XMLHttpRequest</c> as its guard against
///		cross-site request forgery. A bodyless POST has no content type to force a CORS preflight,
///		so a page on another origin could otherwise send it with a form or a no-cors fetch; a
///		custom header does force a preflight, which a browser passes only for an origin the app's
///		CORS policy admits.
/// </summary>
internal static class DmAuthLogoutEndpoint
{
	private const string RequiredHeaderValue = "XMLHttpRequest";

	private const string InvalidHeaderMessage = "The X-Requested-With header is missing or invalid.";

	/// <summary>
	///		Checks the request's <c>X-Requested-With</c> header, then signs the user out with the
	///		request's <see cref="HttpContext"/> and its <see cref="HttpContext.RequestAborted"/> token.
	///		The header is checked before the session, so a request without exactly one
	///		<c>X-Requested-With</c> value equal, ordinally, to <c>XMLHttpRequest</c> is refused whether
	///		or not it carries a session, and <see cref="IDmAuthSignOut.SignOutAsync"/> is not called.
	/// </summary>
	/// <param name="httpContext">
	///		The request's context.
	/// </param>
	/// <param name="signOut">
	///		The sign-out service, received by injection as a handler parameter.
	/// </param>
	/// <returns>
	///		<c>400 Bad Request</c>, with the body
	///		<c>{"message": "The X-Requested-With header is missing or invalid."}</c>, when the header is
	///		missing or invalid, leaving any session as it was; otherwise <c>204 No Content</c> when a
	///		session was ended, including one whose refresh was unavailable in this request, or
	///		<c>401 Unauthorized</c>, with no body, when the request carried none or DM Auth refused its
	///		refresh.
	/// </returns>
	public static async Task<IResult> HandleAsync(
		HttpContext httpContext,
		IDmAuthSignOut signOut)
	{
		if (!HasRequiredHeader(httpContext.Request))
		{
			return Results.BadRequest(new { message = InvalidHeaderMessage });
		}

		if (!await signOut.SignOutAsync(
			httpContext,
			httpContext.RequestAborted))
		{
			return Results.Unauthorized();
		}

		return Results.NoContent();
	}

	private static bool HasRequiredHeader(HttpRequest request)
	{
		var requestedWith = request.Headers.XRequestedWith;

		return requestedWith.Count == 1
			&& string.Equals(
				requestedWith[0],
				RequiredHeaderValue,
				StringComparison.Ordinal);
	}
}
