using FluentValidation;

namespace DMAuth.Application.Features.Users.DeleteAccount;

/// <summary>
///		Validates structural constraints on <see cref="DeleteUserAccountCommand"/> before the handler runs.
/// </summary>
public sealed class DeleteUserAccountValidator
	: AbstractValidator<DeleteUserAccountCommand>
{
	/// <summary>
	///		Configures validation rules for each field.
	/// </summary>
	public DeleteUserAccountValidator()
	{
		RuleFor(command =>
			command.CurrentPassword)
			.NotEmpty();
	}
}
