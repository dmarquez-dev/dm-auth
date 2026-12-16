using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DMAuth.Application.Features.Clients.Register;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DMAuth.Tests.Integration.Consents;

/// <summary>
///		Integration tests for GET /api/consents.
/// </summary>
/// <param name="factory">
///		The test server fixture shared by the tests of this class.
/// </param>
public class GetConsentsTests(
	IntegrationTestFactory factory)
		: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	private const string TestRedirectUri = "https://example.com/callback";

	/// <summary>
	///		Verifies that the signed-in user's consent list holds only that user's consent,
	///		with the client's registered name, the granted scopes and the grant time.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task GetConsents_WithGrantedConsents_Returns200WithOnlyThatUsersConsents()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var clientName = $"Consent List Client {suffix}";
		var userAClient = await factory.CreateAuthenticatedClientAsync(
			$"consentlist-a-{suffix}@example.com",
			$"consentlist-a-{suffix}",
			cancellationToken: TestCancellationToken);
		var userBClient = await factory.CreateAuthenticatedClientAsync(
			$"consentlist-b-{suffix}@example.com",
			$"consentlist-b-{suffix}",
			cancellationToken: TestCancellationToken);

		var oauthClientId = await RegisterClientAsync(
			userAClient,
			clientName);

		await GrantConsentAsync(
			userAClient,
			oauthClientId);
		await GrantConsentAsync(
			userBClient,
			oauthClientId);

		// Act
		var response = await userAClient.GetAsync(
			"/api/consents",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		body.ValueKind.Should().Be(JsonValueKind.Array);
		body.GetArrayLength().Should().Be(1);
		var consent = body[0];
		Guid.TryParse(
			consent.GetProperty("consentId").GetString(),
			out _)
			.Should()
			.BeTrue();
		consent.GetProperty("clientName").GetString().Should().Be(clientName);
		consent.GetProperty("grantedScopes")
			.EnumerateArray()
			.Select(scope =>
				scope.GetString())
			.Should()
			.Equal("openid");
		DateTimeOffset.TryParse(
			consent.GetProperty("grantedAt").GetString(),
			out _)
			.Should()
			.BeTrue();
	}

	/// <summary>
	///		Verifies that a signed-in user who has granted no consent receives an empty array.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task GetConsents_WithNoConsents_Returns200WithEmptyArray()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"consentlist-none-{suffix}@example.com",
			$"consentlist-none-{suffix}",
			cancellationToken: TestCancellationToken);

		// Act
		var response = await httpClient.GetAsync(
			"/api/consents",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		body.ValueKind.Should().Be(JsonValueKind.Array);
		body.GetArrayLength().Should().Be(0);
	}

	/// <summary>
	///		Verifies that a request without a session is answered 401.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task GetConsents_WhenUnauthenticated_Returns401Unauthorized()
	{
		// Arrange
		var httpClient = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false
		});

		// Act
		var response = await httpClient.GetAsync(
			"/api/consents",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
	}

	private async Task<string> RegisterClientAsync(
		HttpClient httpClient,
		string clientName)
	{
		var response = await httpClient.PostAsJsonAsync(
			"/api/clients",
			new
			{
				clientName,
				clientType = "Public",
				redirectUris = new[] { TestRedirectUri },
				allowedScopes = new[] { "openid" }
			},
			TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.Created);
		var body = await response.Content.ReadFromJsonAsync<RegisterClientResponse>(TestCancellationToken);

		return body!.OAuthClientId;
	}

	private async Task GrantConsentAsync(
		HttpClient httpClient,
		string oauthClientId)
	{
		var formData = new FormUrlEncodedContent(
		[
			new KeyValuePair<string, string>("client_id", oauthClientId),
			new KeyValuePair<string, string>("scope", "openid"),
			new KeyValuePair<string, string>("redirect_uri", TestRedirectUri),
			new KeyValuePair<string, string>("state", "state123"),
			new KeyValuePair<string, string>("code_challenge", new string('A', 43)),
			new KeyValuePair<string, string>("code_challenge_method", "S256"),
			await IntegrationTestFactory.GetConsentAntiforgeryFieldAsync(
				httpClient,
				TestCancellationToken),
		]);

		var response = await httpClient.PostAsync(
			"/connect/consent",
			formData,
			TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.Redirect);
	}
}
