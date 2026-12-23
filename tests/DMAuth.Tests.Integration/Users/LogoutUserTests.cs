using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace DMAuth.Tests.Integration.Users;

/// <summary>
///		Integration tests for POST /api/users/logout.
/// </summary>
/// <param name="factory">
///		The test server fixture shared by the tests of this class.
/// </param>
public class LogoutUserTests(
	IntegrationTestFactory factory)
		: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	private const string RequestedWithHeaderName = "X-Requested-With";
	private const string RequestedWithHeaderValue = "XMLHttpRequest";

	/// <summary>
	///		Verifies that a signed-in client posting logout with the X-Requested-With header is
	///		answered 204.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Logout_WhenAuthenticated_Returns204NoContent()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var client = await CreateAuthenticatedClientAsync(
			"logout",
			suffix);
		using var request = new HttpRequestMessage(
			HttpMethod.Post,
			"/api/users/logout");
		request.Headers.Add(
			RequestedWithHeaderName,
			RequestedWithHeaderValue);

		// Act
		var response = await client.SendAsync(
			request,
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.NoContent);
	}

	/// <summary>
	///		Verifies that a signed-in client posting logout with the X-Requested-With header loses
	///		its session, so the same client can no longer read its profile.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Logout_WhenAuthenticated_EndsClientSession()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var client = await CreateAuthenticatedClientAsync(
			"logout-end",
			suffix);
		using var request = new HttpRequestMessage(
			HttpMethod.Post,
			"/api/users/logout");
		request.Headers.Add(
			RequestedWithHeaderName,
			RequestedWithHeaderValue);

		// Act
		var logoutResponse = await client.SendAsync(
			request,
			TestCancellationToken);
		var profileResponse = await client.GetAsync(
			"/api/users/me",
			TestCancellationToken);

		// Assert
		logoutResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);
		profileResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
	}

	/// <summary>
	///		Verifies that a signed-in client posting logout without the X-Requested-With header is
	///		answered 400 with the header message.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Logout_WithoutRequestedWithHeader_Returns400WithMessage()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var client = await CreateAuthenticatedClientAsync(
			"logout-noheader",
			suffix);

		// Act
		var response = await client.PostAsync(
			"/api/users/logout",
			null,
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		body.GetProperty("message").GetString().Should().Be("The X-Requested-With header is missing or invalid.");
	}

	/// <summary>
	///		Verifies that a logout refused for a missing X-Requested-With header leaves the session
	///		valid, so the same client still reads its profile.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Logout_WithoutRequestedWithHeader_LeavesSessionValid()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var client = await CreateAuthenticatedClientAsync(
			"logout-keep",
			suffix);
		await client.PostAsync(
			"/api/users/logout",
			null,
			TestCancellationToken);

		// Act
		var response = await client.GetAsync(
			"/api/users/me",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
	}

	[Fact]
	public async Task Logout_WhenUnauthenticated_Returns401Unauthorized()
	{
		var client = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false
		});

		var response = await client.PostAsync("/api/users/logout", null, TestCancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
	}

	private async Task<HttpClient> CreateAuthenticatedClientAsync(
		string userNamePrefix,
		string suffix) =>
		await factory.CreateAuthenticatedClientAsync(
			$"{userNamePrefix}-{suffix}@example.com",
			$"{userNamePrefix}-{suffix}",
			cancellationToken: TestCancellationToken);
}
