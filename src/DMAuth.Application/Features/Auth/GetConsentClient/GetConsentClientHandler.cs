using DMAuth.Application.Common.Results;
using DMAuth.Domain.Interfaces;
using MediatR;

namespace DMAuth.Application.Features.Auth.GetConsentClient;

/// <summary>
///		Handles the <see cref="GetConsentClientQuery"/> by resolving the client from its public identifier
///		and returning its registered display name.
///		An inactive client is treated exactly like an unknown one and yields a not-found result.
/// </summary>
/// <param name="clientRepository">
///		The repository used to look up the client.
/// </param>
public sealed class GetConsentClientHandler(
	IClientRepository clientRepository)
		: IRequestHandler<GetConsentClientQuery, TypedResult<GetConsentClientResponse>>
{
	/// <inheritdoc />
	public async Task<TypedResult<GetConsentClientResponse>> Handle(
		GetConsentClientQuery request,
		CancellationToken cancellationToken)
	{
		var client = await clientRepository.FindByClientIdAsync(
			request.OAuthClientId,
			cancellationToken);

		if (client is null)
		{
			return NotFound(request.OAuthClientId);
		}

		if (!client.IsActive)
		{
			return NotFound(request.OAuthClientId);
		}

		return TypedResult<GetConsentClientResponse>.Success(
			new GetConsentClientResponse(client.ClientName));
	}

	/// <summary>
	///		Builds the single not-found result shared by an absent and an inactive client,
	///		so the response does not reveal which of the two applies.
	/// </summary>
	private static TypedResult<GetConsentClientResponse> NotFound(string oauthClientId) =>
		TypedResult<GetConsentClientResponse>.NotFound(
			$"No client with client_id '{oauthClientId}' was found.");
}
