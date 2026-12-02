using DMAuth.Application.Common.Results;
using DMAuth.Domain.Interfaces;
using MediatR;

namespace DMAuth.Application.Features.Auth.DenyConsent;

/// <summary>
///		Handles a consent denial by verifying that the client exists, is active, and has the
///		requested redirect URI registered, so the access_denied error is only ever delivered
///		to a redirect URI the client owns. A denial writes nothing.
/// </summary>
/// <param name="clientRepository">
///		The repository used to look up the requesting client.
/// </param>
public sealed class DenyConsentHandler(
	IClientRepository clientRepository)
		: IRequestHandler<DenyConsentCommand, Result>
{
	/// <inheritdoc />
	public async Task<Result> Handle(
		DenyConsentCommand request,
		CancellationToken cancellationToken)
	{
		var client = await clientRepository.FindByClientIdAsync(
			request.OAuthClientId,
			cancellationToken);

		if (client is null)
		{
			return Result.NotFound(
				$"No client with client_id '{request.OAuthClientId}' was found.");
		}

		if (!client.IsActive)
		{
			return Result.Forbidden(
				"This client is inactive and cannot initiate authorization flows.");
		}

		if (!client.RedirectUris.Contains(request.RedirectUri))
		{
			return Result.Invalid(
				$"redirect_uri '{request.RedirectUri}' is not registered for this client.");
		}

		return Result.Success();
	}
}
