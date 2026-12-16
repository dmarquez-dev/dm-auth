using DMAuth.Application.Common.Results;
using DMAuth.Domain.Interfaces;
using MediatR;

namespace DMAuth.Application.Features.Consents.GetByUser;

/// <summary>
///		Handles retrieval of every consent the requesting user has granted, each named after
///		the client application it was granted to.
/// </summary>
/// <param name="consentRepository">
///		The repository the user's consents are read from.
/// </param>
/// <param name="clientRepository">
///		The repository the consented clients are read from.
/// </param>
public sealed class GetConsentsByUserHandler(
	IConsentRepository consentRepository,
	IClientRepository clientRepository)
		: IRequestHandler<GetConsentsByUserQuery, TypedResult<List<GetConsentsByUserResponse>>>
{
	/// <summary>
	///		Returns one response per consent of the user whose client could be read, in no
	///		specified order. A consent whose client cannot be read is omitted.
	/// </summary>
	/// <param name="request">
	///		The query naming the user whose consents to retrieve.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		A successful result holding the user's consents, empty when there are none.
	/// </returns>
	public async Task<TypedResult<List<GetConsentsByUserResponse>>> Handle(
		GetConsentsByUserQuery request,
		CancellationToken cancellationToken)
	{
		var consents = await consentRepository.FindByUserIdAsync(
			request.UserId,
			cancellationToken);

		var clientIds = consents
			.Select(consent =>
				consent.ClientId)
			.Distinct()
			.ToList();

		var clients = await clientRepository.FindByIdsAsync(
			clientIds,
			cancellationToken);

		var clientNamesById = clients.ToDictionary(
			client =>
				client.Id,
			client =>
				client.ClientName);

		var response = new List<GetConsentsByUserResponse>(consents.Count);

		foreach (var consent in consents)
		{
			if (!clientNamesById.TryGetValue(consent.ClientId, out var clientName))
			{
				continue;
			}

			response.Add(new GetConsentsByUserResponse(
				consent.Id,
				clientName,
				consent.GrantedScopes.Split(' ', StringSplitOptions.RemoveEmptyEntries),
				consent.GrantedAt));
		}

		return TypedResult<List<GetConsentsByUserResponse>>.Success(response);
	}
}
