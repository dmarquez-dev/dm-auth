using DMAuth.Application.Common.Results;
using MediatR;

namespace DMAuth.Application.Features.Clients.Delete;

/// <summary>
///		Command to permanently delete an inactive client registration. An active client must be
///		deactivated first.
/// </summary>
/// <param name="ClientId">
///		The identifier of the client to delete.
/// </param>
/// <param name="RequestingUserId">
///		The identifier of the user making the request, used to enforce owner-only access.
/// </param>
public record DeleteClientCommand(
	Guid ClientId,
	Guid RequestingUserId)
		: IRequest<Result>;
