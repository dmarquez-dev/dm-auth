using DMAuth.Application.Features.Clients.Register;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace DMAuth.Tests.Integration.Auth;

/// <summary>
///		Integration tests for POST /connect/consent.
/// </summary>
public class GrantConsentTests(IntegrationTestFactory factory)
	: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	[Fact]
	public async Task GrantConsent_WhenUnauthenticated_Returns401Unauthorized()
	{
		var httpClient = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false
		});

		var formData = new FormUrlEncodedContent(
		[
			new KeyValuePair<string, string>("client_id", "dmauth_any_client"),
			new KeyValuePair<string, string>("scope", "openid"),
			new KeyValuePair<string, string>("redirect_uri", "https://example.com/callback"),
			new KeyValuePair<string, string>("state", "state123"),
			new KeyValuePair<string, string>("code_challenge", new string('A', 43)),
			new KeyValuePair<string, string>("code_challenge_method", "S256"),
		]);

		var response = await httpClient.PostAsync("/connect/consent", formData, TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
	}

	[Fact]
	public async Task GrantConsent_WithMissingClientId_Returns400BadRequest()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"grantmissing-{suffix}@example.com",
			$"grantmissing-{suffix}",
			cancellationToken: TestCancellationToken);

		var formData = new FormUrlEncodedContent(
		[
			new KeyValuePair<string, string>("scope", "openid"),
			new KeyValuePair<string, string>("redirect_uri", "https://example.com/callback"),
			new KeyValuePair<string, string>("state", "state123"),
			new KeyValuePair<string, string>("code_challenge", new string('A', 43)),
			new KeyValuePair<string, string>("code_challenge_method", "S256"),
			await IntegrationTestFactory.GetConsentAntiforgeryFieldAsync(
				httpClient,
				TestCancellationToken),
		]);

		var response = await httpClient.PostAsync("/connect/consent", formData, TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
	}

	[Fact]
	public async Task GrantConsent_WithInvalidClientIdPrefix_Returns400BadRequest()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"grantprefix-{suffix}@example.com",
			$"grantprefix-{suffix}",
			cancellationToken: TestCancellationToken);

		var formData = new FormUrlEncodedContent(
		[
			new KeyValuePair<string, string>("client_id", "bad_prefix_client"),
			new KeyValuePair<string, string>("scope", "openid"),
			new KeyValuePair<string, string>("redirect_uri", "https://example.com/callback"),
			new KeyValuePair<string, string>("state", "state123"),
			new KeyValuePair<string, string>("code_challenge", new string('A', 43)),
			new KeyValuePair<string, string>("code_challenge_method", "S256"),
			await IntegrationTestFactory.GetConsentAntiforgeryFieldAsync(
				httpClient,
				TestCancellationToken),
		]);

		var response = await httpClient.PostAsync("/connect/consent", formData, TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
	}

	[Fact]
	public async Task GrantConsent_WhenClientNotFound_Returns404NotFound()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"grantnotfound-{suffix}@example.com",
			$"grantnotfound-{suffix}",
			cancellationToken: TestCancellationToken);

		var formData = new FormUrlEncodedContent(
		[
			new KeyValuePair<string, string>("client_id", "dmauth_nonexistent_client"),
			new KeyValuePair<string, string>("scope", "openid"),
			new KeyValuePair<string, string>("redirect_uri", "https://example.com/callback"),
			new KeyValuePair<string, string>("state", "state123"),
			new KeyValuePair<string, string>("code_challenge", new string('A', 43)),
			new KeyValuePair<string, string>("code_challenge_method", "S256"),
			await IntegrationTestFactory.GetConsentAntiforgeryFieldAsync(
				httpClient,
				TestCancellationToken),
		]);

		var response = await httpClient.PostAsync("/connect/consent", formData, TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.NotFound);
	}

	[Fact]
	public async Task GrantConsent_WithValidRequest_RedirectsToRedirectUriWithCode()
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"grantvalid-{suffix}@example.com",
			$"grantvalid-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, redirectUri) = await RegisterClientAsync(httpClient);

		var formData = new FormUrlEncodedContent(
		[
			new KeyValuePair<string, string>("client_id", oauthClientId),
			new KeyValuePair<string, string>("scope", "openid"),
			new KeyValuePair<string, string>("redirect_uri", redirectUri),
			new KeyValuePair<string, string>("state", "state123"),
			new KeyValuePair<string, string>("code_challenge", new string('A', 43)),
			new KeyValuePair<string, string>("code_challenge_method", "S256"),
			await IntegrationTestFactory.GetConsentAntiforgeryFieldAsync(
				httpClient,
				TestCancellationToken),
		]);

		var response = await httpClient.PostAsync("/connect/consent", formData, TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.Redirect);
		response.Headers.Location!.ToString().Should().Contain("code=");
		response.Headers.Location!.ToString().Should().Contain("state=");
	}

	[Fact]
	public async Task GrantConsent_WhenRedirectUriHasQuery_AppendsCodeToExistingQuery()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"grantquery-{suffix}@example.com",
			$"grantquery-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, redirectUri) = await RegisterClientAsync(
			httpClient,
			"https://example.com/callback?tenant=a");

		var formFields = CreateConsentFields(oauthClientId, redirectUri);
		formFields.Add(await IntegrationTestFactory.GetConsentAntiforgeryFieldAsync(
			httpClient,
			TestCancellationToken));

		// Act
		var response = await httpClient.PostAsync(
			"/connect/consent",
			new FormUrlEncodedContent(formFields),
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Redirect);
		var location = response.Headers.Location!.OriginalString;
		location.Should().StartWith("https://example.com/callback?tenant=a&code=");
		location.Should().Contain("&state=state123");
		location.Count(character => character == '?').Should().Be(1);
	}

	[Fact]
	public async Task GrantConsent_WhenRedirectUriHasNoQuery_StartsQueryWithCode()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"grantnoquery-{suffix}@example.com",
			$"grantnoquery-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, redirectUri) = await RegisterClientAsync(httpClient);

		var formFields = CreateConsentFields(oauthClientId, redirectUri);
		formFields.Add(await IntegrationTestFactory.GetConsentAntiforgeryFieldAsync(
			httpClient,
			TestCancellationToken));

		// Act
		var response = await httpClient.PostAsync(
			"/connect/consent",
			new FormUrlEncodedContent(formFields),
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Redirect);
		var location = response.Headers.Location!.OriginalString;
		location.Should().StartWith("https://example.com/callback?code=");
		location.Should().Contain("&state=state123");
	}

	[Fact]
	public async Task GrantConsent_WithoutAntiforgeryToken_Returns400WithoutLocation()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"grantnoxsrf-{suffix}@example.com",
			$"grantnoxsrf-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, redirectUri) = await RegisterClientAsync(httpClient);

		var formFields = CreateConsentFields(oauthClientId, redirectUri);

		// Act
		var response = await httpClient.PostAsync(
			"/connect/consent",
			new FormUrlEncodedContent(formFields),
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		response.Headers.Location.Should().BeNull();
	}

	[Fact]
	public async Task GrantConsent_WithGarbageAntiforgeryToken_Returns400WithoutLocation()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"grantbadxsrf-{suffix}@example.com",
			$"grantbadxsrf-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, redirectUri) = await RegisterClientAsync(httpClient);

		var formFields = CreateConsentFields(oauthClientId, redirectUri);
		formFields.Add(new KeyValuePair<string, string>("__RequestVerificationToken", "garbage"));

		// Act
		var response = await httpClient.PostAsync(
			"/connect/consent",
			new FormUrlEncodedContent(formFields),
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		response.Headers.Location.Should().BeNull();
	}

	[Fact]
	public async Task GrantConsent_WithAnotherUsersAntiforgeryToken_Returns400WithoutLocation()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var tokenOwnerClient = await factory.CreateAuthenticatedClientAsync(
			$"grantxsrfowner-{suffix}@example.com",
			$"grantxsrfowner-{suffix}",
			cancellationToken: TestCancellationToken);

		var (oauthClientId, redirectUri) = await RegisterClientAsync(tokenOwnerClient);

		// The owner's token and its paired antiforgery cookie, so the only mismatch left is the user.
		var antiforgeryResponse = await tokenOwnerClient.GetAsync(
			"/connect/consent/antiforgery",
			TestCancellationToken);
		antiforgeryResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		var antiforgeryBody = await antiforgeryResponse.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		var ownerAntiforgeryCookie = FindCookie(antiforgeryResponse, "dm_auth_antiforgery");

		var otherUserSessionCookie = await SignInWithoutCookieContainerAsync($"grantxsrfother-{suffix}");

		var formFields = CreateConsentFields(oauthClientId, redirectUri);
		formFields.Add(new KeyValuePair<string, string>(
			antiforgeryBody.GetProperty("fieldName").GetString()!,
			antiforgeryBody.GetProperty("token").GetString()!));

		var otherUserClient = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false,
			HandleCookies = false
		});

		var request = new HttpRequestMessage(HttpMethod.Post, "/connect/consent")
		{
			Content = new FormUrlEncodedContent(formFields)
		};
		request.Headers.Add("Cookie", $"{otherUserSessionCookie}; {ownerAntiforgeryCookie}");

		// Act
		var response = await otherUserClient.SendAsync(request, TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		response.Headers.Location.Should().BeNull();
	}

	private static List<KeyValuePair<string, string>> CreateConsentFields(
		string oauthClientId,
		string redirectUri) =>
		[
			new KeyValuePair<string, string>("client_id", oauthClientId),
			new KeyValuePair<string, string>("scope", "openid"),
			new KeyValuePair<string, string>("redirect_uri", redirectUri),
			new KeyValuePair<string, string>("state", "state123"),
			new KeyValuePair<string, string>("code_challenge", new string('A', 43)),
			new KeyValuePair<string, string>("code_challenge_method", "S256"),
		];

	private static string FindCookie(
		HttpResponseMessage response,
		string cookieName)
	{
		var setCookie = response.Headers
			.GetValues("Set-Cookie")
			.Single(header =>
				header.StartsWith($"{cookieName}=", StringComparison.Ordinal));

		return setCookie.Split(';')[0];
	}

	private async Task<string> SignInWithoutCookieContainerAsync(string userName)
	{
		const string password = "Secure1!";
		var email = $"{userName}@example.com";

		var client = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false,
			HandleCookies = false
		});

		await client.PostAsJsonAsync(
			"/api/users/register",
			new { email, username = userName, password, displayName = "Test User" },
			TestCancellationToken);

		var loginResponse = await client.PostAsJsonAsync(
			"/api/users/login",
			new { email, password },
			TestCancellationToken);

		return FindCookie(loginResponse, "dm_auth_session");
	}

	private async Task<(string OAuthClientId, string RedirectUri)> RegisterClientAsync(
		HttpClient httpClient,
		string redirectUri = "https://example.com/callback")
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

		return (body!.OAuthClientId, redirectUri);
	}
}
