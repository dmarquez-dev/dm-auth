using DMAuth.Application.Common.Results;
using MediatR;

namespace DMAuth.Application.Features.Users.Exists;

/// <summary>
///		Query to check that a user with the given identifier still exists, without loading the user.
/// </summary>
/// <param name="UserId">
///		The identifier of the user whose existence to check.
/// </param>
public record UserExistsQuery(
	Guid UserId)
		: IRequest<Result>;
