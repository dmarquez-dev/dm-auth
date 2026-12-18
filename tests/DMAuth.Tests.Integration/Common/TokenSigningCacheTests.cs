using System.Buffers.Text;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DMAuth.Application.Features.Clients.Register;
using FluentAssertions;

namespace DMAuth.Tests.Integration.Common;

/// <summary>
///		Regression tests for the process-wide signature provider cache of Microsoft.IdentityModel's
///		default factory, which caches signing providers by the key's JWK thumbprint, while every
///		<see cref="IntegrationTestFactory"/> host signs with the same key. The token service does not
///		sign through that cache: it signs with the credentials of
///		<see cref="DMAuth.Infrastructure.Security.RsaSigningKey"/>, which carry a non-caching factory of
///		their own, so a provider the default factory cached over an RSA instance that is later
///		disposed cannot reach a host's token endpoint.
///		Run alone, the test below is the first signing of its process, which makes the order deterministic.
/// </summary>
/// <param name="factory">
///		The shared test server fixture.
/// </param>
public class TokenSigningCacheTests(
	IntegrationTestFactory factory)
		: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	private const string TestRedirectUri = "https://example.com/callback";
	private static readonly string _codeVerifier = new('v', 43);

	/// <summary>
	///		Creates an expired access token before any token is issued in the process, then exchanges
	///		an authorization code and expects the token endpoint to issue an access token.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task CreateExpiredAccessToken_BeforeFirstTokenExchange_TokenEndpointReturns200WithAccessToken()
	{
		// Arrange
		factory.CreateExpiredAccessToken(Guid.NewGuid());
		var client = await CreateClientWithCodeAsync();

		// Act
		var response = await client.HttpClient.PostAsync(
			"/connect/token",
			new FormUrlEncodedContent(
			[
				new("grant_type", "authorization_code"),
				new("code", client.Code),
				new("client_id", client.OAuthClientId),
				new("redirect_uri", TestRedirectUri),
				new("code_verifier", _codeVerifier),
			]),
			TestCancellationToken);
		var body = await response.Content.ReadAsStringAsync(TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK, body);
		JsonDocument.Parse(body).RootElement.GetProperty("access_token").GetString().Should().NotBeNullOrEmpty();
	}

	private async Task<(HttpClient HttpClient, string OAuthClientId, string Code)> CreateClientWithCodeAsync()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"tscache-{suffix}@example.com",
			$"tscache-{suffix}",
			cancellationToken: TestCancellationToken);

		var registerResponse = await httpClient.PostAsJsonAsync(
			"/api/clients",
			new
			{
				clientName = "Signing Cache Client",
				clientType = "Public",
				redirectUris = new[] { TestRedirectUri },
				allowedScopes = new[] { "openid" }
			},
			TestCancellationToken);
		var registered = await registerResponse.Content.ReadFromJsonAsync<RegisterClientResponse>(TestCancellationToken);
		var oauthClientId = registered!.OAuthClientId;

		var formFields = new List<KeyValuePair<string, string>>
		{
			new("client_id", oauthClientId),
			new("redirect_uri", TestRedirectUri),
			new("state", "state123"),
			new("code_challenge", Base64Url.EncodeToString(SHA256.HashData(Encoding.UTF8.GetBytes(_codeVerifier)))),
			new("code_challenge_method", "S256"),
			new("scope", "openid"),
		};
		formFields.Add(await IntegrationTestFactory.GetConsentAntiforgeryFieldAsync(
			httpClient,
			TestCancellationToken));

		var consentResponse = await httpClient.PostAsync(
			"/connect/consent",
			new FormUrlEncodedContent(formFields),
			TestCancellationToken);
		var code = consentResponse.Headers.Location!.ToString().Split("code=")[1].Split('&')[0];

		return (httpClient, oauthClientId, code);
	}
}
