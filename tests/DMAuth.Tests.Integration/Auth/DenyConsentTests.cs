using DMAuth.Application.Features.Clients.Register;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using System.Net;
using System.Net.Http.Json;

namespace DMAuth.Tests.Integration.Auth;

/// <summary>
///		Integration tests for POST /connect/consent/deny.
/// </summary>
public class DenyConsentTests(IntegrationTestFactory factory)
	: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	private const string TestRedirectUri = "https://example.com/callback";

	[Fact]
	public async Task DenyConsent_WithValidRequest_RedirectsToRedirectUriWithAccessDenied()
	{
		// Arrange
		var httpClient = await CreateAuthenticatedClientAsync("denyvalid");
		var oauthClientId = await RegisterClientAsync(httpClient, TestRedirectUri);

		var formFields = CreateDenyFields(oauthClientId, TestRedirectUri, "state123");
		formFields.Add(await IntegrationTestFactory.GetConsentAntiforgeryFieldAsync(
			httpClient,
			TestCancellationToken));

		// Act
		var response = await PostDenyAsync(httpClient, formFields);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Redirect);
		var location = response.Headers.Location!.OriginalString;
		location.Should().StartWith("https://example.com/callback?");
		var query = QueryHelpers.ParseQuery(new Uri(location).Query);
		query["error"].ToString().Should().Be("access_denied");
		query["state"].ToString().Should().Be("state123");
	}

	[Fact]
	public async Task DenyConsent_WhenRedirectUriHasQuery_KeepsExistingQueryAndAppendsError()
	{
		// Arrange
		const string redirectUri = "https://example.com/callback?tenant=a";
		var httpClient = await CreateAuthenticatedClientAsync("denyquery");
		var oauthClientId = await RegisterClientAsync(httpClient, redirectUri);

		var formFields = CreateDenyFields(oauthClientId, redirectUri, "state123");
		formFields.Add(await IntegrationTestFactory.GetConsentAntiforgeryFieldAsync(
			httpClient,
			TestCancellationToken));

		// Act
		var response = await PostDenyAsync(httpClient, formFields);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Redirect);
		var location = response.Headers.Location!.OriginalString;
		location.Should().StartWith("https://example.com/callback?tenant=a&error=access_denied");
		location.Count(character => character == '?').Should().Be(1);
		var query = QueryHelpers.ParseQuery(new Uri(location).Query);
		query["tenant"].ToString().Should().Be("a");
		query["error"].ToString().Should().Be("access_denied");
		query["state"].ToString().Should().Be("state123");
	}

	[Fact]
	public async Task DenyConsent_WhenRedirectUriNotRegistered_Returns400WithoutLocation()
	{
		// Arrange
		var httpClient = await CreateAuthenticatedClientAsync("denyunreg");
		var oauthClientId = await RegisterClientAsync(httpClient, TestRedirectUri);

		var formFields = CreateDenyFields(oauthClientId, "https://attacker.example/cb", "state123");
		formFields.Add(await IntegrationTestFactory.GetConsentAntiforgeryFieldAsync(
			httpClient,
			TestCancellationToken));

		// Act
		var response = await PostDenyAsync(httpClient, formFields);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		response.Headers.Location.Should().BeNull();
	}

	[Fact]
	public async Task DenyConsent_WhenRedirectUriMalformed_Returns400WithoutLocation()
	{
		// Arrange
		var httpClient = await CreateAuthenticatedClientAsync("denymalformed");
		var oauthClientId = await RegisterClientAsync(httpClient, TestRedirectUri);

		var formFields = CreateDenyFields(oauthClientId, "not a url", "state123");
		formFields.Add(await IntegrationTestFactory.GetConsentAntiforgeryFieldAsync(
			httpClient,
			TestCancellationToken));

		// Act
		var response = await PostDenyAsync(httpClient, formFields);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		response.Headers.Location.Should().BeNull();
	}

	[Fact]
	public async Task DenyConsent_WhenClientNotFound_Returns404WithoutLocation()
	{
		// Arrange
		var httpClient = await CreateAuthenticatedClientAsync("denynotfound");

		var formFields = CreateDenyFields("dmauth_nonexistent_client", TestRedirectUri, "state123");
		formFields.Add(await IntegrationTestFactory.GetConsentAntiforgeryFieldAsync(
			httpClient,
			TestCancellationToken));

		// Act
		var response = await PostDenyAsync(httpClient, formFields);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.NotFound);
		response.Headers.Location.Should().BeNull();
	}

	[Fact]
	public async Task DenyConsent_WithoutAntiforgeryToken_Returns400WithoutLocation()
	{
		// Arrange
		var httpClient = await CreateAuthenticatedClientAsync("denynoxsrf");
		var oauthClientId = await RegisterClientAsync(httpClient, TestRedirectUri);

		var formFields = CreateDenyFields(oauthClientId, TestRedirectUri, "state123");

		// Act
		var response = await PostDenyAsync(httpClient, formFields);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		response.Headers.Location.Should().BeNull();
	}

	[Fact]
	public async Task DenyConsent_WithEmptyState_Returns400WithoutLocation()
	{
		// Arrange
		var httpClient = await CreateAuthenticatedClientAsync("denynostate");
		var oauthClientId = await RegisterClientAsync(httpClient, TestRedirectUri);

		var formFields = CreateDenyFields(oauthClientId, TestRedirectUri, string.Empty);
		formFields.Add(await IntegrationTestFactory.GetConsentAntiforgeryFieldAsync(
			httpClient,
			TestCancellationToken));

		// Act
		var response = await PostDenyAsync(httpClient, formFields);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		response.Headers.Location.Should().BeNull();
	}

	[Fact]
	public async Task DenyConsent_WhenUnauthenticated_Returns401Unauthorized()
	{
		// Arrange
		var httpClient = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false
		});

		var formFields = CreateDenyFields("dmauth_any_client", TestRedirectUri, "state123");

		// Act
		var response = await PostDenyAsync(httpClient, formFields);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
	}

	private static List<KeyValuePair<string, string>> CreateDenyFields(
		string oauthClientId,
		string redirectUri,
		string state) =>
		[
			new KeyValuePair<string, string>("client_id", oauthClientId),
			new KeyValuePair<string, string>("redirect_uri", redirectUri),
			new KeyValuePair<string, string>("state", state),
		];

	private async Task<HttpResponseMessage> PostDenyAsync(
		HttpClient httpClient,
		List<KeyValuePair<string, string>> formFields) =>
		await httpClient.PostAsync(
			"/connect/consent/deny",
			new FormUrlEncodedContent(formFields),
			TestCancellationToken);

	private async Task<HttpClient> CreateAuthenticatedClientAsync(string userNamePrefix)
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];

		return await factory.CreateAuthenticatedClientAsync(
			$"{userNamePrefix}-{suffix}@example.com",
			$"{userNamePrefix}-{suffix}",
			cancellationToken: TestCancellationToken);
	}

	private async Task<string> RegisterClientAsync(
		HttpClient httpClient,
		string redirectUri)
	{
		var response = await httpClient.PostAsJsonAsync(
			"/api/clients",
			new
			{
				clientName = "Test Client",
				clientType = "Public",
				redirectUris = new[] { redirectUri },
				allowedScopes = new[] { "openid" }
			},
			TestCancellationToken);

		var body = await response.Content.ReadFromJsonAsync<RegisterClientResponse>(TestCancellationToken);

		return body!.OAuthClientId;
	}
}
