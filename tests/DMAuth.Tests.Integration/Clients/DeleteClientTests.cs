using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DMAuth.Application.Features.Clients.Register;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DMAuth.Tests.Integration.Clients;

/// <summary>
///		Integration tests for DELETE /api/clients/{id}, which permanently deletes an inactive client.
///		These tests run on the in-memory provider, so they do not assert the relational cascade that
///		removes the client's consents, authorization codes and refresh tokens.
/// </summary>
/// <param name="factory">
///		The test server fixture shared by the tests of this class.
/// </param>
public class DeleteClientTests(
	IntegrationTestFactory factory)
		: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	private const string RequestedWithHeaderName = "X-Requested-With";
	private const string RequestedWithHeaderValue = "XMLHttpRequest";

	/// <summary>
	///		Verifies that deleting an inactive client answers 204, after which the client is no
	///		longer found by id and no longer listed.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Delete_WithInactiveClient_Returns204AndRemovesClient()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await CreateAuthenticatedClientAsync(
			"delete-inactive",
			suffix);
		var registration = await RegisterClientAsync(httpClient);
		await PostLifecycleAsync(
			httpClient,
			registration.ClientId,
			"deactivate");

		// Act
		var response = await httpClient.DeleteAsync(
			$"/api/clients/{registration.ClientId}",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.NoContent);
		var getResponse = await httpClient.GetAsync(
			$"/api/clients/{registration.ClientId}",
			TestCancellationToken);
		getResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
		var listedClientIds = await GetListedClientIdsAsync(httpClient);
		listedClientIds.Should().NotContain(registration.ClientId);
	}

	/// <summary>
	///		Verifies that deleting an active client answers 409 with the deactivate-first message
	///		and keeps the client, still active.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Delete_WithActiveClient_Returns409AndKeepsClient()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await CreateAuthenticatedClientAsync(
			"delete-active",
			suffix);
		var registration = await RegisterClientAsync(httpClient);

		// Act
		var response = await httpClient.DeleteAsync(
			$"/api/clients/{registration.ClientId}",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Conflict);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		body.GetProperty("message").GetString().Should().Be("Deactivate the client before deleting it.");
		var getResponse = await httpClient.GetAsync(
			$"/api/clients/{registration.ClientId}",
			TestCancellationToken);
		getResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		var client = await getResponse.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		client.GetProperty("isActive").GetBoolean().Should().BeTrue();
	}

	/// <summary>
	///		Verifies that a user cannot delete another user's client: the request is answered 403
	///		with the access message and the client is still there, unchanged and active, for its
	///		owner.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Delete_WhenClientBelongsToDifferentOwner_Returns403Forbidden()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var ownerClient = await CreateAuthenticatedClientAsync(
			"delete-owner-a",
			suffix);
		var otherClient = await CreateAuthenticatedClientAsync(
			"delete-owner-b",
			suffix);
		var registration = await RegisterClientAsync(ownerClient);

		// Act
		var response = await otherClient.DeleteAsync(
			$"/api/clients/{registration.ClientId}",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		body.GetProperty("message").GetString().Should().Be("You do not have access to this client.");
		var getResponse = await ownerClient.GetAsync(
			$"/api/clients/{registration.ClientId}",
			TestCancellationToken);
		getResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		var client = await getResponse.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		client.GetProperty("isActive").GetBoolean().Should().BeTrue();
	}

	/// <summary>
	///		Verifies that deleting a client id that does not exist answers 404 with the not-found
	///		message.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Delete_WhenClientNotFound_Returns404NotFound()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await CreateAuthenticatedClientAsync(
			"delete-notfound",
			suffix);

		// Act
		var response = await httpClient.DeleteAsync(
			$"/api/clients/{Guid.NewGuid()}",
			TestCancellationToken);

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
	public async Task Delete_WhenUnauthenticated_Returns401Unauthorized()
	{
		// Arrange
		var httpClient = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false
		});

		// Act
		var response = await httpClient.DeleteAsync(
			$"/api/clients/{Guid.NewGuid()}",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
	}

	/// <summary>
	///		Verifies that a client deactivated, reactivated and deactivated again can be deleted,
	///		after which it is no longer listed.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Delete_AfterDeactivateReactivateDeactivate_RemovesClientFromList()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await CreateAuthenticatedClientAsync(
			"delete-cycle",
			suffix);
		var registration = await RegisterClientAsync(httpClient);
		await PostLifecycleAsync(
			httpClient,
			registration.ClientId,
			"deactivate");
		await PostLifecycleAsync(
			httpClient,
			registration.ClientId,
			"reactivate");
		await PostLifecycleAsync(
			httpClient,
			registration.ClientId,
			"deactivate");

		// Act
		var response = await httpClient.DeleteAsync(
			$"/api/clients/{registration.ClientId}",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.NoContent);
		var listedClientIds = await GetListedClientIdsAsync(httpClient);
		listedClientIds.Should().NotContain(registration.ClientId);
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

	private async Task PostLifecycleAsync(
		HttpClient httpClient,
		Guid clientId,
		string action)
	{
		using var request = new HttpRequestMessage(
			HttpMethod.Post,
			$"/api/clients/{clientId}/{action}");
		request.Headers.Add(
			RequestedWithHeaderName,
			RequestedWithHeaderValue);

		var response = await httpClient.SendAsync(
			request,
			TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.NoContent);
	}

	private async Task<List<Guid>> GetListedClientIdsAsync(HttpClient httpClient)
	{
		var response = await httpClient.GetAsync(
			"/api/clients",
			TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.OK);
		var clients = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);

		return clients.EnumerateArray()
			.Select(client =>
				client.GetProperty("clientId").GetGuid())
			.ToList();
	}
}
