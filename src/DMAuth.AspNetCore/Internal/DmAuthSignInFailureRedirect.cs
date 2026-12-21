using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;

namespace DMAuth.AspNetCore.Internal;

/// <summary>
///		Answers a failed <c>/signin-oidc</c> callback with a redirect to
///		<see cref="DmAuthOptions.SignInFailureRedirectUri"/> instead of the handler's exception.
/// </summary>
/// <param name="redirectUri">
///		The configured target.
/// </param>
/// <param name="logger">
///		The logger that records the failure, which no longer reaches the app's exception handler.
/// </param>
internal sealed class DmAuthSignInFailureRedirect(
	string redirectUri,
	ILogger<DmAuthSignInFailureRedirect> logger)
{
	/// <summary>
	///		Logs the failure's exception type and redirects to the configured target, unchanged.
	/// </summary>
	/// <param name="context">
	///		The context of the failed callback.
	/// </param>
	/// <returns>
	///		A completed task.
	/// </returns>
	public Task HandleAsync(RemoteFailureContext context)
	{
		// Only the type: the exception's message can carry what the callback or DM Auth sent.
		logger.LogWarning(
			"Sign-in through DM Auth failed: {ExceptionType}.",
			context.Failure?.GetType().Name);

		context.Response.Redirect(redirectUri);
		context.HandleResponse();

		return Task.CompletedTask;
	}
}
