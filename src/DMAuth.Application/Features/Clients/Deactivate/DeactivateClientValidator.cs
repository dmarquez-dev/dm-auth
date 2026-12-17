using FluentValidation;

namespace DMAuth.Application.Features.Clients.Deactivate;

/// <summary>
///		Validates structural constraints on <see cref="DeactivateClientCommand"/> before the handler runs.
/// </summary>
public sealed class DeactivateClientValidator
	: AbstractValidator<DeactivateClientCommand>
{
	/// <summary>
	///		Configures validation rules for each field.
	/// </summary>
	public DeactivateClientValidator()
	{
		RuleFor(command =>
			command.ClientId)
			.NotEmpty();

		RuleFor(command =>
			command.RequestingUserId)
			.NotEmpty();
	}
}
