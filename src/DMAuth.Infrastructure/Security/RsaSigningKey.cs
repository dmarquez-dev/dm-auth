using System.Security.Cryptography;
using System.Text;
using DMAuth.Application.Common.Settings;
using Microsoft.IdentityModel.Tokens;

namespace DMAuth.Infrastructure.Security;

/// <summary>
///		Holds the RSA key that signs every JWT this server issues, imported once from the
///		configured PEM, together with its security key and signing credentials.
///		Registered as a singleton, so the token service and the JWKS endpoint read one key,
///		and disposing the container disposes the RSA instance.
/// </summary>
public sealed class RsaSigningKey
	: IDisposable
{
	/// <summary>
	///		Imports the RSA private key from the configured PEM and builds the signing credentials.
	///		The key identifier is the RFC 7638 JWK Thumbprint of the public key.
	///		The credentials sign through a provider factory owned by this holder that does not cache
	///		providers, never through Microsoft.IdentityModel's process-wide default factory, whose
	///		cache would hand a provider over this RSA instance, once disposed, to any later holder
	///		of the same key in the process.
	/// </summary>
	/// <param name="settings">
	///		JWT configuration containing the PEM-encoded RSA private key.
	/// </param>
	public RsaSigningKey(JwtSettings settings)
	{
		Rsa = RSA.Create();
		Rsa.ImportFromPem(settings.RsaPrivateKeyPem);

		KeyId = ComputeKeyId(Rsa);
		SecurityKey = new RsaSecurityKey(Rsa) { KeyId = KeyId };
		SigningCredentials = new SigningCredentials(
			SecurityKey,
			SecurityAlgorithms.RsaSha256)
		{
			CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false }
		};
	}

	/// <summary>
	///		The RSA instance holding the private signing key.
	/// </summary>
	public RSA Rsa { get; }

	/// <summary>
	///		The key identifier, the RFC 7638 JWK Thumbprint of the public key.
	///		Stamped as the <c>kid</c> header on every JWT and advertised by the JWKS endpoint.
	/// </summary>
	public string KeyId { get; }

	/// <summary>
	///		The security key over <see cref="Rsa"/>, carrying <see cref="KeyId"/>.
	/// </summary>
	public RsaSecurityKey SecurityKey { get; }

	/// <summary>
	///		The RS256 signing credentials over <see cref="SecurityKey"/>.
	/// </summary>
	public SigningCredentials SigningCredentials { get; }

	/// <summary>
	///		Disposes the RSA instance.
	/// </summary>
	public void Dispose() =>
		Rsa.Dispose();

	/// <summary>
	///		Computes the RFC 7638 JWK Thumbprint: Base64Url(SHA-256(minimal JWK JSON)).
	///		The JSON contains only <c>e</c>, <c>kty</c>, and <c>n</c> in alphabetical order
	///		with no extra whitespace.
	/// </summary>
	private static string ComputeKeyId(RSA rsa)
	{
		var parameters = rsa.ExportParameters(includePrivateParameters: false);
		var modulus = Base64UrlEncoder.Encode(parameters.Modulus!);
		var exponent = Base64UrlEncoder.Encode(parameters.Exponent!);
		var thumbprintJson = $"{{\"e\":\"{exponent}\",\"kty\":\"RSA\",\"n\":\"{modulus}\"}}";
		var hash = SHA256.HashData(Encoding.UTF8.GetBytes(thumbprintJson));

		return Base64UrlEncoder.Encode(hash);
	}
}
