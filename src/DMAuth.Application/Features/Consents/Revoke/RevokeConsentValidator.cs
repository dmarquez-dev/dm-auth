using FluentValidation;

namespace DMAuth.Application.Features.Consents.Revoke;

/// <summary>
///		Validates structural constraints on <see cref="RevokeConsentCommand"/> before the handler runs.
/// </summary>
public sealed class RevokeConsentValidator
	: AbstractValidator<RevokeConsentCommand>
{
	/// <summary>
	///		Configures validation rules for each field.
	/// </summary>
	public RevokeConsentValidator()
	{
		RuleFor(command =>
			command.ConsentId)
			.NotEmpty();

		RuleFor(command =>
			command.RequestingUserId)
			.NotEmpty();
	}
}
