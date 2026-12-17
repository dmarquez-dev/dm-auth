using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DMAuth.Application.Features.Clients.Register;
using DMAuth.Infrastructure.Persistence;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;

namespace DMAuth.Tests.Integration.Auth;

/// <summary>
///		Integration tests for POST /connect/token with grant_type=refresh_token.
/// </summary>
public class RotateTokenTests(IntegrationTestFactory factory)
	: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	private const string TestRedirectUri = "https://example.com/callback";
	private static readonly string CodeVerifier = new('v', 43);

	[Fact]
	public async Task RotateToken_WithMissingClientId_Returns400BadRequest()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rotnocid-{suffix}@example.com",
			$"rotnocid-{suffix}",
			cancellationToken: TestCancellationToken);

		var formData = new FormUrlEncodedContent(
		[
			new("grant_type", "refresh_token"),
			new("refresh_token", "some_refresh_token"),
		]);

		// Act
		var response = await httpClient.PostAsync("/connect/token", formData, TestCancellationToken);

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
	public async Task RotateToken_WithInvalidClientIdPrefix_Returns400BadRequest()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rotbadpfx-{suffix}@example.com",
			$"rotbadpfx-{suffix}",
			cancellationToken: TestCancellationToken);

		var formData = new FormUrlEncodedContent(
		[
			new("grant_type", "refresh_token"),
			new("client_id", "bad_prefix_client"),
			new("refresh_token", "some_refresh_token"),
		]);

		var response = await httpClient.PostAsync("/connect/token", formData, TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
	}

	[Fact]
	public async Task RotateToken_WhenTokenNotFound_Returns400InvalidGrant()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rotnoent-{suffix}@example.com",
			$"rotnoent-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, _) = await RegisterClientAsync(httpClient);

		var formData = new FormUrlEncodedContent(
		[
			new("grant_type", "refresh_token"),
			new("client_id", oauthClientId),
			new("refresh_token", "nonexistent_refresh_token"),
		]);

		var response = await httpClient.PostAsync("/connect/token", formData, TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var body = await ReadErrorBodyAsync(response);
		body.Should().ContainKey("error").WhoseValue.Should().Be("invalid_grant");
	}

	[Fact]
	public async Task RotateToken_WhenTokenNotFound_ReturnsNoStoreCacheHeaders()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rotnostore-{suffix}@example.com",
			$"rotnostore-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, _) = await RegisterClientAsync(httpClient);

		var formData = new FormUrlEncodedContent(
		[
			new("grant_type", "refresh_token"),
			new("client_id", oauthClientId),
			new("refresh_token", "nonexistent_refresh_token"),
		]);

		// Act
		var response = await httpClient.PostAsync("/connect/token", formData, TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var body = await ReadErrorBodyAsync(response);
		body.Should().ContainKey("error").WhoseValue.Should().Be("invalid_grant");
		response.Headers.CacheControl.Should().NotBeNull();
		response.Headers.CacheControl!.NoStore.Should().BeTrue();
		response.Headers.Pragma.Select(pragma =>
				pragma.Name)
			.Should()
			.Contain("no-cache");
	}

	[Fact]
	public async Task RotateToken_WithValidRequest_Returns200Ok()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rotvalid-{suffix}@example.com",
			$"rotvalid-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, refreshToken) = await GetInitialTokensAsync(httpClient);

		var response = await RotateTokenRawAsync(httpClient, oauthClientId, refreshToken);

		response.StatusCode.Should().Be(HttpStatusCode.OK);
	}

	[Fact]
	public async Task RotateToken_WithValidRequest_ReturnsNewAccessToken()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rotaccess-{suffix}@example.com",
			$"rotaccess-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, refreshToken) = await GetInitialTokensAsync(httpClient);

		var json = await RotateTokenAsync(httpClient, oauthClientId, refreshToken);

		json.GetProperty("access_token").GetString().Should().NotBeNullOrEmpty();
	}

	[Fact]
	public async Task RotateToken_WithValidRequest_ReturnsNewRefreshToken()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rotrt-{suffix}@example.com",
			$"rotrt-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, refreshToken) = await GetInitialTokensAsync(httpClient);

		var json = await RotateTokenAsync(httpClient, oauthClientId, refreshToken);

		json.GetProperty("refresh_token").GetString().Should().NotBeNullOrEmpty();
	}

	[Fact]
	public async Task RotateToken_WhenConsentDeletedAfterTokenIssued_Returns400InvalidGrant()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rotnoconsent-{suffix}@example.com",
			$"rotnoconsent-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, refreshToken) = await GetInitialTokensAsync(httpClient);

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
		var response = await RotateTokenRawAsync(httpClient, oauthClientId, refreshToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var body = await ReadErrorBodyAsync(response);
		body.Should().BeEquivalentTo(new Dictionary<string, string>
		{
			["error"] = "invalid_grant",
			["error_description"] = "The user's consent for this client no longer covers this refresh token.",
		});
	}

	[Fact]
	public async Task RotateToken_WhenPresentingRotatedToken_Returns400InvalidGrant()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rotreuse-{suffix}@example.com",
			$"rotreuse-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, originalRefreshToken) = await GetInitialTokensAsync(httpClient);

		// Rotate once — this revokes the original token
		await RotateTokenAsync(httpClient, oauthClientId, originalRefreshToken);

		// Present the original (now revoked) token again — should be rejected as reuse
		var response = await RotateTokenRawAsync(httpClient, oauthClientId, originalRefreshToken);

		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var body = await ReadErrorBodyAsync(response);
		body.Should().ContainKey("error").WhoseValue.Should().Be("invalid_grant");
	}

	[Fact]
	public async Task RotateToken_WhenConfidentialClientSendsWrongSecret_Returns401Unauthorized()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rotconfbad-{suffix}@example.com",
			$"rotconfbad-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, clientSecret) = await RegisterConfidentialClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId);
		var exchangeJson = await ExchangeCodeAsync(
			httpClient,
			oauthClientId,
			code,
			clientSecret);
		var refreshToken = exchangeJson.GetProperty("refresh_token").GetString()!;

		// Act
		var response = await RotateTokenRawAsync(
			httpClient,
			oauthClientId,
			refreshToken,
			"wrong_client_secret");

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
	}

	[Fact]
	public async Task RotateToken_WhenConfidentialClientSendsCorrectSecret_Returns200Ok()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rotconfok-{suffix}@example.com",
			$"rotconfok-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, clientSecret) = await RegisterConfidentialClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId);
		var exchangeJson = await ExchangeCodeAsync(
			httpClient,
			oauthClientId,
			code,
			clientSecret);
		var refreshToken = exchangeJson.GetProperty("refresh_token").GetString()!;

		// Act
		var response = await RotateTokenRawAsync(
			httpClient,
			oauthClientId,
			refreshToken,
			clientSecret);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
	}

	[Fact]
	public async Task RotateToken_WhenConfidentialClientSendsBasicCredentials_Returns200Ok()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"rotbasicok-{suffix}@example.com",
			$"rotbasicok-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, clientSecret) = await RegisterConfidentialClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId);
		var exchangeJson = await ExchangeCodeAsync(
			httpClient,
			oauthClientId,
			code,
			clientSecret);
		var refreshToken = exchangeJson.GetProperty("refresh_token").GetString()!;

		using var request = new HttpRequestMessage(HttpMethod.Post, "/connect/token")
		{
			Content = new FormUrlEncodedContent(
			[
				new("grant_type", "refresh_token"),
				new("refresh_token", refreshToken),
			]),
		};
		request.Headers.TryAddWithoutValidation(
			"Authorization",
			ClientSecretBasicHeader.Create(oauthClientId, clientSecret));

		// Act
		var response = await httpClient.SendAsync(request, TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		var json = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		json.GetProperty("refresh_token").GetString().Should().NotBeNullOrEmpty();
	}

	[Fact]
	public async Task RotateToken_WhenRacingRotationsPresentSameToken_LoserReturns400AndRevokesWinnersFamily()
	{
		// Arrange
		const string winner = "first-rotation";
		const string loser = "second-rotation";
		var raceGate = new RaceGate();
		await using var raceHost = RaceGateHost.Create(factory, raceGate);
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await RaceGateHost.CreateAuthenticatedClientAsync(
			raceHost,
			$"rotrace-{suffix}",
			TestCancellationToken);

		var (oauthClientId, refreshToken) = await GetInitialTokensAsync(httpClient);

		// Act
		var winnerPending = SendGatedRotationAsync(
			httpClient,
			oauthClientId,
			refreshToken,
			winner);
		await raceGate.WaitForArrivalAsync(winner, TestCancellationToken);
		var loserPending = SendGatedRotationAsync(
			httpClient,
			oauthClientId,
			refreshToken,
			loser);
		await raceGate.WaitForArrivalAsync(loser, TestCancellationToken);

		var winnerResponse = await raceGate.ReleaseAsync(winner, winnerPending, TestCancellationToken);
		var loserResponse = await raceGate.ReleaseAsync(loser, loserPending, TestCancellationToken);

		// Assert
		winnerResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		var winnerJson = await winnerResponse.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		var winnerRefreshToken = winnerJson.GetProperty("refresh_token").GetString();
		winnerRefreshToken.Should().NotBeNullOrEmpty();

		loserResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var loserBody = await ReadErrorBodyAsync(loserResponse);
		loserBody.Should().BeEquivalentTo(new Dictionary<string, string>
		{
			["error"] = "invalid_grant",
			["error_description"] = "Refresh token has already been used.",
		});

		var familyResponse = await RotateTokenRawAsync(httpClient, oauthClientId, winnerRefreshToken!);
		familyResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var familyBody = await ReadErrorBodyAsync(familyResponse);
		familyBody.Should().ContainKey("error").WhoseValue.Should().Be("invalid_grant");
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

	private async Task<(string OAuthClientId, string RefreshToken)> GetInitialTokensAsync(
		HttpClient httpClient)
	{
		var (oauthClientId, _) = await RegisterClientAsync(httpClient);
		var code = await GrantConsentAndGetCodeAsync(httpClient, oauthClientId);
		var json = await ExchangeCodeAsync(httpClient, oauthClientId, code);
		var refreshToken = json.GetProperty("refresh_token").GetString()!;

		return (oauthClientId, refreshToken);
	}

	private async Task<(string OAuthClientId, string RedirectUri)> RegisterClientAsync(
		HttpClient httpClient)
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

		return (body!.OAuthClientId, TestRedirectUri);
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

	private async Task<HttpResponseMessage> RotateTokenRawAsync(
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

	private async Task<JsonElement> RotateTokenAsync(
		HttpClient httpClient,
		string oauthClientId,
		string refreshToken)
	{
		var response = await RotateTokenRawAsync(httpClient, oauthClientId, refreshToken);

		return await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
	}
}
