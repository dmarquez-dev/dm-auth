using Microsoft.AspNetCore.Http;

namespace DMAuth.AspNetCore;

/// <summary>
///		Ends the app's DM Auth session: deletes the session cookie and revokes the saved refresh
///		token at DM Auth.
///		Receive it by injection, as a constructor parameter or a minimal-API handler parameter.
/// </summary>
public interface IDmAuthSignOut
{
	/// <summary>
	///		Authenticates the request with the session cookie and, when it authenticates, deletes the
	///		session cookie in this response and then revokes the saved refresh token at DM Auth with
	///		the client's id and secret.
	///		A revocation that DM Auth refuses, that fails or that times out is logged as a warning and
	///		does not stop the sign-out. DM Auth has no end_session endpoint, so the user's DM Auth
	///		session survives.
	/// </summary>
	/// <param name="httpContext">
	///		The context of the request to sign out.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation. Its cancellation is the only failure that escapes, as an
	///		<see cref="OperationCanceledException"/>, after the session cookie is already deleted.
	/// </param>
	/// <returns>
	///		<see langword="true"/> when the request carried a session and it was ended;
	///		<see langword="false"/> when the request carried no session, in which case nothing is
	///		written and DM Auth is not called.
	/// </returns>
	/// <exception cref="ArgumentNullException">
	///		Thrown when <paramref name="httpContext"/> is <see langword="null"/>.
	/// </exception>
	Task<bool> SignOutAsync(
		HttpContext httpContext,
		CancellationToken cancellationToken);
}
