using DMAuth.Application.Common.Results;
using MediatR;

namespace DMAuth.Application.Features.Users.DeleteAccount;

/// <summary>
///		Command to permanently delete a user's account, and every client the user owns, after
///		verifying the user's current password.
/// </summary>
/// <param name="UserId">
///		The identifier of the user deleting their account.
/// </param>
/// <param name="CurrentPassword">
///		The user's current plain-text password to verify before allowing the deletion.
/// </param>
public record DeleteUserAccountCommand(
	Guid UserId,
	string CurrentPassword)
		: IRequest<Result>;
