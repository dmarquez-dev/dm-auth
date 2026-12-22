using DMAuth.AspNetCore.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace DMAuth.AspNetCore;

/// <summary>
///		Maps the opt-in DM Auth login and logout endpoints on an <see cref="IEndpointRouteBuilder"/>.
/// </summary>
public static class DmAuthEndpointRouteBuilderExtensions
{
	/// <summary>
	///		Maps <c>GET</c> <see cref="DmAuthDefaults.LoginPath"/> and <c>POST</c>
	///		<see cref="DmAuthDefaults.LogoutPath"/>, both allowing anonymous access so an app's
	///		fallback policy cannot turn them into challenges.
	///		The login endpoint takes a <c>returnUrl</c> query parameter and honours it when it is
	///		local: exactly <c>/</c>, or a single <c>/</c> followed by neither <c>/</c> nor <c>\</c>,
	///		with no control character. It also honours an absolute URL on an origin listed in
	///		<see cref="DmAuthOptions.AllowedReturnOrigins"/>, which is empty by default, unless the URL
	///		holds user information, a backslash, whitespace or a control character. Anything else
	///		resolves to <c>/</c>. A return URL with non-ASCII characters is redirected to in its
	///		encoded form. A signed-in user is redirected there at once; anyone else is challenged to
	///		sign in at DM Auth, with or without <see cref="DmAuthOptions.ApiMode"/>, and redirected
	///		there after the callback. A request whose session could not be refreshed because DM Auth
	///		was unavailable is answered <c>503 Service Unavailable</c> with a ProblemDetails body
	///		instead, and keeps its session cookie.
	///		The logout endpoint reads no body and requires the header
	///		<c>X-Requested-With: XMLHttpRequest</c>, exactly one value matched ordinally, as its guard
	///		against cross-site request forgery. It checks the header before the session: without it,
	///		it answers <c>400 Bad Request</c> and leaves any session as it was; with it, it ends the
	///		session through <see cref="IDmAuthSignOut"/> and answers <c>204 No Content</c>, or
	///		<c>401 Unauthorized</c> with no body when the request carried no session or DM Auth
	///		refused its refresh. A session whose refresh was unavailable is ended too, and answers
	///		<c>204 No Content</c>.
	/// </summary>
	/// <param name="endpoints">
	///		The route builder to map the endpoints on.
	/// </param>
	/// <returns>
	///		A convention builder covering both endpoints.
	/// </returns>
	/// <exception cref="ArgumentNullException">
	///		Thrown when <paramref name="endpoints"/> is <see langword="null"/>.
	/// </exception>
	public static IEndpointConventionBuilder MapDmAuthEndpoints(this IEndpointRouteBuilder endpoints)
	{
		ArgumentNullException.ThrowIfNull(endpoints);

		var group = endpoints.MapGroup(string.Empty);

		group.MapGet(
			DmAuthDefaults.LoginPath,
			DmAuthLoginEndpoint.HandleAsync);

		group.MapPost(
			DmAuthDefaults.LogoutPath,
			DmAuthLogoutEndpoint.HandleAsync);

		group.AllowAnonymous();

		return group;
	}
}
