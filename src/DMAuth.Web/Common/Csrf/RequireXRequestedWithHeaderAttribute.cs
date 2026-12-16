using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace DMAuth.Web.Common.Csrf;

/// <summary>
///		Guards a bodyless, cookie-authenticated POST action against cross-site request forgery by
///		requiring the request header <c>X-Requested-With: XMLHttpRequest</c>. The session cookie is
///		issued with <c>SameSite=None</c> (Program.cs:68), so a cross-site form or no-cors POST would
///		carry it, and an action that reads no body has no content type to force a CORS preflight.
///		A custom header does force one, and the CORS policy refuses it for other origins, so no
///		cross-site page can send this header. A request without exactly one header value equal,
///		ordinally, to <c>XMLHttpRequest</c> is answered 400 Bad Request and the action does not run.
///		Authentication runs before this filter, so a request without a session is still answered 401.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class RequireXRequestedWithHeaderAttribute
	: ActionFilterAttribute
{
	private const string RequiredHeaderValue = "XMLHttpRequest";

	private const string InvalidHeaderMessage = "The X-Requested-With header is missing or invalid.";

	/// <summary>
	///		Lets the action run when the request carries exactly one <c>X-Requested-With</c> value
	///		equal to <c>XMLHttpRequest</c>; otherwise short-circuits it with 400 Bad Request and the
	///		body <c>{"message": "The X-Requested-With header is missing or invalid."}</c>.
	/// </summary>
	/// <param name="context">
	///		The context of the action about to run.
	/// </param>
	public override void OnActionExecuting(ActionExecutingContext context)
	{
		var requestedWith = context.HttpContext.Request.Headers.XRequestedWith;

		if (requestedWith.Count == 1
			&& string.Equals(
				requestedWith[0],
				RequiredHeaderValue,
				StringComparison.Ordinal))
		{
			return;
		}

		context.Result = new BadRequestObjectResult(new { message = InvalidHeaderMessage });
	}
}
