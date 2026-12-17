using DMAuth.Application.Features.Clients.Register;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace DMAuth.Tests.Integration.Auth;

/// <summary>
///		Integration tests for GET /connect/consent/client.
/// </summary>
public class GetConsentClientTests(IntegrationTestFactory factory)
	: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	private const string TestRedirectUri = "https://example.com/callback";

	[Fact]
	public async Task GetConsentClient_WhenClientRegistered_Returns200WithClientName()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var clientName = $"Consent Name Client {suffix}";
		var httpClient = await CreateAuthenticatedClientAsync("ccname", suffix);
		var registered = await RegisterClientAsync(httpClient, clientName);

		// Act
		var response = await httpClient.GetAsync(
			$"/connect/consent/client?client_id={Uri.EscapeDataString(registered.OAuthClientId)}",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		body.GetProperty("clientName").GetString().Should().Be(clientName);
	}

	[Fact]
	public async Task GetConsentClient_WhenClientIdUnknown_Returns404NotFound()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await CreateAuthenticatedClientAsync("ccunknown", suffix);
		var unknownClientId = $"dmauth_{Guid.NewGuid():N}";

		// Act
		var response = await httpClient.GetAsync(
			$"/connect/consent/client?client_id={unknownClientId}",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.NotFound);
	}

	[Fact]
	public async Task GetConsentClient_WhenClientInactive_Returns404NotFound()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await CreateAuthenticatedClientAsync("ccinactive", suffix);
		var registered = await RegisterClientAsync(httpClient, $"Inactive Client {suffix}");

		using var deactivateRequest = new HttpRequestMessage(
			HttpMethod.Post,
			$"/api/clients/{registered.ClientId}/deactivate");
		deactivateRequest.Headers.Add(
			"X-Requested-With",
			"XMLHttpRequest");
		var deactivateResponse = await httpClient.SendAsync(
			deactivateRequest,
			TestCancellationToken);
		deactivateResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

		// Act
		var response = await httpClient.GetAsync(
			$"/connect/consent/client?client_id={Uri.EscapeDataString(registered.OAuthClientId)}",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.NotFound);
	}

	[Fact]
	public async Task GetConsentClient_WhenUnauthenticated_Returns401Unauthorized()
	{
		// Arrange
		var httpClient = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false
		});

		// Act
		var response = await httpClient.GetAsync(
			$"/connect/consent/client?client_id=dmauth_{Guid.NewGuid():N}",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
	}

	[Fact]
	public async Task GetConsentClient_WhenClientIdMissing_Returns400BadRequest()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await CreateAuthenticatedClientAsync("ccmissing", suffix);

		// Act
		var response = await httpClient.GetAsync(
			"/connect/consent/client",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
	}

	[Fact]
	public async Task GetConsentClient_WhenClientIdHasWrongPrefix_Returns400WithValidationErrors()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await CreateAuthenticatedClientAsync("ccbadprefix", suffix);

		// Act
		var response = await httpClient.GetAsync(
			"/connect/consent/client?client_id=bad_x",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		body.GetProperty("message").GetString().Should().Be("One or more validation errors occurred.");
		body.GetProperty("errors")
			.GetProperty("OAuthClientId")
			.EnumerateArray()
			.Select(message =>
				message.GetString())
			.Should()
			.Equal("client_id must begin with 'dmauth_'.");
		body.TryGetProperty("error", out _).Should().BeFalse();
	}

	private async Task<HttpClient> CreateAuthenticatedClientAsync(
		string userNamePrefix,
		string suffix) =>
		await factory.CreateAuthenticatedClientAsync(
			$"{userNamePrefix}-{suffix}@example.com",
			$"{userNamePrefix}-{suffix}",
			cancellationToken: TestCancellationToken);

	private async Task<RegisterClientResponse> RegisterClientAsync(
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

		return body!;
	}
}
