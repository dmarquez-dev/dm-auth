using DMAuth.Application.Common.Settings;
using FluentValidation;

namespace DMAuth.Application.Features.Auth.DenyConsent;

/// <summary>
///		Validates structural constraints on <see cref="DenyConsentCommand"/> before the handler runs.
/// </summary>
public sealed class DenyConsentValidator
	: AbstractValidator<DenyConsentCommand>
{
	/// <summary>
	///		Configures validation rules for each field.
	/// </summary>
	/// <param name="oauthSettings">
	///		OAuth 2.0 configuration, including the required client ID prefix.
	/// </param>
	public DenyConsentValidator(OAuthSettings oauthSettings)
	{
		var prefix = oauthSettings.ClientIdPrefix;

		RuleFor(command =>
			command.OAuthClientId)
			.Cascade(CascadeMode.Stop)
			.NotEmpty()
			.Must(id => id.StartsWith(prefix, StringComparison.Ordinal))
			.WithMessage($"client_id must begin with '{prefix}'.");

		RuleFor(command =>
			command.RedirectUri)
			.NotEmpty();

		RuleFor(command =>
			command.State)
			.NotEmpty();
	}
}
