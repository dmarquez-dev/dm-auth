using DMAuth.Application.Common.Results;
using MediatR;

namespace DMAuth.Application.Features.Consents.GetByUser;

/// <summary>
///		Query to retrieve every consent a given user has granted to client applications.
/// </summary>
/// <param name="UserId">
///		The identifier of the user whose consents to retrieve.
/// </param>
public record GetConsentsByUserQuery(
	Guid UserId)
		: IRequest<TypedResult<List<GetConsentsByUserResponse>>>;
