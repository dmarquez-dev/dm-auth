using System.Net;
using System.Net.Http.Json;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;

namespace DMAuth.Tests.Integration.RateLimiting;

/// <summary>
///		Integration tests for the per-endpoint rate limits on the anonymous credential endpoints,
///		and for an endpoint that carries no limit. Each test builds and disposes its own host, and
///		every limit a test lowers has a one-hour window, so no window boundary falls inside a test.
/// </summary>
public class EndpointRateLimitingTests
	: IntegrationTestBase
{
	[Fact]
	public async Task LoginAsync_WithThreeRequestsAndPermitLimitOfTwo_RejectsOnlyTheThirdWith429()
	{
		// Arrange
		using var baseFactory = new IntegrationTestFactory();
		using var factory = RateLimitingTestHost.Create(
			baseFactory,
			new Dictionary<string, string>
			{
				["RateLimiting:Login:PermitLimit"] = "2",
				["RateLimiting:Login:WindowSeconds"] = "3600",
			});
		var client = factory.CreateClient();
		var statusCodes = new List<HttpStatusCode>();

		// Act
		for (var attempt = 0; attempt < 3; attempt++)
		{
			var response = await client.PostAsJsonAsync(
				"/api/users/login",
				new { email = "login-limit@example.com", password = "Wrong1!pass" },
				TestCancellationToken);

			statusCodes.Add(response.StatusCode);
		}

		// Assert
		statusCodes[0].Should().NotBe(HttpStatusCode.TooManyRequests);
		statusCodes[1].Should().NotBe(HttpStatusCode.TooManyRequests);
		statusCodes[2].Should().Be(HttpStatusCode.TooManyRequests);
	}

	[Fact]
	public async Task RegisterAsync_WithThreeRequestsAndPermitLimitOfTwo_RejectsOnlyTheThirdWith429()
	{
		// Arrange
		using var baseFactory = new IntegrationTestFactory();
		using var factory = RateLimitingTestHost.Create(
			baseFactory,
			new Dictionary<string, string>
			{
				["RateLimiting:Register:PermitLimit"] = "2",
				["RateLimiting:Register:WindowSeconds"] = "3600",
			});
		var client = factory.CreateClient();
		var statusCodes = new List<HttpStatusCode>();

		// Act
		for (var attempt = 0; attempt < 3; attempt++)
		{
			var response = await client.PostAsJsonAsync(
				"/api/users/register",
				new
				{
					email = $"register-limit-{attempt}@example.com",
					username = $"registerlimit{attempt}",
					password = "Secure1!",
					displayName = "Register Limit",
				},
				TestCancellationToken);

			statusCodes.Add(response.StatusCode);
		}

		// Assert
		statusCodes[0].Should().NotBe(HttpStatusCode.TooManyRequests);
		statusCodes[1].Should().NotBe(HttpStatusCode.TooManyRequests);
		statusCodes[2].Should().Be(HttpStatusCode.TooManyRequests);
	}

	[Fact]
	public async Task TokenAsync_WithThreeRequestsAndPermitLimitOfTwo_RejectsOnlyTheThirdWith429()
	{
		// Arrange
		using var baseFactory = new IntegrationTestFactory();
		using var factory = RateLimitingTestHost.Create(
			baseFactory,
			new Dictionary<string, string>
			{
				["RateLimiting:Token:PermitLimit"] = "2",
				["RateLimiting:Token:WindowSeconds"] = "3600",
			});
		var client = factory.CreateClient();
		var statusCodes = new List<HttpStatusCode>();

		// Act
		for (var attempt = 0; attempt < 3; attempt++)
		{
			using var form = new FormUrlEncodedContent(new Dictionary<string, string>
			{
				["grant_type"] = "authorization_code",
				["code"] = "not-a-code",
				["client_id"] = "unknown-client",
			});

			var response = await client.PostAsync(
				"/connect/token",
				form,
				TestCancellationToken);

			statusCodes.Add(response.StatusCode);
		}

		// Assert
		statusCodes[0].Should().NotBe(HttpStatusCode.TooManyRequests);
		statusCodes[1].Should().NotBe(HttpStatusCode.TooManyRequests);
		statusCodes[2].Should().Be(HttpStatusCode.TooManyRequests);
	}

	[Fact]
	public async Task RevokeTokenAsync_WithThreeRequestsAndPermitLimitOfTwo_RejectsOnlyTheThirdWith429()
	{
		// Arrange
		using var baseFactory = new IntegrationTestFactory();
		using var factory = RateLimitingTestHost.Create(
			baseFactory,
			new Dictionary<string, string>
			{
				["RateLimiting:Revoke:PermitLimit"] = "2",
				["RateLimiting:Revoke:WindowSeconds"] = "3600",
			});
		var client = factory.CreateClient();
		var statusCodes = new List<HttpStatusCode>();

		// Act
		for (var attempt = 0; attempt < 3; attempt++)
		{
			using var form = new FormUrlEncodedContent(new Dictionary<string, string>
			{
				["token"] = "not-a-token",
				["client_id"] = "unknown-client",
			});

			var response = await client.PostAsync(
				"/connect/revoke",
				form,
				TestCancellationToken);

			statusCodes.Add(response.StatusCode);
		}

		// Assert
		statusCodes[0].Should().NotBe(HttpStatusCode.TooManyRequests);
		statusCodes[1].Should().NotBe(HttpStatusCode.TooManyRequests);
		statusCodes[2].Should().Be(HttpStatusCode.TooManyRequests);
	}

	[Fact]
	public async Task GetConfiguration_AfterLoginIsAnswered429_Returns200ForFiveConsecutiveRequests()
	{
		// Arrange
		using var baseFactory = new IntegrationTestFactory();
		using var factory = RateLimitingTestHost.Create(
			baseFactory,
			new Dictionary<string, string>
			{
				["RateLimiting:Login:PermitLimit"] = "1",
				["RateLimiting:Login:WindowSeconds"] = "3600",
				["RateLimiting:Register:PermitLimit"] = "1",
				["RateLimiting:Register:WindowSeconds"] = "3600",
				["RateLimiting:Token:PermitLimit"] = "1",
				["RateLimiting:Token:WindowSeconds"] = "3600",
				["RateLimiting:Revoke:PermitLimit"] = "1",
				["RateLimiting:Revoke:WindowSeconds"] = "3600",
			});
		var client = factory.CreateClient();
		var loginStatusCodes = new List<HttpStatusCode>();

		for (var attempt = 0; attempt < 2; attempt++)
		{
			var loginResponse = await client.PostAsJsonAsync(
				"/api/users/login",
				new { email = "discovery-limit@example.com", password = "Wrong1!pass" },
				TestCancellationToken);

			loginStatusCodes.Add(loginResponse.StatusCode);
		}

		var discoveryStatusCodes = new List<HttpStatusCode>();

		// Act
		for (var attempt = 0; attempt < 5; attempt++)
		{
			var response = await client.GetAsync(
				"/.well-known/openid-configuration",
				TestCancellationToken);

			discoveryStatusCodes.Add(response.StatusCode);
		}

		// Assert
		loginStatusCodes[1].Should().Be(HttpStatusCode.TooManyRequests);
		discoveryStatusCodes.Should().HaveCount(5)
			.And.AllSatisfy(statusCode =>
				statusCode.Should().Be(HttpStatusCode.OK));
	}
}
