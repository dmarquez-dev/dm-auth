using DMAuth.Application.Common.Results;
using DMAuth.Domain.Interfaces;
using MediatR;

namespace DMAuth.Application.Features.Users.Exists;

/// <summary>
///		Handles the <see cref="UserExistsQuery"/> with an existence check that loads and tracks no
///		user, so a later read of the same user in the request sees the stored row.
///		Returns a not-found result when no user has the identifier.
/// </summary>
/// <param name="userRepository">
///		The repository that checks whether the user exists.
/// </param>
public sealed class UserExistsHandler(
	IUserRepository userRepository)
		: IRequestHandler<UserExistsQuery, Result>
{
	/// <inheritdoc />
	public async Task<Result> Handle(
		UserExistsQuery request,
		CancellationToken cancellationToken)
	{
		var exists = await userRepository.ExistsByIdAsync(
			request.UserId,
			cancellationToken);

		if (!exists)
		{
			return Result.NotFound("User not found.");
		}

		return Result.Success();
	}
}
