using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DMAuth.Application.Features.Clients.Register;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using FluentAssertions.Execution;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Net.Http.Headers;

namespace DMAuth.Tests.Integration.Users;

/// <summary>
///		Integration tests for POST /api/users/me/delete, which permanently deletes the signed-in
///		user's account and the clients it owns, then signs the session out.
///		These tests run on the in-memory provider, so they do not assert the relational cascade that
///		removes the consents, authorization codes and refresh tokens of the user and its clients.
/// </summary>
/// <param name="factory">
///		The test server fixture shared by the tests of this class.
/// </param>
public class DeleteUserAccountTests(
	IntegrationTestFactory factory)
		: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	private const string DeleteAccountPath = "/api/users/me/delete";
	private const string Password = "Secure1!";
	private const string SessionCookieName = "dm_auth_session";

	/// <summary>
	///		Verifies that deleting the account with the correct password answers 204 and carries a
	///		Set-Cookie header that expires the session cookie.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task DeleteAccount_WithCorrectPassword_Returns204AndExpiresSessionCookie()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await CreateAuthenticatedClientAsync(
			"delacct-cookie",
			suffix);

		// Act
		var response = await httpClient.PostAsJsonAsync(
			DeleteAccountPath,
			new { currentPassword = Password },
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.NoContent);
		response.Headers.TryGetValues(
			HeaderNames.SetCookie,
			out var setCookieValues)
			.Should().BeTrue();
		var sessionCookie = SetCookieHeaderValue.ParseList(setCookieValues!.ToList())
			.Should().ContainSingle(cookie =>
				cookie.Name.Value == SessionCookieName)
			.Subject;
		sessionCookie.Expires.Should().NotBeNull();
		sessionCookie.Expires!.Value.Should().BeBefore(DateTimeOffset.UtcNow);
	}

	/// <summary>
	///		Verifies that after the account is deleted from one session, a second session of the same
	///		user is rejected: its profile request answers 401 and carries a Set-Cookie header that
	///		expires that session's cookie.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task DeleteAccount_WithCorrectPassword_RejectsOtherSessionWith401AndExpiresItsCookie()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var email = $"delacct-other-session-{suffix}@example.com";
		var deletingClient = await factory.CreateAuthenticatedClientAsync(
			email,
			$"delacct-other-session-{suffix}",
			cancellationToken: TestCancellationToken);
		var otherSessionClient = CreateAnonymousClient();
		var loginResponse = await otherSessionClient.PostAsJsonAsync(
			"/api/users/login",
			new { email, password = Password },
			TestCancellationToken);
		loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		var deleteResponse = await deletingClient.PostAsJsonAsync(
			DeleteAccountPath,
			new { currentPassword = Password },
			TestCancellationToken);
		deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

		// Act
		var response = await otherSessionClient.GetAsync(
			"/api/users/me",
			TestCancellationToken);

		// Assert
		var setCookieValues = response.Headers.TryGetValues(
			HeaderNames.SetCookie,
			out var values)
				? values.ToList()
				: [];
		using (new AssertionScope())
		{
			response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
			SetCookieHeaderValue.ParseList(setCookieValues)
				.Should().ContainSingle(cookie =>
					cookie.Name.Value == SessionCookieName
						&& cookie.Expires.HasValue
						&& cookie.Expires.Value < DateTimeOffset.UtcNow);
		}
	}

	/// <summary>
	///		Verifies that after the account is deleted, signing in again with the same credentials
	///		answers 401.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task DeleteAccount_WithCorrectPassword_PreventsSignInAgain()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var email = $"delacct-signin-{suffix}@example.com";
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			email,
			$"delacct-signin-{suffix}",
			cancellationToken: TestCancellationToken);

		// Act
		var response = await httpClient.PostAsJsonAsync(
			DeleteAccountPath,
			new { currentPassword = Password },
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.NoContent);
		var anonymousClient = CreateAnonymousClient();
		var loginResponse = await anonymousClient.PostAsJsonAsync(
			"/api/users/login",
			new { email, password = Password },
			TestCancellationToken);
		loginResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
	}

	/// <summary>
	///		Verifies that after the account is deleted, the client it registered is gone: another
	///		user's consent-screen lookup of its OAuth client id answers 404.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task DeleteAccount_WithCorrectPassword_RemovesOwnedClients()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await CreateAuthenticatedClientAsync(
			"delacct-owner",
			suffix);
		var otherClient = await CreateAuthenticatedClientAsync(
			"delacct-other",
			suffix);
		var registration = await RegisterClientAsync(
			httpClient,
			suffix);

		// Act
		var response = await httpClient.PostAsJsonAsync(
			DeleteAccountPath,
			new { currentPassword = Password },
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.NoContent);
		var consentClientResponse = await otherClient.GetAsync(
			$"/connect/consent/client?client_id={Uri.EscapeDataString(registration.OAuthClientId)}",
			TestCancellationToken);
		consentClientResponse.StatusCode.Should().Be(HttpStatusCode.NotFound);
	}

	/// <summary>
	///		Verifies that a wrong password answers 400 with the incorrect-password message and keeps
	///		the account: the same session still reads the profile and still lists the user's client.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task DeleteAccount_WithWrongPassword_Returns400AndKeepsAccount()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await CreateAuthenticatedClientAsync(
			"delacct-wrongpw",
			suffix);
		var registration = await RegisterClientAsync(
			httpClient,
			suffix);

		// Act
		var response = await httpClient.PostAsJsonAsync(
			DeleteAccountPath,
			new { currentPassword = "WrongPassword1!" },
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		body.GetProperty("message").GetString().Should().Be("Current password is incorrect.");
		var profileResponse = await httpClient.GetAsync(
			"/api/users/me",
			TestCancellationToken);
		profileResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		var listResponse = await httpClient.GetAsync(
			"/api/clients",
			TestCancellationToken);
		listResponse.StatusCode.Should().Be(HttpStatusCode.OK);
		var clients = await listResponse.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		clients.EnumerateArray()
			.Select(client =>
				client.GetProperty("clientId").GetGuid())
			.Should().Contain(registration.ClientId);
	}

	/// <summary>
	///		Verifies that an empty password is rejected by validation with 400.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task DeleteAccount_WithEmptyPassword_Returns400BadRequest()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await CreateAuthenticatedClientAsync(
			"delacct-empty",
			suffix);

		// Act
		var response = await httpClient.PostAsJsonAsync(
			DeleteAccountPath,
			new { currentPassword = string.Empty },
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
	}

	/// <summary>
	///		Verifies that a request without a session is answered 401.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task DeleteAccount_WhenUnauthenticated_Returns401Unauthorized()
	{
		// Arrange
		var httpClient = CreateAnonymousClient();

		// Act
		var response = await httpClient.PostAsJsonAsync(
			DeleteAccountPath,
			new { currentPassword = Password },
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
	}

	private HttpClient CreateAnonymousClient() =>
		factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false
		});

	private async Task<HttpClient> CreateAuthenticatedClientAsync(
		string userNamePrefix,
		string suffix) =>
		await factory.CreateAuthenticatedClientAsync(
			$"{userNamePrefix}-{suffix}@example.com",
			$"{userNamePrefix}-{suffix}",
			cancellationToken: TestCancellationToken);

	private async Task<RegisterClientResponse> RegisterClientAsync(
		HttpClient httpClient,
		string suffix)
	{
		var response = await httpClient.PostAsJsonAsync(
			"/api/clients",
			new
			{
				clientName = $"Delete Account Client {suffix}",
				clientType = "Public",
				redirectUris = new[] { "https://example.com/callback" },
				allowedScopes = new[] { "openid" }
			},
			TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.Created);

		return (await response.Content.ReadFromJsonAsync<RegisterClientResponse>(TestCancellationToken))!;
	}
}
