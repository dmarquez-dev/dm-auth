using DMAuth.Application.Common.Results;
using MediatR;

namespace DMAuth.Application.Features.Consents.Revoke;

/// <summary>
///		Command to revoke one of the requesting user's consents, together with the grants that
///		user holds for the consented client.
/// </summary>
/// <param name="ConsentId">
///		The identifier of the consent to revoke.
/// </param>
/// <param name="RequestingUserId">
///		The identifier of the user making the request, used to enforce owner-only access.
/// </param>
public record RevokeConsentCommand(
	Guid ConsentId,
	Guid RequestingUserId)
		: IRequest<Result>;
