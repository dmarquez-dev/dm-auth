using DMAuth.Application.Common.Interfaces;
using DMAuth.Application.Common.Results;
using DMAuth.Domain.Interfaces;
using MediatR;

namespace DMAuth.Application.Features.Clients.Deactivate;

/// <summary>
///		Handles client deactivation by enforcing owner-only access and deactivating an active client.
/// </summary>
/// <param name="clientRepository">
///		The repository the client is loaded from.
/// </param>
/// <param name="unitOfWork">
///		The unit of work that commits the deactivation.
/// </param>
public sealed class DeactivateClientHandler(
	IClientRepository clientRepository,
	IUnitOfWork unitOfWork)
		: IRequestHandler<DeactivateClientCommand, Result>
{
	/// <summary>
	///		Deactivates the client when it exists, belongs to the requesting user and is active.
	///		An already inactive client is answered with a conflict result, and nothing is saved.
	/// </summary>
	/// <param name="request">
	///		The command naming the client and the requesting user.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		A successful result when the client was deactivated; a not-found, forbidden or conflict
	///		result otherwise.
	/// </returns>
	public async Task<Result> Handle(
		DeactivateClientCommand request,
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

		if (!client.IsActive)
		{
			return Result.Conflict("Client is already inactive.");
		}

		client.Deactivate();

		await unitOfWork.SaveChangesAsync(cancellationToken);

		return Result.Success();
	}
}
