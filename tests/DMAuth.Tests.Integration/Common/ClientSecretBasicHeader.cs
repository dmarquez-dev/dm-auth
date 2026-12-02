using System.Net;
using System.Text;

namespace DMAuth.Tests.Integration.Common;

/// <summary>
///		Builds <c>Authorization</c> header values for the <c>client_secret_basic</c>
///		client authentication method.
/// </summary>
public static class ClientSecretBasicHeader
{
	/// <summary>
	///		Builds a <c>Basic</c> header value from a client id and secret, encoding each with
	///		<c>application/x-www-form-urlencoded</c> before joining them with a colon and
	///		base64-encoding the UTF-8 result, per RFC 6749 §2.3.1.
	/// </summary>
	/// <param name="clientId">
	///		The OAuth client identifier.
	/// </param>
	/// <param name="clientSecret">
	///		The plain client secret.
	/// </param>
	/// <returns>
	///		The complete header value, scheme included, such as <c>Basic ZG1hdXRo...</c>.
	/// </returns>
	public static string Create(
		string clientId,
		string clientSecret) =>
			FromEncodedCredentials(
				WebUtility.UrlEncode(clientId),
				WebUtility.UrlEncode(clientSecret));

	/// <summary>
	///		Builds a <c>Basic</c> header value from a client id and secret that the caller has
	///		already encoded, joining them with a colon and base64-encoding the UTF-8 result.
	/// </summary>
	/// <param name="encodedClientId">
	///		The client identifier, already form-urlencoded.
	/// </param>
	/// <param name="encodedClientSecret">
	///		The client secret, already form-urlencoded.
	/// </param>
	/// <returns>
	///		The complete header value, scheme included.
	/// </returns>
	public static string FromEncodedCredentials(
		string encodedClientId,
		string encodedClientSecret) =>
			"Basic " + Convert.ToBase64String(
				Encoding.UTF8.GetBytes($"{encodedClientId}:{encodedClientSecret}"));
}
