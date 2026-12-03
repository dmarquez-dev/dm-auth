using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DMAuth.Application.Features.Clients.Register;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using System.Net;
using System.Net.Http.Json;

namespace DMAuth.Tests.Integration.Auth;

/// <summary>
///		Integration tests for POST /connect/revoke.
///		Per RFC 7009, the endpoint authenticates the client, then returns 200 OK whether the token
///		existed, was already revoked, or was issued to another client, revoking it only when it
///		was issued to the authenticated client.
/// </summary>
public class RevokeTokenTests(IntegrationTestFactory factory)
	: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	private const string TestRedirectUri = "https://example.com/callback";
	private static readonly string CodeVerifier = new('v', 43);

	[Fact]
	public async Task RevokeToken_WithMissingToken_Returns400BadRequest()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rvnone-{suffix}@example.com",
			$"rvnone-{suffix}",
			cancellationToken: TestCancellationToken);

		var formData = new FormUrlEncodedContent([]);

		// Act
		var response = await httpClient.PostAsync("/connect/revoke", formData, TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var body = await ReadErrorBodyAsync(response);
		body.Should().BeEquivalentTo(new Dictionary<string, string>
		{
			["error"] = "invalid_request",
			["error_description"] = "'Client Id' must not be empty. 'Token' must not be empty.",
		});
	}

	[Fact]
	public async Task RevokeToken_WithEmptyClientId_Returns400InvalidRequestWithDescription()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rvemptycid-{suffix}@example.com",
			$"rvemptycid-{suffix}",
			cancellationToken: TestCancellationToken);

		// Act
		var response = await RevokeAsync(
			httpClient,
			[
				new("token", "abc"),
				new("client_id", string.Empty),
			]);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var body = await ReadErrorBodyAsync(response);
		body.Should().BeEquivalentTo(new Dictionary<string, string>
		{
			["error"] = "invalid_request",
			["error_description"] = "'Client Id' must not be empty.",
		});
	}

	[Fact]
	public async Task RevokeToken_WhenBasicHeaderIsMalformed_Returns401WithBasicChallenge()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rvbasicmal-{suffix}@example.com",
			$"rvbasicmal-{suffix}",
			cancellationToken: TestCancellationToken);

		// Act
		var response = await RevokeAsync(
			httpClient,
			[
				new("token", "abc"),
			],
			"Basic !!!not-base64");

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
		var body = await ReadErrorBodyAsync(response);
		body.Should().BeEquivalentTo(new Dictionary<string, string>
		{
			["error"] = "invalid_client",
		});
		response.Headers.WwwAuthenticate.Should().Contain(challenge =>
			string.Equals(challenge.Scheme, "Basic", StringComparison.OrdinalIgnoreCase));
	}

	[Fact]
	public async Task RevokeToken_WithUnknownToken_Returns200Ok()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rvunk-{suffix}@example.com",
			$"rvunk-{suffix}",
			cancellationToken: TestCancellationToken);

		var oauthClientId = await RegisterClientAsync(httpClient);

		var formData = new FormUrlEncodedContent(
		[
			new("token", "unknown_refresh_token_value"),
			new("client_id", oauthClientId),
		]);

		var response = await httpClient.PostAsync("/connect/revoke", formData, TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.OK);
	}

	[Fact]
	public async Task RevokeToken_WithActiveToken_Returns200Ok()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rvactive-{suffix}@example.com",
			$"rvactive-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, refreshToken) = await GetRefreshTokenAsync(httpClient);

		var formData = new FormUrlEncodedContent(
		[
			new("token", refreshToken),
			new("client_id", oauthClientId),
		]);

		var response = await httpClient.PostAsync("/connect/revoke", formData, TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.OK);
	}

	[Fact]
	public async Task RevokeToken_WhenCalledTwiceWithSameToken_Returns200OkBothTimes()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rvtwice-{suffix}@example.com",
			$"rvtwice-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, refreshToken) = await GetRefreshTokenAsync(httpClient);

		var formData = new FormUrlEncodedContent(
		[
			new("token", refreshToken),
			new("client_id", oauthClientId),
		]);

		await httpClient.PostAsync("/connect/revoke", formData, TestCancellationToken);

		// Second call with the same (now revoked) token should still succeed per RFC 7009
		var secondResponse = await httpClient.PostAsync("/connect/revoke", formData, TestCancellationToken);

		secondResponse.StatusCode.Should().Be(HttpStatusCode.OK);
	}

	[Fact]
	public async Task RevokeToken_WhenTokenIssuedToAnotherClient_Returns200AndTokenStaysUsable()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rvother-{suffix}@example.com",
			$"rvother-{suffix}",
			cancellationToken: TestCancellationToken);

		var (clientAId, refreshToken) = await GetRefreshTokenAsync(httpClient);
		var clientBId = await RegisterClientAsync(httpClient);

		// Act
		var revokeResponse = await RevokeAsync(
			httpClient,
			[
				new("token", refreshToken),
				new("client_id", clientBId),
			]);

		// Assert
		revokeResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		var rotateResponse = await RotateRawAsync(httpClient, clientAId, refreshToken);
		rotateResponse.StatusCode.Should().Be(HttpStatusCode.OK);
	}

	[Fact]
	public async Task RevokeToken_WhenTokenIssuedToSameClient_RevokesToken()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rvsame-{suffix}@example.com",
			$"rvsame-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, refreshToken) = await GetRefreshTokenAsync(httpClient);

		// Act
		var revokeResponse = await RevokeAsync(
			httpClient,
			[
				new("token", refreshToken),
				new("client_id", oauthClientId),
			]);

		// Assert
		revokeResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		var rotateResponse = await RotateRawAsync(httpClient, oauthClientId, refreshToken);
		rotateResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var rotateBody = await ReadErrorBodyAsync(rotateResponse);
		rotateBody.Should().ContainKey("error").WhoseValue.Should().Be("invalid_grant");
	}

	[Fact]
	public async Task RevokeToken_WhenConfidentialClientSendsWrongSecret_Returns401InvalidClient()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rvconfbad-{suffix}@example.com",
			$"rvconfbad-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, clientSecret) = await RegisterConfidentialClientAsync(httpClient);
		var refreshToken = await GetConfidentialRefreshTokenAsync(
			httpClient,
			oauthClientId,
			clientSecret);

		// Act
		var response = await RevokeAsync(
			httpClient,
			[
				new("token", refreshToken),
				new("client_id", oauthClientId),
				new("client_secret", "wrong_client_secret"),
			]);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
		var body = await ReadErrorBodyAsync(response);
		body.Should().BeEquivalentTo(new Dictionary<string, string>
		{
			["error"] = "invalid_client",
		});
		response.Headers.WwwAuthenticate.Should().BeEmpty();
	}

	[Fact]
	public async Task RevokeToken_WhenBasicSecretIsWrong_Returns401WithBasicChallenge()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rvbasicbad-{suffix}@example.com",
			$"rvbasicbad-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, clientSecret) = await RegisterConfidentialClientAsync(httpClient);
		var refreshToken = await GetConfidentialRefreshTokenAsync(
			httpClient,
			oauthClientId,
			clientSecret);

		// Act
		var response = await RevokeAsync(
			httpClient,
			[
				new("token", refreshToken),
			],
			ClientSecretBasicHeader.Create(oauthClientId, "wrong_client_secret"));

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
		var body = await ReadErrorBodyAsync(response);
		body.Should().BeEquivalentTo(new Dictionary<string, string>
		{
			["error"] = "invalid_client",
		});
		response.Headers.WwwAuthenticate.Should().Contain(challenge =>
			string.Equals(challenge.Scheme, "Basic", StringComparison.OrdinalIgnoreCase));
	}

	[Fact]
	public async Task RevokeToken_WhenConfidentialClientSendsBasicCredentials_RevokesToken()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rvbasicok-{suffix}@example.com",
			$"rvbasicok-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, clientSecret) = await RegisterConfidentialClientAsync(httpClient);
		var refreshToken = await GetConfidentialRefreshTokenAsync(
			httpClient,
			oauthClientId,
			clientSecret);

		// Act
		var revokeResponse = await RevokeAsync(
			httpClient,
			[
				new("token", refreshToken),
			],
			ClientSecretBasicHeader.Create(oauthClientId, clientSecret));

		// Assert
		revokeResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		var rotateResponse = await RotateRawAsync(
			httpClient,
			oauthClientId,
			refreshToken,
			clientSecret);
		rotateResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var rotateBody = await ReadErrorBodyAsync(rotateResponse);
		rotateBody.Should().ContainKey("error").WhoseValue.Should().Be("invalid_grant");
	}

	[Fact]
	public async Task RevokeToken_WhenClientIdIsUnknown_Returns401InvalidClient()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rvunkcid-{suffix}@example.com",
			$"rvunkcid-{suffix}",
			cancellationToken: TestCancellationToken);

		var (_, refreshToken) = await GetRefreshTokenAsync(httpClient);

		// Act
		var response = await RevokeAsync(
			httpClient,
			[
				new("token", refreshToken),
				new("client_id", $"dmauth_unregistered_{suffix}"),
			]);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
		var body = await ReadErrorBodyAsync(response);
		body.Should().BeEquivalentTo(new Dictionary<string, string>
		{
			["error"] = "invalid_client",
		});
	}

	[Fact]
	public async Task RevokeToken_WhenCredentialsSentInHeaderAndForm_Returns400InvalidRequest()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rvbasicboth-{suffix}@example.com",
			$"rvbasicboth-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, clientSecret) = await RegisterConfidentialClientAsync(httpClient);
		var refreshToken = await GetConfidentialRefreshTokenAsync(
			httpClient,
			oauthClientId,
			clientSecret);

		// Act
		var response = await RevokeAsync(
			httpClient,
			[
				new("token", refreshToken),
				new("client_id", oauthClientId),
				new("client_secret", clientSecret),
			],
			ClientSecretBasicHeader.Create(oauthClientId, clientSecret));

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var body = await ReadErrorBodyAsync(response);
		body.Should().BeEquivalentTo(new Dictionary<string, string>
		{
			["error"] = "invalid_request",
		});
	}

	[Fact]
	public async Task RevokeToken_WhenRacingRotationIsReleasedFirst_BothReturn200()
	{
		// Arrange
		const string revocation = "revocation";
		const string rotation = "rotation";
		var raceGate = new RaceGate();
		await using var raceHost = RaceGateHost.Create(factory, raceGate);
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await RaceGateHost.CreateAuthenticatedClientAsync(
			raceHost,
			$"rvracerot-{suffix}",
			TestCancellationToken);

		var (oauthClientId, refreshToken) = await GetRefreshTokenAsync(httpClient);

		// Act
		var revocationPending = SendGatedRevocationAsync(
			httpClient,
			oauthClientId,
			refreshToken,
			revocation);
		await raceGate.WaitForArrivalAsync(revocation, TestCancellationToken);
		var rotationPending = SendGatedRotationAsync(
			httpClient,
			oauthClientId,
			refreshToken,
			rotation);
		await raceGate.WaitForArrivalAsync(rotation, TestCancellationToken);

		var rotationResponse = await raceGate.ReleaseAsync(rotation, rotationPending, TestCancellationToken);
		var revocationResponse = await raceGate.ReleaseAsync(revocation, revocationPending, TestCancellationToken);

		// Assert
		rotationResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		revocationResponse.StatusCode.Should().Be(HttpStatusCode.OK);
	}

	[Fact]
	public async Task RevokeToken_WhenRacingRotationIsReleasedSecond_RevokeReturns200AndRotationReturns400InvalidGrant()
	{
		// Arrange
		const string revocation = "revocation";
		const string rotation = "rotation";
		var raceGate = new RaceGate();
		await using var raceHost = RaceGateHost.Create(factory, raceGate);
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await RaceGateHost.CreateAuthenticatedClientAsync(
			raceHost,
			$"rvracerev-{suffix}",
			TestCancellationToken);

		var (oauthClientId, refreshToken) = await GetRefreshTokenAsync(httpClient);

		// Act
		var revocationPending = SendGatedRevocationAsync(
			httpClient,
			oauthClientId,
			refreshToken,
			revocation);
		await raceGate.WaitForArrivalAsync(revocation, TestCancellationToken);
		var rotationPending = SendGatedRotationAsync(
			httpClient,
			oauthClientId,
			refreshToken,
			rotation);
		await raceGate.WaitForArrivalAsync(rotation, TestCancellationToken);

		var revocationResponse = await raceGate.ReleaseAsync(revocation, revocationPending, TestCancellationToken);
		var rotationResponse = await raceGate.ReleaseAsync(rotation, rotationPending, TestCancellationToken);

		// Assert
		revocationResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		rotationResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var rotationBody = await ReadErrorBodyAsync(rotationResponse);
		rotationBody.Should().BeEquivalentTo(new Dictionary<string, string>
		{
			["error"] = "invalid_grant",
			["error_description"] = "Refresh token has already been used.",
		});
	}

	private Task<HttpResponseMessage> SendGatedRevocationAsync(
		HttpClient httpClient,
		string oauthClientId,
		string refreshToken,
		string participant)
	{
		var request = RaceGate.CreateRequest(
			HttpMethod.Post,
			"/connect/revoke",
			new FormUrlEncodedContent(
			[
				new("token", refreshToken),
				new("client_id", oauthClientId),
			]),
			participant);

		return httpClient.SendAsync(request, TestCancellationToken);
	}

	private Task<HttpResponseMessage> SendGatedRotationAsync(
		HttpClient httpClient,
		string oauthClientId,
		string refreshToken,
		string participant)
	{
		var request = RaceGate.CreateRequest(
			HttpMethod.Post,
			"/connect/token",
			new FormUrlEncodedContent(
			[
				new("grant_type", "refresh_token"),
				new("client_id", oauthClientId),
				new("refresh_token", refreshToken),
			]),
			participant);

		return httpClient.SendAsync(request, TestCancellationToken);
	}

	private async Task<Dictionary<string, string>> ReadErrorBodyAsync(HttpResponseMessage response)
	{
		var json = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);

		return json.EnumerateObject()
			.ToDictionary(
				member =>
					member.Name,
				member =>
					member.Value.ToString());
	}

	private async Task<(string OAuthClientId, string RefreshToken)> GetRefreshTokenAsync(
		HttpClient httpClient)
	{
		var oauthClientId = await RegisterClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId);
		var json = await ExchangeCodeAsync(httpClient, oauthClientId, code);

		return (oauthClientId, json.GetProperty("refresh_token").GetString()!);
	}

	private async Task<string> GetConfidentialRefreshTokenAsync(
		HttpClient httpClient,
		string oauthClientId,
		string clientSecret)
	{
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId);
		var json = await ExchangeCodeAsync(
			httpClient,
			oauthClientId,
			code,
			clientSecret);

		return json.GetProperty("refresh_token").GetString()!;
	}

	private async Task<string> RegisterClientAsync(HttpClient httpClient)
	{
		var response = await httpClient.PostAsJsonAsync(
			"/api/clients",
			new
			{
				clientName = "Test Client",
				clientType = "Public",
				redirectUris = new[] { TestRedirectUri },
				allowedScopes = new[] { "openid", "offline_access" }
			},
			TestCancellationToken);

		var body = await response.Content.ReadFromJsonAsync<RegisterClientResponse>(TestCancellationToken);

		return body!.OAuthClientId;
	}

	private async Task<(string OAuthClientId, string ClientSecret)> RegisterConfidentialClientAsync(
		HttpClient httpClient)
	{
		var response = await httpClient.PostAsJsonAsync(
			"/api/clients",
			new
			{
				clientName = "Confidential Test Client",
				clientType = "Confidential",
				redirectUris = new[] { TestRedirectUri },
				allowedScopes = new[] { "openid", "offline_access" }
			},
			TestCancellationToken);

		var body = await response.Content.ReadFromJsonAsync<RegisterClientResponse>(TestCancellationToken);

		return (body!.OAuthClientId, body.ClientSecret!);
	}

	private async Task<string> GrantConsentAndGetCodeAsync(HttpClient httpClient, string oauthClientId)
	{
		var codeChallenge = Base64Url.EncodeToString(
			SHA256.HashData(Encoding.UTF8.GetBytes(CodeVerifier)));

		var formData = new FormUrlEncodedContent(
		[
			new("client_id", oauthClientId),
			new("redirect_uri", TestRedirectUri),
			new("state", "state123"),
			new("code_challenge", codeChallenge),
			new("code_challenge_method", "S256"),
			new("scope", "openid"),
			new("scope", "offline_access"),
			await IntegrationTestFactory.GetConsentAntiforgeryFieldAsync(
				httpClient,
				TestCancellationToken),
		]);

		var response = await httpClient.PostAsync("/connect/consent", formData, TestCancellationToken);

		var location = response.Headers.Location!.ToString();

		return location.Split("code=")[1].Split('&')[0];
	}

	private async Task<JsonElement> ExchangeCodeAsync(
		HttpClient httpClient,
		string oauthClientId,
		string code,
		string? clientSecret = null)
	{
		var formFields = new List<KeyValuePair<string, string>>
		{
			new("grant_type", "authorization_code"),
			new("code", code),
			new("client_id", oauthClientId),
			new("redirect_uri", TestRedirectUri),
			new("code_verifier", CodeVerifier),
		};

		if (clientSecret is not null)
		{
			formFields.Add(new("client_secret", clientSecret));
		}

		var response = await httpClient.PostAsync(
			"/connect/token",
			new FormUrlEncodedContent(formFields),
			TestCancellationToken);

		return await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
	}

	private async Task<HttpResponseMessage> RotateRawAsync(
		HttpClient httpClient,
		string oauthClientId,
		string refreshToken,
		string? clientSecret = null)
	{
		var formFields = new List<KeyValuePair<string, string>>
		{
			new("grant_type", "refresh_token"),
			new("client_id", oauthClientId),
			new("refresh_token", refreshToken),
		};

		if (clientSecret is not null)
		{
			formFields.Add(new("client_secret", clientSecret));
		}

		return await httpClient.PostAsync(
			"/connect/token",
			new FormUrlEncodedContent(formFields),
			TestCancellationToken);
	}

	private async Task<HttpResponseMessage> RevokeAsync(
		HttpClient httpClient,
		List<KeyValuePair<string, string>> formFields,
		string? authorizationHeader = null)
	{
		using var request = new HttpRequestMessage(HttpMethod.Post, "/connect/revoke")
		{
			Content = new FormUrlEncodedContent(formFields),
		};

		if (authorizationHeader is not null)
		{
			request.Headers.TryAddWithoutValidation("Authorization", authorizationHeader);
		}

		return await httpClient.SendAsync(request, TestCancellationToken);
	}
}
