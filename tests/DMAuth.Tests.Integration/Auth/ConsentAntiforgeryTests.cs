using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace DMAuth.Tests.Integration.Auth;

/// <summary>
///		Integration tests for GET /connect/consent/antiforgery.
/// </summary>
public class ConsentAntiforgeryTests(IntegrationTestFactory factory)
	: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	[Fact]
	public async Task GetConsentAntiforgeryToken_WhenAuthenticated_Returns200WithFieldNameAndToken()
	{
		// Arrange
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var httpClient = await factory.CreateAuthenticatedClientAsync(
			$"xsrfok-{suffix}@example.com",
			$"xsrfok-{suffix}",
			cancellationToken: TestCancellationToken);

		// Act
		var response = await httpClient.GetAsync("/connect/consent/antiforgery", TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		body.GetProperty("fieldName").GetString().Should().Be("__RequestVerificationToken");
		body.GetProperty("token").ValueKind.Should().Be(JsonValueKind.String);
		body.GetProperty("token").GetString().Should().NotBeNullOrEmpty();
	}

	[Fact]
	public async Task GetConsentAntiforgeryToken_WhenUnauthenticated_Returns401Unauthorized()
	{
		// Arrange
		var httpClient = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false
		});

		// Act
		var response = await httpClient.GetAsync("/connect/consent/antiforgery", TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
	}

	[Fact]
	public async Task GetConsentAntiforgeryToken_OverHttps_SetsSecureSameSiteNoneHttpOnlyCookie()
	{
		// Arrange
		const string password = "Secure1!";
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var email = $"xsrfcookie-{suffix}@example.com";

		var httpClient = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false,
			BaseAddress = new Uri("https://localhost")
		});

		await httpClient.PostAsJsonAsync(
			"/api/users/register",
			new { email, username = $"xsrfcookie-{suffix}", password, displayName = "Test User" },
			TestCancellationToken);

		await httpClient.PostAsJsonAsync(
			"/api/users/login",
			new { email, password },
			TestCancellationToken);

		// Act
		var response = await httpClient.GetAsync("/connect/consent/antiforgery", TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		var antiforgeryCookie = response.Headers
			.GetValues("Set-Cookie")
			.Should()
			.ContainSingle(header =>
				header.StartsWith("dm_auth_antiforgery=", StringComparison.Ordinal))
			.Subject;
		var attributes = antiforgeryCookie
			.Split(';')
			.Skip(1)
			.Select(attribute =>
				attribute.Trim().ToLowerInvariant());
		attributes.Should().Contain(["secure", "samesite=none", "httponly"]);
	}
}
