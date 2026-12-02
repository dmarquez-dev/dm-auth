using DMAuth.Application.Common.Results;
using MediatR;

namespace DMAuth.Application.Features.Auth.GetConsentClient;

/// <summary>
///		Query to resolve a public OAuth 2.0 client identifier to the client's registered display name,
///		for the consent page.
/// </summary>
/// <param name="OAuthClientId">
///		The public OAuth 2.0 client identifier, as it appears in the consent URL.
/// </param>
public record GetConsentClientQuery(
	string OAuthClientId)
		: IRequest<TypedResult<GetConsentClientResponse>>;
