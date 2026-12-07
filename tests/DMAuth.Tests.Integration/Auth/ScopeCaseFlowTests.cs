using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DMAuth.Application.Common.Settings;
using DMAuth.Application.Features.Clients.Register;
using DMAuth.Application.Features.Users.GetProfile;
using DMAuth.Domain.Entities.Client;
using DMAuth.Domain.Enums;
using DMAuth.Infrastructure.Persistence;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;

namespace DMAuth.Tests.Integration.Auth;

/// <summary>
///		Integration tests for the authorization code flow, GET /connect/authorize,
///		POST /connect/consent and POST /connect/token, when the requested scope and the
///		client's allowed scope differ only in casing.
/// </summary>
public class ScopeCaseFlowTests(IntegrationTestFactory factory)
	: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	private const string TestRedirectUri = "https://example.com/callback";
	private static readonly string CodeVerifier = new('v', 43);

	[Fact]
	public async Task ExchangeToken_WhenRequestedScopeCasingDiffersFromRegisteredScope_Returns200WithIdToken()
	{
		// Arrange
		const string requestedScope = "OpenID";
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"scmixreq-{suffix}@example.com",
			$"scmixreq-{suffix}",
			cancellationToken: TestCancellationToken);

		var registerResponse = await httpClient.PostAsJsonAsync(
			"/api/clients",
			new
			{
				clientName = "Scope Case Client",
				clientType = "Public",
				redirectUris = new[] { TestRedirectUri },
				allowedScopes = new[] { "openid" }
			},
			TestCancellationToken);

		registerResponse.StatusCode.Should().Be(HttpStatusCode.Created);
		var registered = await registerResponse.Content.ReadFromJsonAsync<RegisterClientResponse>(TestCancellationToken);
		var oauthClientId = registered!.OAuthClientId;

		// Act
		var authorizeResponse = await httpClient.GetAsync(
			BuildAuthorizeUrl(oauthClientId, requestedScope),
			TestCancellationToken);
		var consentResponse = await PostConsentAsync(httpClient, oauthClientId, requestedScope);
		var tokenResponse = await ExchangeCodeAsync(
			httpClient,
			oauthClientId,
			ReadCode(consentResponse));

		// Assert
		authorizeResponse.StatusCode.Should().Be(HttpStatusCode.Redirect);
		authorizeResponse.Headers.Location!.OriginalString.Should().StartWith("/consent?");
		tokenResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		var json = await tokenResponse.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		json.GetProperty("id_token").GetString().Should().NotBeNullOrEmpty();
	}

	[Fact]
	public async Task ExchangeToken_WhenStoredScopeCasingDiffersFromRequestedScope_Returns200WithIdToken()
	{
		// Arrange
		const string requestedScope = "openid";
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"scmixstored-{suffix}@example.com",
			$"scmixstored-{suffix}",
			cancellationToken: TestCancellationToken);

		var oauthClientId = await SeedClientAsync(httpClient, ["OpenID"]);

		// Act
		var authorizeResponse = await httpClient.GetAsync(
			BuildAuthorizeUrl(oauthClientId, requestedScope),
			TestCancellationToken);
		var consentResponse = await PostConsentAsync(httpClient, oauthClientId, requestedScope);
		var tokenResponse = await ExchangeCodeAsync(
			httpClient,
			oauthClientId,
			ReadCode(consentResponse));

		// Assert
		authorizeResponse.StatusCode.Should().Be(HttpStatusCode.Redirect);
		authorizeResponse.Headers.Location!.OriginalString.Should().StartWith("/consent?");
		tokenResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		var json = await tokenResponse.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		json.GetProperty("id_token").GetString().Should().NotBeNullOrEmpty();
	}

	private async Task<string> SeedClientAsync(
		HttpClient httpClient,
		List<string> allowedScopes)
	{
		var profileResponse = await httpClient.GetAsync("/api/users/me", TestCancellationToken);
		profileResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		var profile = await profileResponse.Content.ReadFromJsonAsync<GetUserProfileResponse>(TestCancellationToken);

		var oauthSettings = factory.Services.GetRequiredService<OAuthSettings>();
		var oauthClientId = $"{oauthSettings.ClientIdPrefix}{Guid.NewGuid():N}";

		using var serviceScope = factory.Services.CreateScope();
		var dbContext = serviceScope.ServiceProvider.GetRequiredService<DmAuthDbContext>();
		dbContext.Clients.Add(new Client(
			oauthClientId,
			"Seeded Scope Case Client",
			ClientType.Public,
			profile!.UserId,
			[TestRedirectUri],
			allowedScopes));
		await dbContext.SaveChangesAsync(TestCancellationToken);

		return oauthClientId;
	}

	private async Task<HttpResponseMessage> PostConsentAsync(
		HttpClient httpClient,
		string oauthClientId,
		string scope)
	{
		var formData = new FormUrlEncodedContent(
		[
			new("client_id", oauthClientId),
			new("redirect_uri", TestRedirectUri),
			new("scope", scope),
			new("state", "state123"),
			new("code_challenge", ComputeCodeChallenge()),
			new("code_challenge_method", "S256"),
			await IntegrationTestFactory.GetConsentAntiforgeryFieldAsync(
				httpClient,
				TestCancellationToken),
		]);

		var response = await httpClient.PostAsync("/connect/consent", formData, TestCancellationToken);
		response.StatusCode.Should().Be(HttpStatusCode.Redirect);

		return response;
	}

	private async Task<HttpResponseMessage> ExchangeCodeAsync(
		HttpClient httpClient,
		string oauthClientId,
		string code)
	{
		var formData = new FormUrlEncodedContent(
		[
			new("grant_type", "authorization_code"),
			new("code", code),
			new("client_id", oauthClientId),
			new("redirect_uri", TestRedirectUri),
			new("code_verifier", CodeVerifier),
		]);

		return await httpClient.PostAsync("/connect/token", formData, TestCancellationToken);
	}

	private static string ReadCode(HttpResponseMessage consentResponse)
	{
		var query = QueryHelpers.ParseQuery(consentResponse.Headers.Location!.Query);
		query.Should().ContainKey("code");

		return query["code"].ToString();
	}

	private static string BuildAuthorizeUrl(
		string oauthClientId,
		string scope) =>
		$"/connect/authorize" +
		$"?client_id={Uri.EscapeDataString(oauthClientId)}" +
		$"&redirect_uri={Uri.EscapeDataString(TestRedirectUri)}" +
		$"&response_type=code" +
		$"&scope={Uri.EscapeDataString(scope)}" +
		$"&state=state123" +
		$"&code_challenge={ComputeCodeChallenge()}" +
		$"&code_challenge_method=S256";

	private static string ComputeCodeChallenge() =>
		Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(CodeVerifier)));
}
