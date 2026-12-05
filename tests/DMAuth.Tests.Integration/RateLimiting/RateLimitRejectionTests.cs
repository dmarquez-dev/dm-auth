using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;

namespace DMAuth.Tests.Integration.RateLimiting;

/// <summary>
///		Integration tests for the 429 response a rate-limited request receives: its
///		<c>Retry-After</c> header and its CORS headers. Each test builds and disposes its own host,
///		with a login limit of one request per hour.
/// </summary>
public class RateLimitRejectionTests
	: IntegrationTestBase
{
	private const string SpaOrigin = "http://localhost:5173";

	[Fact]
	public async Task LoginAsync_WhenAnswered429_ReturnsOneRetryAfterValueOfWholeSecondsWithinTheWindow()
	{
		// Arrange
		using var baseFactory = new IntegrationTestFactory();
		using var factory = RateLimitingTestHost.Create(
			baseFactory,
			new Dictionary<string, string>
			{
				["RateLimiting:Login:PermitLimit"] = "1",
				["RateLimiting:Login:WindowSeconds"] = "3600",
			});
		var client = factory.CreateClient();
		var loginBody = new { email = "retry-after@example.com", password = "Wrong1!pass" };

		await client.PostAsJsonAsync(
			"/api/users/login",
			loginBody,
			TestCancellationToken);

		// Act
		var response = await client.PostAsJsonAsync(
			"/api/users/login",
			loginBody,
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
		response.Headers.TryGetValues("Retry-After", out var retryAfterValues).Should().BeTrue();
		retryAfterValues.Should().ContainSingle()
			.Which.Should().MatchRegex("^[0-9]+$");
		int.Parse(retryAfterValues!.Single(), CultureInfo.InvariantCulture)
			.Should().BeInRange(1, 3600);
	}

	[Fact]
	public async Task LoginAsync_WhenAnswered429ToAllowedOrigin_ReturnsAccessControlAllowOriginForThatOrigin()
	{
		// Arrange
		using var baseFactory = new IntegrationTestFactory();
		using var factory = RateLimitingTestHost.Create(
			baseFactory,
			new Dictionary<string, string>
			{
				["RateLimiting:Login:PermitLimit"] = "1",
				["RateLimiting:Login:WindowSeconds"] = "3600",
			});
		var client = factory.CreateClient();
		var loginBody = new { email = "cors-limit@example.com", password = "Wrong1!pass" };

		using var firstRequest = new HttpRequestMessage(HttpMethod.Post, "/api/users/login")
		{
			Content = JsonContent.Create(loginBody),
		};
		firstRequest.Headers.Add("Origin", SpaOrigin);
		await client.SendAsync(
			firstRequest,
			TestCancellationToken);

		using var secondRequest = new HttpRequestMessage(HttpMethod.Post, "/api/users/login")
		{
			Content = JsonContent.Create(loginBody),
		};
		secondRequest.Headers.Add("Origin", SpaOrigin);

		// Act
		var response = await client.SendAsync(
			secondRequest,
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
		response.Headers.TryGetValues("Access-Control-Allow-Origin", out var allowedOrigins).Should().BeTrue();
		allowedOrigins.Should().ContainSingle()
			.Which.Should().Be(SpaOrigin);
	}
}
