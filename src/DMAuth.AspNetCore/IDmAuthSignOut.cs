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
	///		A session whose refresh was unavailable in this request, because DM Auth could not be
	///		reached or gave no usable answer, does not authenticate the request but is ended in the
	///		same way: its cookie is deleted and the revocation is attempted.
	///		In the process that signs out, a later request carrying the session's cookie from before
	///		its last refresh no longer receives that refresh's tokens.
	/// </summary>
	/// <param name="httpContext">
	///		The context of the request to sign out.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation. Its cancellation is the only failure that escapes, as an
	///		<see cref="OperationCanceledException"/>, after the session cookie is already deleted.
	/// </param>
	/// <returns>
	///		<see langword="true"/> when the request carried a session, whether or not its refresh was
	///		unavailable, and it was ended; <see langword="false"/> when the request carried no
	///		session or DM Auth refused its refresh, in which case there is nothing left to end and no
	///		revocation is sent.
	/// </returns>
	/// <exception cref="ArgumentNullException">
	///		Thrown when <paramref name="httpContext"/> is <see langword="null"/>.
	/// </exception>
	Task<bool> SignOutAsync(
		HttpContext httpContext,
		CancellationToken cancellationToken);
}
