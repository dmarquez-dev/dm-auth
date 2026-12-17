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
///		A client failure is an Unauthorized result with invalid_client; every grant failure is an
///		Invalid result whose error text describes it.
///		A token that was already revoked, or whose rotation loses a race to another request,
///		revokes its whole family and answers that the token has already been used.
///		A refresh token created before the user's last password change is answered as invalid
///		without revoking its family, rotating it or saving anything.
///		A refresh token whose scopes the user's consent for the client no longer covers, because
///		the consent was revoked or narrowed after the token was issued, is answered as invalid
///		without revoking its family, rotating it or saving anything.
/// </summary>
public sealed class RotateTokenHandler(
	IClientRepository clientRepository,
	IRefreshTokenRepository refreshTokenRepository,
	IUserRepository userRepository,
	IConsentRepository consentRepository,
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
			return TypedResult<ExchangeTokenResponse>.Unauthorized("invalid_client");
		}

		if (!client.IsActive)
		{
			return TypedResult<ExchangeTokenResponse>.Unauthorized("invalid_client");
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
			return TypedResult<ExchangeTokenResponse>.Invalid(
				"Refresh token is invalid.");
		}

		if (token.RevokedAt.HasValue)
		{
			return await RejectReusedTokenAsync(
				token.FamilyId,
				cancellationToken);
		}

		if (token.ClientId != client.Id)
		{
			return TypedResult<ExchangeTokenResponse>.Invalid(
				"Refresh token was issued to another client.");
		}

		if (token.ExpiresAt <= DateTimeOffset.UtcNow)
		{
			return TypedResult<ExchangeTokenResponse>.Invalid(
				"Refresh token has expired.");
		}

		var user = await userRepository.FindByIdAsync(
			token.UserId,
			cancellationToken);

		if (user is null || !user.IsActive)
		{
			return TypedResult<ExchangeTokenResponse>.Invalid(
				"The user this refresh token was issued to is not available.");
		}

		if (token.CreatedAt < user.PasswordChangedAt)
		{
			return TypedResult<ExchangeTokenResponse>.Invalid(
				"Refresh token was issued before the user's password changed.");
		}

		if (!await IsCoveredByConsentAsync(
			token.UserId,
			client.Id,
			token.Scopes,
			cancellationToken))
		{
			return TypedResult<ExchangeTokenResponse>.Invalid(
				"The user's consent for this client no longer covers this refresh token.");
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

		if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
		{
			// Another request revoked or rotated this token after it was read here. The failed
			// save discarded this rotation's changes, so the loser answers exactly as a sequential
			// reuse would.
			return await RejectReusedTokenAsync(
				token.FamilyId,
				cancellationToken);
		}

		return TypedResult<ExchangeTokenResponse>.Success(
			new ExchangeTokenResponse(
				accessToken,
				null,
				plainToken,
				"Bearer",
				tokenService.AccessTokenExpirySeconds,
				token.Scopes));
	}

	/// <summary>
	///		Revokes every refresh token in the presented token's family and answers that the
	///		token has already been used.
	///		The save carries no tracked modification, only the staged family revocation, so it
	///		cannot conflict.
	/// </summary>
	/// <param name="familyId">
	///		The family of the reused refresh token.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	private async Task<TypedResult<ExchangeTokenResponse>> RejectReusedTokenAsync(
		Guid familyId,
		CancellationToken cancellationToken)
	{
		await refreshTokenRepository.RevokeByTokenFamilyAsync(
			familyId,
			cancellationToken);

		await unitOfWork.SaveChangesAsync(cancellationToken);

		return TypedResult<ExchangeTokenResponse>.Invalid(
			"Refresh token has already been used.");
	}

	/// <summary>
	///		Returns whether the user still holds a consent for the client that grants every one of
	///		the given scopes; false when the user holds no consent for the client.
	///		Scopes are compared with <see cref="Scope.Comparer"/>, as consent is granted.
	/// </summary>
	/// <param name="userId">
	///		The identifier of the user the refresh token was issued to.
	/// </param>
	/// <param name="clientId">
	///		The internal identifier of the client the refresh token was issued to.
	/// </param>
	/// <param name="scopes">
	///		The space-delimited scopes of the refresh token.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		True when the user's consent for the client covers every scope; otherwise false.
	/// </returns>
	private async Task<bool> IsCoveredByConsentAsync(
		Guid userId,
		Guid clientId,
		string scopes,
		CancellationToken cancellationToken)
	{
		var consent = await consentRepository.FindByUserAndClientAsync(
			userId,
			clientId,
			cancellationToken);

		if (consent is null)
		{
			return false;
		}

		var grantedScopes = consent.GrantedScopes
			.Split(' ', StringSplitOptions.RemoveEmptyEntries)
			.ToHashSet(Scope.Comparer);

		return scopes
			.Split(' ', StringSplitOptions.RemoveEmptyEntries)
			.All(scope =>
				grantedScopes.Contains(scope));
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
