namespace DMAuth.Web.Users.Requests;

/// <summary>
///		HTTP request body for deleting the authenticated user's account.
/// </summary>
/// <param name="CurrentPassword">
///		The user's current plain-text password to verify before allowing the deletion.
/// </param>
public record DeleteUserAccountRequest(
	string CurrentPassword);
