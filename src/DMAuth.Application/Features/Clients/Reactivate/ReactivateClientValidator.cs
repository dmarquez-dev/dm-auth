using FluentValidation;

namespace DMAuth.Application.Features.Clients.Reactivate;

/// <summary>
///		Validates structural constraints on <see cref="ReactivateClientCommand"/> before the handler runs.
/// </summary>
public sealed class ReactivateClientValidator
	: AbstractValidator<ReactivateClientCommand>
{
	/// <summary>
	///		Configures validation rules for each field.
	/// </summary>
	public ReactivateClientValidator()
	{
		RuleFor(command =>
			command.ClientId)
			.NotEmpty();

		RuleFor(command =>
			command.RequestingUserId)
			.NotEmpty();
	}
}
