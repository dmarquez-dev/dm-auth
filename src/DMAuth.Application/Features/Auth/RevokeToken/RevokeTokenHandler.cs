using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using DMAuth.Application.Common.Interfaces;
using DMAuth.Application.Common.Results;
using DMAuth.Domain.Entities.Client;
using DMAuth.Domain.Enums;
using DMAuth.Domain.Interfaces;
using DMAuth.Domain.ValueObjects;
using MediatR;

namespace DMAuth.Application.Features.Auth.RevokeToken;

/// <summary>
///		Handles refresh token revocation per RFC 7009. Authenticates the requesting client first:
///		an unknown or inactive client, or a confidential client whose secret is missing or wrong,
///		gets invalid_client without the token being looked up.
///		Once the client is authenticated, revokes the token only when it is active and was issued
///		to that client, and returns success whether or not anything was revoked.
/// </summary>
/// <param name="clientRepository">
///		The repository used to look up the requesting client.
/// </param>
/// <param name="refreshTokenRepository">
///		The repository used to look up the refresh token by its hash.
/// </param>
/// <param name="passwordHasher">
///		The hasher used to verify a confidential client's secret.
/// </param>
/// <param name="unitOfWork">
///		The unit of work that persists the revocation.
/// </param>
public sealed class RevokeTokenHandler(
	IClientRepository clientRepository,
	IRefreshTokenRepository refreshTokenRepository,
	IPasswordHasher passwordHasher,
	IUnitOfWork unitOfWork)
		: IRequestHandler<RevokeTokenCommand, TypedResult<bool>>
{
	private const string InvalidClientError = "invalid_client";

	/// <inheritdoc />
	public async Task<TypedResult<bool>> Handle(
		RevokeTokenCommand request,
		CancellationToken cancellationToken)
	{
		var client = await clientRepository.FindByClientIdAsync(
			request.ClientId,
			cancellationToken);

		if (client is null
			|| !client.IsActive
			|| !IsClientAuthenticated(client, request.ClientSecret))
		{
			return TypedResult<bool>.Unauthorized(InvalidClientError);
		}

		var tokenHash = Base64Url.EncodeToString(
			SHA256.HashData(Encoding.UTF8.GetBytes(request.Token)));

		var token = await refreshTokenRepository.FindByTokenHashAsync(
			tokenHash,
			cancellationToken);

		if (token is not null
			&& !token.RevokedAt.HasValue
			&& token.ClientId == client.Id)
		{
			token.Revoke();

			// A false result means another request revoked or rotated the token after it was read
			// here; the token is revoked either way, so the revocation still succeeds (RFC 7009
			// section 2.2).
			await unitOfWork.TrySaveChangesAsync(cancellationToken);
		}

		return TypedResult<bool>.Success(true);
	}

	private bool IsClientAuthenticated(
		Client client,
		string? clientSecret)
	{
		if (client.ClientType is not ClientType.Confidential)
		{
			return true;
		}

		if (string.IsNullOrEmpty(clientSecret)
			|| string.IsNullOrWhiteSpace(client.ClientSecretHash))
		{
			return false;
		}

		return passwordHasher.Verify(
			clientSecret,
			new HashedPassword(client.ClientSecretHash));
	}
}
