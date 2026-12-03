using DMAuth.Application.Common.Settings;
using FluentValidation;

namespace DMAuth.Application.Features.Auth.RevokeToken;

/// <summary>
///		Validates structural constraints on <see cref="RevokeTokenCommand"/> before the handler runs.
/// </summary>
public sealed class RevokeTokenValidator
	: AbstractValidator<RevokeTokenCommand>
{
	/// <summary>
	///		Configures validation rules for each field.
	/// </summary>
	/// <param name="oauthSettings">
	///		OAuth 2.0 configuration, including the required client ID prefix.
	/// </param>
	public RevokeTokenValidator(OAuthSettings oauthSettings)
	{
		var prefix = oauthSettings.ClientIdPrefix;

		RuleFor(command =>
			command.ClientId)
			.Cascade(CascadeMode.Stop)
			.NotEmpty()
			.Must(clientId =>
				clientId.StartsWith(prefix, StringComparison.Ordinal))
			.WithMessage($"client_id must begin with '{prefix}'.");

		RuleFor(command =>
			command.Token)
			.NotEmpty();
	}
}
