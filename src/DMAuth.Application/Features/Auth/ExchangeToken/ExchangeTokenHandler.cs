using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using DMAuth.Application.Common.Interfaces;
using DMAuth.Application.Common.Results;
using DMAuth.Domain.Entities.Client;
using DMAuth.Domain.Entities.RefreshToken;
using DMAuth.Domain.Enums;
using DMAuth.Domain.Interfaces;
using DMAuth.Domain.ValueObjects;
using MediatR;

namespace DMAuth.Application.Features.Auth.ExchangeToken;

/// <summary>
///		Handles the OAuth 2.0 authorization code exchange, validating the code and PKCE verifier,
///		then issuing an access token, optional ID token, and optional refresh token.
///		A client failure is an Unauthorized result with invalid_client; every grant failure is an
///		Invalid result whose error text describes it.
///		A code that was already used, or whose exchange loses a race to another request, revokes
///		the code's refresh token family and answers that the code has already been used.
///		A code that was revoked but never used is answered as invalid without revoking a refresh
///		token family or saving anything; a code that is both used and revoked takes the
///		already-used path, and an expired code is answered as expired first.
///		A code created before the user's last password change is answered as invalid without
///		marking it used, revoking a refresh token family or saving anything.
/// </summary>
public sealed class ExchangeTokenHandler(
	IClientRepository clientRepository,
	IAuthorizationCodeRepository authorizationCodeRepository,
	IRefreshTokenRepository refreshTokenRepository,
	IUserRepository userRepository,
	ITokenService tokenService,
	IPasswordHasher passwordHasher,
	IUnitOfWork unitOfWork)
		: IRequestHandler<ExchangeTokenCommand, TypedResult<ExchangeTokenResponse>>
{
	/// <inheritdoc />
	public async Task<TypedResult<ExchangeTokenResponse>> Handle(
		ExchangeTokenCommand request,
		CancellationToken cancellationToken)
	{
		if (request.GrantType != "authorization_code")
		{
			return TypedResult<ExchangeTokenResponse>.Invalid(
				"grant_type must be 'authorization_code'.");
		}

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

		var codeHash = Base64Url.EncodeToString(
			SHA256.HashData(Encoding.UTF8.GetBytes(request.Code)));

		var authCode = await authorizationCodeRepository.FindByCodeHashAsync(
			codeHash,
			cancellationToken);

		if (authCode is null)
		{
			return TypedResult<ExchangeTokenResponse>.Invalid(
				"Authorization code is invalid.");
		}

		if (authCode.ClientId != client.Id)
		{
			return TypedResult<ExchangeTokenResponse>.Invalid(
				"Authorization code was issued to another client.");
		}

		if (authCode.RedirectUri != request.RedirectUri)
		{
			return TypedResult<ExchangeTokenResponse>.Invalid(
				"redirect_uri does not match the original authorization request.");
		}

		if (authCode.ExpiresAt <= DateTimeOffset.UtcNow)
		{
			return TypedResult<ExchangeTokenResponse>.Invalid(
				"Authorization code has expired.");
		}

		if (authCode.UsedAt.HasValue)
		{
			return await RejectReusedCodeAsync(
				authCode.Id,
				cancellationToken);
		}

		if (authCode.RevokedAt.HasValue)
		{
			return TypedResult<ExchangeTokenResponse>.Invalid(
				"Authorization code has been revoked.");
		}

		var verifierHash = Base64Url.EncodeToString(
			SHA256.HashData(Encoding.UTF8.GetBytes(request.CodeVerifier)));

		if (verifierHash != authCode.CodeChallenge.Value)
		{
			return TypedResult<ExchangeTokenResponse>.Invalid(
				"code_verifier does not match code_challenge.");
		}

		var user = await userRepository.FindByIdAsync(
			authCode.UserId,
			cancellationToken);

		if (user is null || !user.IsActive)
		{
			return TypedResult<ExchangeTokenResponse>.Invalid(
				"The user this authorization code was issued to is not available.");
		}

		if (authCode.CreatedAt < user.PasswordChangedAt)
		{
			return TypedResult<ExchangeTokenResponse>.Invalid(
				"Authorization code was issued before the user's password changed.");
		}

		authCode.MarkAsUsed();

		var scopes = authCode.Scopes
			.Split(' ', StringSplitOptions.RemoveEmptyEntries)
			.ToHashSet(Scope.Comparer);

		var accessToken = tokenService.GenerateAccessToken(
			authCode.UserId,
			client.ClientId,
			authCode.Scopes);

		string? idToken = null;

		if (scopes.Contains("openid"))
		{
			idToken = tokenService.GenerateIdToken(
				authCode.UserId,
				client.ClientId,
				authCode.CreatedAt,
				authCode.Nonce,
				scopes.Contains("profile") ? user.DisplayName : null,
				scopes.Contains("email") ? user.Email.Value : null,
				scopes.Contains("email") ? user.EmailVerified : null);
		}

		string? refreshToken = null;

		if (scopes.Contains("offline_access"))
		{
			var (plainToken, tokenHash) = tokenService.GenerateRefreshToken();

			refreshTokenRepository.Add(new RefreshToken(
				tokenHash,
				authCode.UserId,
				client.Id,
				DateTimeOffset.UtcNow.AddDays(30),
				authCode.Scopes,
				authCode.Id));

			refreshToken = plainToken;
		}

		if (!await unitOfWork.TrySaveChangesAsync(cancellationToken))
		{
			// Another request used this code after it was read here. The failed save discarded
			// this exchange's changes, so the loser answers exactly as a sequential reuse would.
			return await RejectReusedCodeAsync(
				authCode.Id,
				cancellationToken);
		}

		return TypedResult<ExchangeTokenResponse>.Success(
			new ExchangeTokenResponse(
				accessToken,
				idToken,
				refreshToken,
				"Bearer",
				tokenService.AccessTokenExpirySeconds,
				authCode.Scopes));
	}

	/// <summary>
	///		Revokes every refresh token issued from the authorization code and answers that the
	///		code has already been used, per RFC 6749 section 4.1.2.
	///		The save carries no tracked modification, only the staged family revocation, so it
	///		cannot conflict.
	/// </summary>
	/// <param name="authorizationCodeId">
	///		The identifier of the reused authorization code, which is its refresh token family.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	private async Task<TypedResult<ExchangeTokenResponse>> RejectReusedCodeAsync(
		Guid authorizationCodeId,
		CancellationToken cancellationToken)
	{
		await refreshTokenRepository.RevokeByTokenFamilyAsync(
			authorizationCodeId,
			cancellationToken);

		await unitOfWork.SaveChangesAsync(cancellationToken);

		return TypedResult<ExchangeTokenResponse>.Invalid(
			"Authorization code has already been used.");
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
