using DMAuth.Application.Common.Interfaces;
using DMAuth.Application.Common.Results;
using DMAuth.Domain.Interfaces;
using MediatR;

namespace DMAuth.Application.Features.Clients.Reactivate;

/// <summary>
///		Handles client reactivation by enforcing owner-only access and reactivating an inactive client.
/// </summary>
/// <param name="clientRepository">
///		The repository the client is loaded from.
/// </param>
/// <param name="unitOfWork">
///		The unit of work that commits the reactivation.
/// </param>
public sealed class ReactivateClientHandler(
	IClientRepository clientRepository,
	IUnitOfWork unitOfWork)
		: IRequestHandler<ReactivateClientCommand, Result>
{
	/// <summary>
	///		Reactivates the client when it exists, belongs to the requesting user and is inactive.
	///		An already active client is answered with a conflict result, and nothing is saved.
	/// </summary>
	/// <param name="request">
	///		The command naming the client and the requesting user.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		A successful result when the client was reactivated; a not-found, forbidden or conflict
	///		result otherwise.
	/// </returns>
	public async Task<Result> Handle(
		ReactivateClientCommand request,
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
			return Result.Conflict("Client is already active.");
		}

		client.Reactivate();

		await unitOfWork.SaveChangesAsync(cancellationToken);

		return Result.Success();
	}
}
