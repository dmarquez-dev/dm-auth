using FluentValidation;

namespace DMAuth.Application.Features.Consents.GetByUser;

/// <summary>
///		Validates structural constraints on <see cref="GetConsentsByUserQuery"/> before the handler runs.
/// </summary>
public sealed class GetConsentsByUserValidator
	: AbstractValidator<GetConsentsByUserQuery>
{
	/// <summary>
	///		Configures validation rules for each field.
	/// </summary>
	public GetConsentsByUserValidator()
	{
		RuleFor(query =>
			query.UserId)
			.NotEmpty();
	}
}
