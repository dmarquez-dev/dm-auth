using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using DMAuth.Application.Common.Interfaces;
using DMAuth.Application.Common.Results;
using DMAuth.Application.Features.Auth.ExchangeToken;
using DMAuth.Domain.Entities.Client;
using DMAuth.Domain.Entities.RefreshToken;
using DMAuth.Domain.Enums;
using DMAuth.Domain.Interfaces;
using DMAuth.Domain.ValueObjects;
using MediatR;

namespace DMAuth.Application.Features.Auth.RotateToken;

/// <summary>
///		Handles refresh token rotation: validates the presented token, detects reuse,
///		revokes the old token, and issues a new access token and refresh token.
///		Refuses a token whose user is missing or inactive with invalid_grant.
/// </summary>
public sealed class RotateTokenHandler(
	IClientRepository clientRepository,
	IRefreshTokenRepository refreshTokenRepository,
	IUserRepository userRepository,
	ITokenService tokenService,
	IPasswordHasher passwordHasher,
	IUnitOfWork unitOfWork)
		: IRequestHandler<RotateTokenCommand, TypedResult<ExchangeTokenResponse>>
{
	/// <inheritdoc />
	public async Task<TypedResult<ExchangeTokenResponse>> Handle(
		RotateTokenCommand request,
		CancellationToken cancellationToken)
	{
		var client = await clientRepository.FindByClientIdAsync(
			request.ClientId,
			cancellationToken);

		if (client is null)
		{
			return TypedResult<ExchangeTokenResponse>.NotFound(
				$"No client with client_id '{request.ClientId}' was found.");
		}

		if (!client.IsActive)
		{
			return TypedResult<ExchangeTokenResponse>.Forbidden(
				"This client is inactive and cannot participate in token exchange.");
		}

		if (!IsClientAuthenticated(client, request.ClientSecret))
		{
			return TypedResult<ExchangeTokenResponse>.Unauthorized("invalid_client");
		}

		var tokenHash = Base64Url.EncodeToString(
			SHA256.HashData(Encoding.UTF8.GetBytes(request.Token)));

		var token = await refreshTokenRepository.FindByTokenHashAsync(
			tokenHash,
			cancellationToken);

		if (token is null)
		{
			return TypedResult<ExchangeTokenResponse>.Unauthorized("invalid_grant");
		}

		if (token.RevokedAt.HasValue)
		{
			await refreshTokenRepository.RevokeByTokenFamilyAsync(
				token.FamilyId,
				cancellationToken);

			await unitOfWork.SaveChangesAsync(cancellationToken);

			return TypedResult<ExchangeTokenResponse>.Unauthorized(
				"Refresh token has already been used.");
		}

		if (token.ClientId != client.Id)
		{
			return TypedResult<ExchangeTokenResponse>.Unauthorized("invalid_grant");
		}

		if (token.ExpiresAt <= DateTimeOffset.UtcNow)
		{
			return TypedResult<ExchangeTokenResponse>.Unauthorized(
				"Refresh token has expired.");
		}

		var user = await userRepository.FindByIdAsync(
			token.UserId,
			cancellationToken);

		if (user is null || !user.IsActive)
		{
			return TypedResult<ExchangeTokenResponse>.Unauthorized("invalid_grant");
		}

		var (plainToken, newTokenHash) = tokenService.GenerateRefreshToken();

		token.Rotate(newTokenHash);

		refreshTokenRepository.Add(new RefreshToken(
			newTokenHash,
			token.UserId,
			client.Id,
			DateTimeOffset.UtcNow.AddDays(30),
			token.Scopes,
			token.FamilyId));

		var accessToken = tokenService.GenerateAccessToken(
			token.UserId,
			client.ClientId,
			token.Scopes);

		await unitOfWork.SaveChangesAsync(cancellationToken);

		return TypedResult<ExchangeTokenResponse>.Success(
			new ExchangeTokenResponse(
				accessToken,
				null,
				plainToken,
				"Bearer",
				tokenService.AccessTokenExpirySeconds,
				token.Scopes));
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
