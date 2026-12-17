using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DMAuth.Application.Features.Clients.Register;
using DMAuth.Infrastructure.Persistence;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;

namespace DMAuth.Tests.Integration.Auth;

/// <summary>
///		Integration tests for POST /connect/token with grant_type=authorization_code.
/// </summary>
public class ExchangeTokenTests(IntegrationTestFactory factory)
	: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	private const string TestRedirectUri = "https://example.com/callback";
	private static readonly string CodeVerifier = new('v', 43);

	[Fact]
	public async Task ExchangeToken_WithMissingGrantType_Returns400BadRequest()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"etnogt-{suffix}@example.com",
			$"etnogt-{suffix}",
			cancellationToken: TestCancellationToken);

		var formData = new FormUrlEncodedContent(
		[
			new("code", "some_code"),
			new("client_id", "dmauth_some_client"),
			new("redirect_uri", TestRedirectUri),
			new("code_verifier", CodeVerifier),
		]);

		var response = await httpClient.PostAsync("/connect/token", formData, TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var body = await ReadErrorBodyAsync(response);
		body.Should().BeEquivalentTo(new Dictionary<string, string>
		{
			["error"] = "invalid_request",
		});
	}

	[Fact]
	public async Task ExchangeToken_WithUnsupportedGrantType_Returns400UnsupportedGrantType()
	{
		// Arrange
		var httpClient = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false
		});

		var formData = new FormUrlEncodedContent(
		[
			new("grant_type", "password"),
			new("client_id", "dmauth_some_client"),
			new("username", "someone@example.com"),
			new("password", "Secure1!"),
		]);

		// Act
		var response = await httpClient.PostAsync("/connect/token", formData, TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var body = await ReadErrorBodyAsync(response);
		body.Should().BeEquivalentTo(new Dictionary<string, string>
		{
			["error"] = "unsupported_grant_type",
		});
	}

	[Fact]
	public async Task ExchangeToken_WithMissingClientId_Returns400BadRequest()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"etnocid-{suffix}@example.com",
			$"etnocid-{suffix}",
			cancellationToken: TestCancellationToken);

		var formData = new FormUrlEncodedContent(
		[
			new("grant_type", "authorization_code"),
			new("code", "some_code"),
			new("redirect_uri", TestRedirectUri),
			new("code_verifier", CodeVerifier),
		]);

		var response = await httpClient.PostAsync("/connect/token", formData, TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
	}

	[Fact]
	public async Task ExchangeToken_WithInvalidClientIdPrefix_Returns400BadRequest()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"etbadpfx-{suffix}@example.com",
			$"etbadpfx-{suffix}",
			cancellationToken: TestCancellationToken);

		var formData = new FormUrlEncodedContent(
		[
			new("grant_type", "authorization_code"),
			new("code", "some_code"),
			new("client_id", "bad_prefix_client"),
			new("redirect_uri", TestRedirectUri),
			new("code_verifier", CodeVerifier),
		]);

		var response = await httpClient.PostAsync("/connect/token", formData, TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
	}

	[Fact]
	public async Task ExchangeToken_WhenClientNotFound_Returns401InvalidClient()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"etnoent-{suffix}@example.com",
			$"etnoent-{suffix}",
			cancellationToken: TestCancellationToken);

		var formData = new FormUrlEncodedContent(
		[
			new("grant_type", "authorization_code"),
			new("code", "some_code"),
			new("client_id", "dmauth_nonexistent_client"),
			new("redirect_uri", TestRedirectUri),
			new("code_verifier", CodeVerifier),
		]);

		var response = await httpClient.PostAsync("/connect/token", formData, TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
		var body = await ReadErrorBodyAsync(response);
		body.Should().BeEquivalentTo(new Dictionary<string, string>
		{
			["error"] = "invalid_client",
		});
	}

	[Fact]
	public async Task ExchangeToken_WhenCodeNotFound_Returns400BadRequest()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"etbadcode-{suffix}@example.com",
			$"etbadcode-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, _) = await RegisterClientAsync(httpClient);

		var formData = new FormUrlEncodedContent(
		[
			new("grant_type", "authorization_code"),
			new("code", "nonexistent_code"),
			new("client_id", oauthClientId),
			new("redirect_uri", TestRedirectUri),
			new("code_verifier", CodeVerifier),
		]);

		var response = await httpClient.PostAsync("/connect/token", formData, TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var body = await ReadErrorBodyAsync(response);
		body.Should().BeEquivalentTo(new Dictionary<string, string>
		{
			["error"] = "invalid_grant",
			["error_description"] = "Authorization code is invalid.",
		});
	}

	[Fact]
	public async Task ExchangeToken_WithValidRequest_Returns200Ok()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"etvalid-{suffix}@example.com",
			$"etvalid-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, _) = await RegisterClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId, ["openid"]);

		var response = await ExchangeCodeRawAsync(httpClient, oauthClientId, code);

		response.StatusCode.Should().Be(HttpStatusCode.OK);
	}

	[Fact]
	public async Task ExchangeToken_WhenConsentDeletedAfterCodeIssued_Returns400InvalidGrant()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"etnoconsent-{suffix}@example.com",
			$"etnoconsent-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, _) = await RegisterClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId, ["openid"]);

		using (var deleteScope = factory.Services.CreateScope())
		{
			var dbContext = deleteScope.ServiceProvider.GetRequiredService<DmAuthDbContext>();
			var registeredClient = await dbContext.Clients
				.SingleAsync(
					client =>
						client.ClientId == oauthClientId,
					TestCancellationToken);
			var consents = await dbContext.Consents
				.Where(consent =>
					consent.ClientId == registeredClient.Id)
				.ToListAsync(TestCancellationToken);
			consents.Should().ContainSingle();
			dbContext.Consents.RemoveRange(consents);
			await dbContext.SaveChangesAsync(TestCancellationToken);
		}

		// Act
		var response = await ExchangeCodeRawAsync(httpClient, oauthClientId, code);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var body = await ReadErrorBodyAsync(response);
		body.Should().BeEquivalentTo(new Dictionary<string, string>
		{
			["error"] = "invalid_grant",
			["error_description"] = "The user's consent for this client no longer covers this authorization code.",
		});
	}

	[Fact]
	public async Task ExchangeToken_WithValidRequest_ReturnsAccessToken()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"etaccess-{suffix}@example.com",
			$"etaccess-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, _) = await RegisterClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId, ["openid"]);

		var json = await ExchangeCodeAsync(httpClient, oauthClientId, code);

		json.GetProperty("access_token").GetString().Should().NotBeNullOrEmpty();
	}

	[Fact]
	public async Task ExchangeToken_WhenOpenIdScopeGranted_ReturnsIdToken()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"etidtok-{suffix}@example.com",
			$"etidtok-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, _) = await RegisterClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId, ["openid"]);

		var json = await ExchangeCodeAsync(httpClient, oauthClientId, code);

		json.GetProperty("id_token").GetString().Should().NotBeNullOrEmpty();
	}

	[Fact]
	public async Task ExchangeToken_WhenOfflineAccessScopeGranted_ReturnsRefreshToken()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"etrefresh-{suffix}@example.com",
			$"etrefresh-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, _) = await RegisterClientAsync(httpClient, ["openid", "offline_access"]);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId, ["openid", "offline_access"]);

		var json = await ExchangeCodeAsync(httpClient, oauthClientId, code);

		json.GetProperty("refresh_token").GetString().Should().NotBeNullOrEmpty();
	}

	[Fact]
	public async Task ExchangeToken_WhenOfflineAccessScopeNotGranted_DoesNotReturnRefreshToken()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"etnort-{suffix}@example.com",
			$"etnort-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, _) = await RegisterClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId, ["openid"]);

		var json = await ExchangeCodeAsync(httpClient, oauthClientId, code);

		json.TryGetProperty("refresh_token", out var refreshToken);
		refreshToken.ValueKind.Should().BeOneOf(JsonValueKind.Null, JsonValueKind.Undefined);
	}

	[Fact]
	public async Task ExchangeToken_WhenConfidentialClientSendsCorrectSecret_Returns200WithAccessToken()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"etconfok-{suffix}@example.com",
			$"etconfok-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, clientSecret) = await RegisterConfidentialClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId, ["openid"]);

		// Act
		var response = await ExchangeCodeRawAsync(
			httpClient,
			oauthClientId,
			code,
			clientSecret);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		var json = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		json.GetProperty("access_token").GetString().Should().NotBeNullOrEmpty();
	}

	[Fact]
	public async Task ExchangeToken_WhenConfidentialClientOmitsSecret_Returns401Unauthorized()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"etconfnosec-{suffix}@example.com",
			$"etconfnosec-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, _) = await RegisterConfidentialClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId, ["openid"]);

		// Act
		var response = await ExchangeCodeRawAsync(httpClient, oauthClientId, code);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
	}

	[Fact]
	public async Task ExchangeToken_WithValidRequest_ReturnsNoStoreCacheHeaders()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"etnostore-{suffix}@example.com",
			$"etnostore-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, _) = await RegisterClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId, ["openid"]);

		// Act
		var response = await ExchangeCodeRawAsync(httpClient, oauthClientId, code);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		response.Headers.CacheControl.Should().NotBeNull();
		response.Headers.CacheControl!.NoStore.Should().BeTrue();
		response.Headers.Pragma.Select(pragma =>
				pragma.Name)
			.Should()
			.Contain("no-cache");
	}

	[Fact]
	public async Task ExchangeToken_WhenCodeNotFound_ReturnsNoStoreCacheHeaders()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"etnostorebad-{suffix}@example.com",
			$"etnostorebad-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, _) = await RegisterClientAsync(httpClient);

		// Act
		var response = await ExchangeCodeRawAsync(httpClient, oauthClientId, "nonexistent_code");

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		response.Headers.CacheControl.Should().NotBeNull();
		response.Headers.CacheControl!.NoStore.Should().BeTrue();
		response.Headers.Pragma.Select(pragma =>
				pragma.Name)
			.Should()
			.Contain("no-cache");
	}

	[Fact]
	public async Task ExchangeToken_WithEmptyForm_Returns400WithNoStoreCacheHeaders()
	{
		// Arrange
		var httpClient = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false
		});

		var formData = new FormUrlEncodedContent([]);

		// Act
		var response = await httpClient.PostAsync("/connect/token", formData, TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		response.Headers.CacheControl.Should().NotBeNull();
		response.Headers.CacheControl!.NoStore.Should().BeTrue();
		response.Headers.Pragma.Select(pragma =>
				pragma.Name)
			.Should()
			.Contain("no-cache");
	}

	[Fact]
	public async Task ExchangeToken_WithShortCodeVerifier_Returns400InvalidRequestWithDescription()
	{
		// Arrange
		var httpClient = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false
		});

		var formData = BuildShortCodeVerifierForm();

		// Act
		var response = await httpClient.PostAsync("/connect/token", formData, TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var body = await ReadErrorBodyAsync(response);
		body.Should().BeEquivalentTo(new Dictionary<string, string>
		{
			["error"] = "invalid_request",
			["error_description"] = "Code verifier must be between 43 and 128 characters.",
		});
	}

	[Fact]
	public async Task ExchangeToken_WithShortCodeVerifier_Returns400WithNoStoreCacheHeader()
	{
		// Arrange
		var httpClient = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false
		});

		var formData = BuildShortCodeVerifierForm();

		// Act
		var response = await httpClient.PostAsync("/connect/token", formData, TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		response.Headers.CacheControl.Should().NotBeNull();
		response.Headers.CacheControl!.NoStore.Should().BeTrue();
	}

	[Fact]
	public async Task ExchangeToken_WhenConfidentialClientSendsBasicCredentials_Returns200WithAccessToken()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"etbasicok-{suffix}@example.com",
			$"etbasicok-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, clientSecret) = await RegisterConfidentialClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId, ["openid"]);

		// Act
		var response = await PostTokenAsync(
			httpClient,
			BuildCodeExchangeFields(code),
			ClientSecretBasicHeader.Create(oauthClientId, clientSecret));

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		var json = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		json.GetProperty("access_token").GetString().Should().NotBeNullOrEmpty();
	}

	[Fact]
	public async Task ExchangeToken_WhenBasicSecretIsWrong_Returns401WithBasicChallenge()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"etbasicbad-{suffix}@example.com",
			$"etbasicbad-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, _) = await RegisterConfidentialClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId, ["openid"]);

		// Act
		var response = await PostTokenAsync(
			httpClient,
			BuildCodeExchangeFields(code),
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
	public async Task ExchangeToken_WhenCredentialsSentInHeaderAndForm_Returns400InvalidRequest()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"etbasicboth-{suffix}@example.com",
			$"etbasicboth-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, clientSecret) = await RegisterConfidentialClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId, ["openid"]);
		var formFields = BuildCodeExchangeFields(code);
		formFields.Add(new("client_id", oauthClientId));
		formFields.Add(new("client_secret", clientSecret));

		// Act
		var response = await PostTokenAsync(
			httpClient,
			formFields,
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
	public async Task ExchangeToken_WhenBasicCredentialsArePercentEncoded_Returns200WithAccessToken()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"etbasicpct-{suffix}@example.com",
			$"etbasicpct-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, clientSecret) = await RegisterConfidentialClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId, ["openid"]);
		var encodedClientId = oauthClientId.Replace("_", "%5F");
		var encodedClientSecret = string.Concat(Encoding.UTF8.GetBytes(clientSecret)
			.Select(secretByte =>
				$"%{secretByte:X2}"));

		// Act
		var response = await PostTokenAsync(
			httpClient,
			BuildCodeExchangeFields(code),
			ClientSecretBasicHeader.FromEncodedCredentials(encodedClientId, encodedClientSecret));

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		var json = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		json.GetProperty("access_token").GetString().Should().NotBeNullOrEmpty();
	}

	[Fact]
	public async Task ExchangeToken_WhenBasicHeaderIsMalformed_Returns401WithBasicChallenge()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"etbasicmal-{suffix}@example.com",
			$"etbasicmal-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, _) = await RegisterClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId, ["openid"]);
		var formFields = BuildCodeExchangeFields(code);
		formFields.Add(new("client_id", oauthClientId));

		// Act
		var response = await PostTokenAsync(
			httpClient,
			formFields,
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
	public async Task ExchangeToken_WhenRacingExchangesPresentSameCode_LoserReturns400AndRevokesWinnersFamily()
	{
		// Arrange
		const string winner = "first-exchange";
		const string loser = "second-exchange";
		var raceGate = new RaceGate();
		await using var raceHost = RaceGateHost.Create(factory, raceGate);
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await RaceGateHost.CreateAuthenticatedClientAsync(
			raceHost,
			$"etrace-{suffix}",
			TestCancellationToken);

		var (oauthClientId, _) = await RegisterClientAsync(httpClient, ["openid", "offline_access"]);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId, ["openid", "offline_access"]);

		// Act
		var winnerPending = SendGatedExchangeAsync(
			httpClient,
			oauthClientId,
			code,
			winner);
		await raceGate.WaitForArrivalAsync(winner, TestCancellationToken);
		var loserPending = SendGatedExchangeAsync(
			httpClient,
			oauthClientId,
			code,
			loser);
		await raceGate.WaitForArrivalAsync(loser, TestCancellationToken);

		var winnerResponse = await raceGate.ReleaseAsync(winner, winnerPending, TestCancellationToken);
		var loserResponse = await raceGate.ReleaseAsync(loser, loserPending, TestCancellationToken);

		// Assert
		winnerResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		var winnerJson = await winnerResponse.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		winnerJson.GetProperty("access_token").GetString().Should().NotBeNullOrEmpty();

		loserResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var loserBody = await ReadErrorBodyAsync(loserResponse);
		loserBody.Should().BeEquivalentTo(new Dictionary<string, string>
		{
			["error"] = "invalid_grant",
			["error_description"] = "Authorization code has already been used.",
		});

		var familyResponse = await RotateRawAsync(
			httpClient,
			oauthClientId,
			winnerJson.GetProperty("refresh_token").GetString()!);
		familyResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var familyBody = await ReadErrorBodyAsync(familyResponse);
		familyBody.Should().ContainKey("error").WhoseValue.Should().Be("invalid_grant");
	}

	private Task<HttpResponseMessage> SendGatedExchangeAsync(
		HttpClient httpClient,
		string oauthClientId,
		string code,
		string participant)
	{
		var formFields = BuildCodeExchangeFields(code);
		formFields.Add(new("client_id", oauthClientId));

		var request = RaceGate.CreateRequest(
			HttpMethod.Post,
			"/connect/token",
			new FormUrlEncodedContent(formFields),
			participant);

		return httpClient.SendAsync(request, TestCancellationToken);
	}

	private async Task<HttpResponseMessage> RotateRawAsync(
		HttpClient httpClient,
		string oauthClientId,
		string refreshToken)
	{
		var formData = new FormUrlEncodedContent(
		[
			new("grant_type", "refresh_token"),
			new("client_id", oauthClientId),
			new("refresh_token", refreshToken),
		]);

		return await httpClient.PostAsync("/connect/token", formData, TestCancellationToken);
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

	private static FormUrlEncodedContent BuildShortCodeVerifierForm() =>
		new(
		[
			new("grant_type", "authorization_code"),
			new("code", "some_code"),
			new("client_id", "dmauth_some_client"),
			new("redirect_uri", TestRedirectUri),
			new("code_verifier", new string('v', 42)),
		]);

	private static List<KeyValuePair<string, string>> BuildCodeExchangeFields(string code) =>
		[
			new("grant_type", "authorization_code"),
			new("code", code),
			new("redirect_uri", TestRedirectUri),
			new("code_verifier", CodeVerifier),
		];

	private async Task<HttpResponseMessage> PostTokenAsync(
		HttpClient httpClient,
		List<KeyValuePair<string, string>> formFields,
		string authorizationHeader)
	{
		using var request = new HttpRequestMessage(HttpMethod.Post, "/connect/token")
		{
			Content = new FormUrlEncodedContent(formFields),
		};
		request.Headers.TryAddWithoutValidation("Authorization", authorizationHeader);

		return await httpClient.SendAsync(request, TestCancellationToken);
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
				allowedScopes = new[] { "openid" }
			},
			TestCancellationToken);

		var body = await response.Content.ReadFromJsonAsync<RegisterClientResponse>(TestCancellationToken);

		return (body!.OAuthClientId, body.ClientSecret!);
	}

	private async Task<(string OAuthClientId, string RedirectUri)> RegisterClientAsync(
		HttpClient httpClient,
		string[]? allowedScopes = null)
	{
		allowedScopes ??= ["openid"];
		var response = await httpClient.PostAsJsonAsync(
			"/api/clients",
			new
			{
				clientName = "Test Client",
				clientType = "Public",
				redirectUris = new[] { TestRedirectUri },
				allowedScopes
			},
			TestCancellationToken);

		var body = await response.Content.ReadFromJsonAsync<RegisterClientResponse>(TestCancellationToken);

		return (body!.OAuthClientId, TestRedirectUri);
	}

	private async Task<string> GrantConsentAndGetCodeAsync(
		HttpClient httpClient,
		string oauthClientId,
		string[] scopes)
	{
		var codeChallenge = ComputeCodeChallenge();

		var formFields = new List<KeyValuePair<string, string>>
		{
			new("client_id", oauthClientId),
			new("redirect_uri", TestRedirectUri),
			new("state", "state123"),
			new("code_challenge", codeChallenge),
			new("code_challenge_method", "S256"),
		};

		foreach (var scope in scopes)
		{
			formFields.Add(new("scope", scope));
		}

		formFields.Add(await IntegrationTestFactory.GetConsentAntiforgeryFieldAsync(
			httpClient,
			TestCancellationToken));

		var response = await httpClient.PostAsync(
			"/connect/consent",
			new FormUrlEncodedContent(formFields),
			TestCancellationToken);

		var location = response.Headers.Location!.ToString();

		return location.Split("code=")[1].Split('&')[0];
	}

	private async Task<HttpResponseMessage> ExchangeCodeRawAsync(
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

		return await httpClient.PostAsync(
			"/connect/token",
			new FormUrlEncodedContent(formFields),
			TestCancellationToken);
	}

	private async Task<JsonElement> ExchangeCodeAsync(
		HttpClient httpClient,
		string oauthClientId,
		string code)
	{
		var response = await ExchangeCodeRawAsync(httpClient, oauthClientId, code);

		return await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
	}

	private static string ComputeCodeChallenge() =>
		Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(CodeVerifier)));
}
