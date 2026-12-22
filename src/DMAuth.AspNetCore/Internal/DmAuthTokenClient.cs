using System.Globalization;
using System.Net;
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
	///		Refreshed, with the new tokens, when DM Auth answered a success status with an access
	///		token; refused when it answered 400 or 401; unavailable for everything else: discovery
	///		failed or names no token endpoint, the call threw or timed out, DM Auth answered another
	///		status, or a success body was not JSON, held no access token, or held a string that cannot
	///		be read.
	/// </returns>
	/// <exception cref="OperationCanceledException">
	///		Thrown when <paramref name="cancellationToken"/> is cancelled.
	/// </exception>
	public async Task<DmAuthRefreshOutcome> RefreshAsync(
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
			return DmAuthRefreshOutcome.Unavailable;
		}

		var tokenEndpoint = configuration.TokenEndpoint;

		if (string.IsNullOrEmpty(tokenEndpoint))
		{
			logger.LogWarning(
				"DM Auth token refresh could not run: the discovery document names no token_endpoint.");
			return DmAuthRefreshOutcome.Unavailable;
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
			return DmAuthRefreshOutcome.Unavailable;
		}

		if (!response.IsSuccessStatusCode)
		{
			// DM Auth answers a refused grant 400 and refused client credentials 401. Any other
			// status, such as 429 or a 5xx, says nothing about the session.
			return response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized
				? DmAuthRefreshOutcome.Refused
				: DmAuthRefreshOutcome.Unavailable;
		}

		var tokens = await ReadTokenResponseAsync(
			response,
			tokenEndpoint,
			cancellationToken);

		return tokens is null
			? DmAuthRefreshOutcome.Unavailable
			: DmAuthRefreshOutcome.Refreshed(tokens);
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
			// InvalidOperationException. Without the document the call cannot run, which says nothing
			// about the session.
			logger.LogWarning(
				"DM Auth token {Operation} could not read the discovery document at {MetadataAddress}: {ExceptionType}.",
				operation,
				options.MetadataAddress,
				exception.GetType().Name);
			return null;
		}
	}

	// Answers the response whatever its status, logging a non-success one, or null when the call
	// threw or timed out.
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
			try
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
			catch (InvalidOperationException)
			{
				// Parsing does not decode the strings, so one that is not valid text, such as the
				// escape of an unpaired surrogate, throws only when it is read.
				logger.LogWarning(
					"DM Auth token refresh at {Endpoint} answered {StatusCode} with a string that cannot be read.",
					tokenEndpoint,
					(int)response.StatusCode);
				return null;
			}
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

	// Zero or less is not usable: the session would refresh on every request.
	private static int? ReadExpiresIn(JsonElement root)
	{
		if (root.ValueKind != JsonValueKind.Object
			|| !root.TryGetProperty("expires_in", out var property))
		{
			return null;
		}

		if (property.ValueKind == JsonValueKind.Number
			&& property.TryGetInt32(out var seconds)
			&& seconds > 0)
		{
			return seconds;
		}

		if (property.ValueKind == JsonValueKind.String
			&& int.TryParse(
				property.GetString(),
				NumberStyles.Integer,
				CultureInfo.InvariantCulture,
				out seconds)
			&& seconds > 0)
		{
			return seconds;
		}

		return null;
	}
}
