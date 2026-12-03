using DMAuth.Application.Common.Settings;
using FluentValidation;

namespace DMAuth.Application.Features.Auth.GetConsentClient;

/// <summary>
///		Validates structural constraints on <see cref="GetConsentClientQuery"/> before the handler runs.
/// </summary>
public sealed class GetConsentClientValidator
	: AbstractValidator<GetConsentClientQuery>
{
	/// <summary>
	///		Configures validation rules for each field.
	/// </summary>
	/// <param name="oauthSettings">
	///		OAuth 2.0 configuration, including the required client ID prefix.
	/// </param>
	public GetConsentClientValidator(OAuthSettings oauthSettings)
	{
		var prefix = oauthSettings.ClientIdPrefix;

		RuleFor(query =>
			query.OAuthClientId)
			.Cascade(CascadeMode.Stop)
			.NotEmpty()
			.Must(clientId =>
				clientId.StartsWith(prefix, StringComparison.Ordinal))
			.WithMessage($"client_id must begin with '{prefix}'.");
	}
}
