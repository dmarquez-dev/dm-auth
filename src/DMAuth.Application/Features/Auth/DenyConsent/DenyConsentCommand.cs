using DMAuth.Application.Common.Results;
using MediatR;

namespace DMAuth.Application.Features.Auth.DenyConsent;

/// <summary>
///		Command to confirm that a user's denial of consent may be returned to the requesting
///		client, by verifying the client and its registered redirect URI. A denial persists nothing.
/// </summary>
/// <param name="OAuthClientId">
///		The public OAuth 2.0 client identifier of the requesting application.
/// </param>
/// <param name="RedirectUri">
///		The redirect URI the access_denied error will be delivered to.
/// </param>
/// <param name="State">
///		The opaque state value passed through to the redirect response.
/// </param>
public record DenyConsentCommand(
	string OAuthClientId,
	string RedirectUri,
	string State)
		: IRequest<Result>;
