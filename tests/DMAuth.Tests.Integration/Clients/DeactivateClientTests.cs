using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DMAuth.Application.Features.Clients.Register;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DMAuth.Tests.Integration.Clients;

/// <summary>
///		Integration tests for POST /api/clients/{id}/deactivate.
/// </summary>
/// <param name="factory">
///		The test server fixture shared by the tests of this class.
/// </param>
public class DeactivateClientTests(
	IntegrationTestFactory factory)
		: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	private const string RequestedWithHeaderName = "X-Requested-With";
	private const string RequestedWithHeaderValue = "XMLHttpRequest";

	/// <summary>
	///		Verifies that deactivating an active client answers 204 and leaves the client inactive.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Deactivate_WithActiveClient_Returns204AndLeavesClientInactive()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await CreateAuthenticatedClientAsync(
			"deactivate-ok",
			suffix);
		var registration = await RegisterClientAsync(httpClient);

		// Act
		var response = await PostDeactivateAsync(
			httpClient,
			registration.ClientId);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.NoContent);
		var isActive = await GetIsActiveAsync(
			httpClient,
			registration.ClientId);
		isActive.Should().BeFalse();
	}

	/// <summary>
	///		Verifies that deactivating a client that is already inactive answers 409 with the
	///		already-inactive message.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Deactivate_WhenAlreadyInactive_Returns409WithMessage()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await CreateAuthenticatedClientAsync(
			"deactivate-twice",
			suffix);
		var registration = await RegisterClientAsync(httpClient);
		var firstResponse = await PostDeactivateAsync(
			httpClient,
			registration.ClientId);
		firstResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

		// Act
		var response = await PostDeactivateAsync(
			httpClient,
			registration.ClientId);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Conflict);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		body.GetProperty("message").GetString().Should().Be("Client is already inactive.");
	}

	/// <summary>
	///		Verifies that a user cannot deactivate another user's client: the request is answered
	///		403 with the access message and the client stays active for its owner.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Deactivate_WhenClientBelongsToDifferentOwner_Returns403Forbidden()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var ownerClient = await CreateAuthenticatedClientAsync(
			"deactivate-owner-a",
			suffix);
		var otherClient = await CreateAuthenticatedClientAsync(
			"deactivate-owner-b",
			suffix);
		var registration = await RegisterClientAsync(ownerClient);

		// Act
		var response = await PostDeactivateAsync(
			otherClient,
			registration.ClientId);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		body.GetProperty("message").GetString().Should().Be("You do not have access to this client.");
		var isActive = await GetIsActiveAsync(
			ownerClient,
			registration.ClientId);
		isActive.Should().BeTrue();
	}

	/// <summary>
	///		Verifies that deactivating a client id that does not exist answers 404 with the
	///		not-found message.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Deactivate_WhenClientNotFound_Returns404NotFound()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await CreateAuthenticatedClientAsync(
			"deactivate-notfound",
			suffix);

		// Act
		var response = await PostDeactivateAsync(
			httpClient,
			Guid.NewGuid());

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.NotFound);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		body.GetProperty("message").GetString().Should().Be("Client not found.");
	}

	/// <summary>
	///		Verifies that a request without a session is answered 401.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Deactivate_WhenUnauthenticated_Returns401Unauthorized()
	{
		// Arrange
		var httpClient = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false
		});

		// Act
		var response = await PostDeactivateAsync(
			httpClient,
			Guid.NewGuid());

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
	}

	/// <summary>
	///		Verifies that the owner's request without the X-Requested-With header is answered 400
	///		with the header message and leaves the client active.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Deactivate_WithoutRequestedWithHeader_Returns400AndLeavesClientActive()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await CreateAuthenticatedClientAsync(
			"deactivate-noheader",
			suffix);
		var registration = await RegisterClientAsync(httpClient);

		// Act
		var response = await httpClient.PostAsync(
			$"/api/clients/{registration.ClientId}/deactivate",
			null,
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		body.GetProperty("message").GetString().Should().Be("The X-Requested-With header is missing or invalid.");
		var isActive = await GetIsActiveAsync(
			httpClient,
			registration.ClientId);
		isActive.Should().BeTrue();
	}

	private async Task<HttpClient> CreateAuthenticatedClientAsync(
		string userNamePrefix,
		string suffix) =>
		await factory.CreateAuthenticatedClientAsync(
			$"{userNamePrefix}-{suffix}@example.com",
			$"{userNamePrefix}-{suffix}",
			cancellationToken: TestCancellationToken);

	private async Task<RegisterClientResponse> RegisterClientAsync(HttpClient httpClient)
	{
		var response = await httpClient.PostAsJsonAsync(
			"/api/clients",
			new
			{
				clientName = "Test Client",
				clientType = "Public",
				redirectUris = new[] { "https://example.com/callback" },
				allowedScopes = new[] { "openid" }
			},
			TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.Created);

		return (await response.Content.ReadFromJsonAsync<RegisterClientResponse>(TestCancellationToken))!;
	}

	private async Task<HttpResponseMessage> PostDeactivateAsync(
		HttpClient httpClient,
		Guid clientId)
	{
		using var request = new HttpRequestMessage(
			HttpMethod.Post,
			$"/api/clients/{clientId}/deactivate");
		request.Headers.Add(
			RequestedWithHeaderName,
			RequestedWithHeaderValue);

		return await httpClient.SendAsync(
			request,
			TestCancellationToken);
	}

	private async Task<bool> GetIsActiveAsync(
		HttpClient httpClient,
		Guid clientId)
	{
		var response = await httpClient.GetAsync(
			$"/api/clients/{clientId}",
			TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.OK);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);

		return body.GetProperty("isActive").GetBoolean();
	}
}
