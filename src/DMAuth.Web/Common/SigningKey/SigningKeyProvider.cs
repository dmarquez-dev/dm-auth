using DMAuth.Infrastructure.Security;
using Microsoft.IdentityModel.Tokens;

namespace DMAuth.Web.Common.SigningKey;

/// <summary>
///		Derives the public key parameters from the process-wide RSA signing key once at startup.
///		Registered as a singleton, and reads the same <see cref="RsaSigningKey"/> the token service
///		signs with, so the JWKS endpoint advertises the key and <c>kid</c> of every issued JWT.
/// </summary>
public sealed class SigningKeyProvider : ISigningKeyProvider
{
	/// <inheritdoc />
	public string KeyId { get; }

	/// <inheritdoc />
	public string Modulus { get; }

	/// <inheritdoc />
	public string Exponent { get; }

	/// <summary>
	///		Exports the public key parameters of the signing key and takes its RFC 7638
	///		JWK Thumbprint as the key identifier.
	/// </summary>
	/// <param name="signingKey">
	///		The RSA signing key holder whose key signs every JWT.
	/// </param>
	public SigningKeyProvider(RsaSigningKey signingKey)
	{
		var parameters = signingKey.Rsa.ExportParameters(includePrivateParameters: false);
		Modulus = Base64UrlEncoder.Encode(parameters.Modulus!);
		Exponent = Base64UrlEncoder.Encode(parameters.Exponent!);
		KeyId = signingKey.KeyId;
	}
}
