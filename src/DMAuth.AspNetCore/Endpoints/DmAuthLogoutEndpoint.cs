using Microsoft.AspNetCore.Http;

namespace DMAuth.AspNetCore.Endpoints;

/// <summary>
///		The handler of <c>POST /auth/logout</c>: it ends the app's DM Auth session through
///		<see cref="IDmAuthSignOut"/>. It reads no body.
/// </summary>
internal static class DmAuthLogoutEndpoint
{
	/// <summary>
	///		Signs the user out with the request's <see cref="HttpContext"/> and its
	///		<see cref="HttpContext.RequestAborted"/> token.
	/// </summary>
	/// <param name="httpContext">
	///		The request's context.
	/// </param>
	/// <param name="signOut">
	///		The sign-out service, received by injection as a handler parameter.
	/// </param>
	/// <returns>
	///		<c>204 No Content</c> when a session was ended; <c>401 Unauthorized</c>, with no body,
	///		when the request carried none.
	/// </returns>
	public static async Task<IResult> HandleAsync(
		HttpContext httpContext,
		IDmAuthSignOut signOut)
	{
		if (!await signOut.SignOutAsync(
			httpContext,
			httpContext.RequestAborted))
		{
			return Results.Unauthorized();
		}

		return Results.NoContent();
	}
}
