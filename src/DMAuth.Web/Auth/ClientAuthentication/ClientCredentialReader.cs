using System.Net;
using System.Text;
using DMAuth.Application.Common.Results;
using Microsoft.Extensions.Primitives;

namespace DMAuth.Web.Auth.ClientAuthentication;

/// <summary>
///		Resolves the client credentials of a token or revocation request from its
///		<c>Authorization</c> header (client_secret_basic) and its <c>client_id</c> and
///		<c>client_secret</c> form fields (client_secret_post, or none for a public client),
///		the one credential-reading path both endpoints share.
/// </summary>
public static class ClientCredentialReader
{
	private const string BasicScheme = "Basic";
	private const string ClientIdField = "client_id";
	private const string ClientSecretField = "client_secret";
	private const string InvalidRequestError = "invalid_request";
	private const string InvalidClientError = "invalid_client";
	private const int StackBufferThreshold = 256;

	/// <summary>
	///		Reads the request's credentials and resolves them in the order R1 to R5:
	///		a Basic header together with a form secret is <c>invalid_request</c>;
	///		a Basic header that cannot be decoded is <c>invalid_client</c>;
	///		a Basic header whose client id differs from a form client id is <c>invalid_request</c>;
	///		any other Basic header supplies the credentials; without one the form fields do.
	///		Every failure is returned as a result, never raised.
	/// </summary>
	/// <param name="request">
	///		The HTTP request whose <c>Authorization</c> header and form fields are read.
	/// </param>
	/// <returns>
	///		The resolved credentials, an <see cref="ResultError.Invalid"/> failure carrying
	///		<c>invalid_request</c>, or an <see cref="ResultError.Unauthorized"/> failure carrying
	///		<c>invalid_client</c>.
	/// </returns>
	public static async Task<TypedResult<ClientCredentials>> ReadAsync(HttpRequest request)
	{
		var form = request.HasFormContentType
			? await request.ReadFormAsync(request.HttpContext.RequestAborted)
			: FormCollection.Empty;

		var formClientId = FirstValue(form[ClientIdField]);
		var formClientSecret = FirstValue(form[ClientSecretField]);

		if (!TryGetBasicParameter(request.Headers.Authorization, out var basicParameter))
		{
			return TypedResult<ClientCredentials>.Success(
				new ClientCredentials(
					formClientId,
					formClientSecret.Length > 0 ? formClientSecret : null,
					false));
		}

		if (formClientSecret.Length > 0)
		{
			return TypedResult<ClientCredentials>.Invalid(InvalidRequestError);
		}

		if (!TryDecodeBasicCredentials(
			basicParameter,
			out var basicClientId,
			out var basicClientSecret))
		{
			return TypedResult<ClientCredentials>.Unauthorized(InvalidClientError);
		}

		if (formClientId.Length > 0
			&& !string.Equals(formClientId, basicClientId, StringComparison.Ordinal))
		{
			return TypedResult<ClientCredentials>.Invalid(InvalidRequestError);
		}

		return TypedResult<ClientCredentials>.Success(
			new ClientCredentials(
				basicClientId,
				basicClientSecret,
				true));
	}

	private static string FirstValue(StringValues values) =>
		values.Count > 0
			? values[0] ?? string.Empty
			: string.Empty;

	private static bool TryGetBasicParameter(
		StringValues authorization,
		out string parameter)
	{
		parameter = string.Empty;

		var header = authorization.ToString().Trim();
		var separatorIndex = header.IndexOf(' ');
		var scheme = separatorIndex < 0
			? header
			: header[..separatorIndex];

		if (!string.Equals(scheme, BasicScheme, StringComparison.OrdinalIgnoreCase))
		{
			return false;
		}

		parameter = separatorIndex < 0
			? string.Empty
			: header[(separatorIndex + 1)..].Trim();

		return true;
	}

	private static bool TryDecodeBasicCredentials(
		string parameter,
		out string clientId,
		out string clientSecret)
	{
		clientId = string.Empty;
		clientSecret = string.Empty;

		var maxLength = (parameter.Length + 3) / 4 * 3;
		Span<byte> buffer = maxLength <= StackBufferThreshold
			? stackalloc byte[StackBufferThreshold]
			: new byte[maxLength];

		if (!Convert.TryFromBase64String(parameter, buffer, out var bytesWritten))
		{
			return false;
		}

		var decoded = Encoding.UTF8.GetString(buffer[..bytesWritten]);
		var colonIndex = decoded.IndexOf(':');

		if (colonIndex < 0)
		{
			return false;
		}

		clientId = WebUtility.UrlDecode(decoded[..colonIndex]);
		clientSecret = WebUtility.UrlDecode(decoded[(colonIndex + 1)..]);

		return clientId.Length > 0;
	}
}
