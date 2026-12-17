using DMAuth.Application.Common.Results;
using MediatR;

namespace DMAuth.Application.Features.Clients.Reactivate;

/// <summary>
///		Command to reactivate an inactive client registration, allowing it to initiate OAuth 2.0
///		flows again.
/// </summary>
/// <param name="ClientId">
///		The identifier of the client to reactivate.
/// </param>
/// <param name="RequestingUserId">
///		The identifier of the user making the request, used to enforce owner-only access.
/// </param>
public record ReactivateClientCommand(
	Guid ClientId,
	Guid RequestingUserId)
		: IRequest<Result>;
