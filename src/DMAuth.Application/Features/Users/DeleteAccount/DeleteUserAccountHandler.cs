using DMAuth.Application.Common.Interfaces;
using DMAuth.Application.Common.Results;
using DMAuth.Domain.Interfaces;
using MediatR;

namespace DMAuth.Application.Features.Users.DeleteAccount;

/// <summary>
///		Handles account self-deletion by verifying the current password, then removing every
///		client the user owns and then the user, persisted together in one save.
///		On a relational provider that save runs in one transaction, and the database cascades
///		remove every consent, authorization code and refresh token of the user or of its clients.
/// </summary>
/// <param name="userRepository">
///		The repository the user is loaded from and removed through.
/// </param>
/// <param name="clientRepository">
///		The repository the user's clients are loaded from and removed through.
/// </param>
/// <param name="passwordHasher">
///		The hasher that verifies the current password against the stored hash.
/// </param>
/// <param name="unitOfWork">
///		The unit of work that commits the removals.
/// </param>
public sealed class DeleteUserAccountHandler(
	IUserRepository userRepository,
	IClientRepository clientRepository,
	IPasswordHasher passwordHasher,
	IUnitOfWork unitOfWork)
		: IRequestHandler<DeleteUserAccountCommand, Result>
{
	/// <summary>
	///		Removes the user's clients and then the user, and saves once, when the user exists and
	///		the current password matches.
	///		A wrong password is answered with an invalid result, and nothing is removed or saved.
	/// </summary>
	/// <param name="request">
	///		The command naming the user and carrying the current password.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		A successful result when the account was deleted; a not-found or invalid result
	///		otherwise.
	/// </returns>
	public async Task<Result> Handle(
		DeleteUserAccountCommand request,
		CancellationToken cancellationToken)
	{
		var user = await userRepository.FindByIdAsync(
			request.UserId,
			cancellationToken);

		if (user is null)
		{
			return Result.NotFound("User not found.");
		}

		if (!passwordHasher.Verify(request.CurrentPassword, user.HashedPassword))
		{
			return Result.Invalid("Current password is incorrect.");
		}

		var ownedClients = await clientRepository.FindByOwnerIdAsync(
			user.Id,
			cancellationToken);

		// The clients go in the same save as the user: Client to User is Restrict, so removing the
		// user alone would make the commit throw.
		foreach (var client in ownedClients)
		{
			clientRepository.Remove(client);
		}

		userRepository.Remove(user);

		await unitOfWork.SaveChangesAsync(cancellationToken);

		return Result.Success();
	}
}
