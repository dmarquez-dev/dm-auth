using System.Buffers.Text;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using DMAuth.Application.Common.Interfaces;
using DMAuth.Application.Common.Settings;
using DMAuth.Infrastructure.Security;
using Microsoft.IdentityModel.Tokens;

namespace DMAuth.Infrastructure.Services;

/// <summary>
///		Generates RSA-signed JWT access tokens, OIDC ID tokens, and opaque refresh tokens.
///		Signs with the credentials of the process-wide <see cref="RsaSigningKey"/>, whose
///		<c>kid</c> is the RFC 7638 JWK Thumbprint the JWKS endpoint advertises.
///		Holds no per-request state, so it is registered as a singleton.
/// </summary>
/// <param name="settings">
///		JWT configuration including the issuer, audience, and expiry settings.
/// </param>
/// <param name="signingKey">
///		The RSA signing key holder whose credentials sign every JWT.
/// </param>
public sealed class TokenService(
	JwtSettings settings,
	RsaSigningKey signingKey)
		: ITokenService
{
	private readonly JwtSettings _settings = settings;
	private readonly SigningCredentials _signingCredentials = signingKey.SigningCredentials;
	private readonly JwtSecurityTokenHandler _tokenHandler = new();

	/// <inheritdoc />
	public int AccessTokenExpirySeconds =>
		_settings.AccessTokenExpiryMinutes * 60;

	/// <inheritdoc />
	public string GenerateAccessToken(
		Guid userId,
		string oauthClientId,
		string scope)
	{
		var now = DateTime.UtcNow;

		var claims = new List<Claim>
		{
			new(JwtRegisteredClaimNames.Sub, userId.ToString()),
			new(JwtRegisteredClaimNames.Iat, new DateTimeOffset(now).ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
			new("scope", scope),
			new("client_id", oauthClientId),
		};

		var token = new JwtSecurityToken(
			issuer: _settings.Issuer,
			audience: _settings.Audience,
			claims: claims,
			notBefore: now,
			expires: now.AddMinutes(_settings.AccessTokenExpiryMinutes),
			signingCredentials: _signingCredentials);

		return _tokenHandler.WriteToken(token);
	}

	/// <inheritdoc />
	public string GenerateIdToken(
		Guid userId,
		string oauthClientId,
		DateTimeOffset authTime,
		string? nonce,
		string? displayName,
		string? email,
		bool? emailVerified)
	{
		var now = DateTime.UtcNow;

		var claims = new List<Claim>
		{
			new(JwtRegisteredClaimNames.Sub, userId.ToString()),
			new(JwtRegisteredClaimNames.Iat, new DateTimeOffset(now).ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
			new(JwtRegisteredClaimNames.AuthTime, authTime.ToUnixTimeSeconds().ToString(), ClaimValueTypes.Integer64),
		};

		if (nonce is not null)
		{
			claims.Add(new Claim(JwtRegisteredClaimNames.Nonce, nonce));
		}

		if (displayName is not null)
		{
			claims.Add(new Claim(JwtRegisteredClaimNames.Name, displayName));
		}

		if (email is not null)
		{
			claims.Add(new Claim(JwtRegisteredClaimNames.Email, email));

			if (emailVerified.HasValue)
			{
				claims.Add(new Claim("email_verified", emailVerified.Value.ToString().ToLowerInvariant(), ClaimValueTypes.Boolean));
			}
		}

		var token = new JwtSecurityToken(
			issuer: _settings.Issuer,
			audience: oauthClientId,
			claims: claims,
			notBefore: now,
			expires: now.AddMinutes(_settings.IdTokenExpiryMinutes),
			signingCredentials: _signingCredentials);

		return _tokenHandler.WriteToken(token);
	}

	/// <inheritdoc />
	public (string PlainToken, string TokenHash) GenerateRefreshToken()
	{
		var plain = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
		var hash = Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(plain)));
		return (plain, hash);
	}
}
