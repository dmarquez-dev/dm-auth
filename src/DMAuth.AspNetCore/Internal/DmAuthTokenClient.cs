using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace DMAuth.AspNetCore.Internal;

/// <summary>
///		Refreshes and revokes refresh tokens at DM Auth through the named client
///		<see cref="DmAuthDefaults.HttpClientName"/>, authenticating with client_secret_post: the
///		client id and secret travel in the form body, never in an <c>Authorization</c> header.
///		Endpoints are read from DM Auth's discovery document through the OpenID Connect handler's
///		configuration manager.
///		Every failure is logged once at warning with the endpoint and the status or exception type,
///		never with a token or the secret. Only a cancellation of the caller's token escapes.
/// </summary>
/// <param name="httpClientFactory">
///		The factory that creates the named client.
/// </param>
/// <param name="openIdConnectOptions">
///		The OpenID Connect options holding the client credentials and the configuration manager.
/// </param>
/// <param name="logger">
///		The logger that records failed calls.
/// </param>
internal sealed class DmAuthTokenClient(
	IHttpClientFactory httpClientFactory,
	IOptionsMonitor<OpenIdConnectOptions> openIdConnectOptions,
	ILogger<DmAuthTokenClient> logger)
{
	private const string RefreshOperation = "refresh";
	private const string RevocationOperation = "revocation";

	/// <summary>
	///		Exchanges <paramref name="refreshToken"/> for new tokens with the refresh_token grant.
	/// </summary>
	/// <param name="refreshToken">
	///		The saved refresh token.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		The new tokens, or <see langword="null"/> when the refresh failed: DM Auth answered a
	///		non-success status, the call threw or timed out, or the response had no access token.
	/// </returns>
	/// <exception cref="OperationCanceledException">
	///		Thrown when <paramref name="cancellationToken"/> is cancelled.
	/// </exception>
	public async Task<DmAuthTokenResponse?> RefreshAsync(
		string refreshToken,
		CancellationToken cancellationToken)
	{
		var options = openIdConnectOptions.Get(OpenIdConnectDefaults.AuthenticationScheme);
		var configuration = await GetConfigurationAsync(
			options,
			RefreshOperation,
			cancellationToken);

		if (configuration is null)
		{
			return null;
		}

		var tokenEndpoint = configuration.TokenEndpoint;

		if (string.IsNullOrEmpty(tokenEndpoint))
		{
			logger.LogWarning(
				"DM Auth token refresh could not run: the discovery document names no token_endpoint.");
			return null;
		}

		using var response = await PostFormAsync(
			tokenEndpoint,
			[
				new("grant_type", "refresh_token"),
				new("refresh_token", refreshToken),
				new("client_id", options.ClientId!),
				new("client_secret", options.ClientSecret!),
			],
			RefreshOperation,
			cancellationToken);

		if (response is null)
		{
			return null;
		}

		return await ReadTokenResponseAsync(
			response,
			tokenEndpoint,
			cancellationToken);
	}

	/// <summary>
	///		Revokes <paramref name="refreshToken"/> at DM Auth's revocation endpoint.
	///		A refused, failed or timed-out revocation, or one that cannot run because the discovery
	///		document names no revocation endpoint, is logged and does not throw.
	/// </summary>
	/// <param name="refreshToken">
	///		The saved refresh token.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		A task that completes when the revocation was answered or its failure was logged.
	/// </returns>
	/// <exception cref="OperationCanceledException">
	///		Thrown when <paramref name="cancellationToken"/> is cancelled.
	/// </exception>
	public async Task RevokeAsync(
		string refreshToken,
		CancellationToken cancellationToken)
	{
		var options = openIdConnectOptions.Get(OpenIdConnectDefaults.AuthenticationScheme);
		var configuration = await GetConfigurationAsync(
			options,
			RevocationOperation,
			cancellationToken);

		if (configuration is null)
		{
			return;
		}

		var revocationEndpoint = configuration.RevocationEndpoint;

		if (string.IsNullOrEmpty(revocationEndpoint))
		{
			logger.LogWarning(
				"DM Auth token revocation could not run: the discovery document names no revocation_endpoint.");
			return;
		}

		using var response = await PostFormAsync(
			revocationEndpoint,
			[
				new("token", refreshToken),
				new("client_id", options.ClientId!),
				new("client_secret", options.ClientSecret!),
			],
			RevocationOperation,
			cancellationToken);
	}

	private async Task<OpenIdConnectConfiguration?> GetConfigurationAsync(
		OpenIdConnectOptions options,
		string operation,
		CancellationToken cancellationToken)
	{
		try
		{
			return await options.ConfigurationManager!.GetConfigurationAsync(cancellationToken);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception exception) when (exception is InvalidOperationException
			or HttpRequestException
			or OperationCanceledException)
		{
			// The configuration manager wraps a failed or timed-out discovery request in an
			// InvalidOperationException; the call fails exactly as a refused request would.
			logger.LogWarning(
				"DM Auth token {Operation} could not read the discovery document at {MetadataAddress}: {ExceptionType}.",
				operation,
				options.MetadataAddress,
				exception.GetType().Name);
			return null;
		}
	}

	private async Task<HttpResponseMessage?> PostFormAsync(
		string endpoint,
		IEnumerable<KeyValuePair<string, string>> fields,
		string operation,
		CancellationToken cancellationToken)
	{
		using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
		{
			Content = new FormUrlEncodedContent(fields),
		};

		var httpClient = httpClientFactory.CreateClient(DmAuthDefaults.HttpClientName);
		HttpResponseMessage response;

		try
		{
			response = await httpClient.SendAsync(request, cancellationToken);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			throw;
		}
		catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
		{
			// An OperationCanceledException the caller did not ask for is the named client's
			// timeout elapsing.
			logger.LogWarning(
				"DM Auth token {Operation} at {Endpoint} failed: {ExceptionType}.",
				operation,
				endpoint,
				exception.GetType().Name);
			return null;
		}

		if (!response.IsSuccessStatusCode)
		{
			logger.LogWarning(
				"DM Auth token {Operation} at {Endpoint} was answered {StatusCode}.",
				operation,
				endpoint,
				(int)response.StatusCode);
			response.Dispose();
			return null;
		}

		return response;
	}

	private async Task<DmAuthTokenResponse?> ReadTokenResponseAsync(
		HttpResponseMessage response,
		string tokenEndpoint,
		CancellationToken cancellationToken)
	{
		JsonDocument document;

		try
		{
			await using var body = await response.Content.ReadAsStreamAsync(cancellationToken);
			document = await JsonDocument.ParseAsync(
				body,
				cancellationToken: cancellationToken);
		}
		catch (JsonException)
		{
			logger.LogWarning(
				"DM Auth token refresh at {Endpoint} answered {StatusCode} with a body that is not JSON.",
				tokenEndpoint,
				(int)response.StatusCode);
			return null;
		}

		using (document)
		{
			var root = document.RootElement;
			var accessToken = ReadString(root, "access_token");

			if (string.IsNullOrEmpty(accessToken))
			{
				logger.LogWarning(
					"DM Auth token refresh at {Endpoint} answered {StatusCode} without an access_token.",
					tokenEndpoint,
					(int)response.StatusCode);
				return null;
			}

			return new DmAuthTokenResponse(
				accessToken,
				ReadString(root, "refresh_token"),
				ReadString(root, "id_token"),
				ReadExpiresIn(root));
		}
	}

	private static string? ReadString(
		JsonElement root,
		string propertyName)
	{
		if (root.ValueKind != JsonValueKind.Object
			|| !root.TryGetProperty(propertyName, out var property)
			|| property.ValueKind != JsonValueKind.String)
		{
			return null;
		}

		return property.GetString();
	}

	private static int? ReadExpiresIn(JsonElement root)
	{
		if (root.ValueKind != JsonValueKind.Object
			|| !root.TryGetProperty("expires_in", out var property))
		{
			return null;
		}

		if (property.ValueKind == JsonValueKind.Number
			&& property.TryGetInt32(out var seconds))
		{
			return seconds;
		}

		if (property.ValueKind == JsonValueKind.String
			&& int.TryParse(
				property.GetString(),
				NumberStyles.Integer,
				CultureInfo.InvariantCulture,
				out seconds))
		{
			return seconds;
		}

		return null;
	}
}
