using DMAuth.Application.Common.Interfaces;
using DMAuth.Application.Common.Results;
using DMAuth.Domain.Interfaces;
using MediatR;

namespace DMAuth.Application.Features.Clients.Delete;

/// <summary>
///		Handles client deletion by enforcing owner-only access and permanently removing an inactive
///		client. An active client must be deactivated before it can be deleted.
/// </summary>
/// <param name="clientRepository">
///		The repository the client is loaded from and removed through.
/// </param>
/// <param name="unitOfWork">
///		The unit of work that commits the removal.
/// </param>
public sealed class DeleteClientHandler(
	IClientRepository clientRepository,
	IUnitOfWork unitOfWork)
		: IRequestHandler<DeleteClientCommand, Result>
{
	/// <summary>
	///		Removes the client when it exists, belongs to the requesting user and is inactive.
	///		An active client is answered with a conflict result, and nothing is removed or saved.
	/// </summary>
	/// <param name="request">
	///		The command naming the client and the requesting user.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		A successful result when the client was removed; a not-found, forbidden or conflict
	///		result otherwise.
	/// </returns>
	public async Task<Result> Handle(
		DeleteClientCommand request,
		CancellationToken cancellationToken)
	{
		var client = await clientRepository.FindByIdAsync(
			request.ClientId,
			cancellationToken);

		if (client is null)
		{
			return Result.NotFound("Client not found.");
		}

		if (client.OwnerId != request.RequestingUserId)
		{
			return Result.Forbidden("You do not have access to this client.");
		}

		if (client.IsActive)
		{
			return Result.Conflict("Deactivate the client before deleting it.");
		}

		clientRepository.Remove(client);

		await unitOfWork.SaveChangesAsync(cancellationToken);

		return Result.Success();
	}
}
