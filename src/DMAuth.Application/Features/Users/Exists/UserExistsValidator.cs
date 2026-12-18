using FluentValidation;

namespace DMAuth.Application.Features.Users.Exists;

/// <summary>
///		Validates structural constraints on <see cref="UserExistsQuery"/> before the handler runs.
/// </summary>
public sealed class UserExistsValidator
	: AbstractValidator<UserExistsQuery>
{
	/// <summary>
	///		Configures validation rules for each field.
	/// </summary>
	public UserExistsValidator()
	{
		RuleFor(query =>
			query.UserId)
			.NotEmpty();
	}
}
