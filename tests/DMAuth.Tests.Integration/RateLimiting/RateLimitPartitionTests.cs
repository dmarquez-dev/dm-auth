using System.Net;
using System.Net.Http.Json;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;

namespace DMAuth.Tests.Integration.RateLimiting;

/// <summary>
///		Integration tests for how the rate limiter partitions requests by client address. Each test
///		builds and disposes its own host, with a login limit of one request per hour, and sets each
///		request's client address through <see cref="RemoteAddressStartupFilter"/>.
/// </summary>
public class RateLimitPartitionTests
	: IntegrationTestBase
{
	[Fact]
	public async Task LoginAsync_WithAddressOverLimitThenAnotherAddress_RejectsOnlyTheFirstAddress()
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

		// Act
		var firstAddressFirstStatus = await SendLoginAsync(client, "203.0.113.10");
		var firstAddressSecondStatus = await SendLoginAsync(client, "203.0.113.10");
		var secondAddressFirstStatus = await SendLoginAsync(client, "203.0.113.20");

		// Assert
		firstAddressFirstStatus.Should().NotBe(HttpStatusCode.TooManyRequests);
		firstAddressSecondStatus.Should().Be(HttpStatusCode.TooManyRequests);
		secondAddressFirstStatus.Should().NotBe(HttpStatusCode.TooManyRequests);
	}

	[Fact]
	public async Task LoginAsync_WithNullRemoteAddress_LimitsRequestsInOneSharedPartition()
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

		// Act
		var firstStatus = await SendLoginAsync(client, RemoteAddressStartupFilter.NullAddress);
		var secondStatus = await SendLoginAsync(client, RemoteAddressStartupFilter.NullAddress);

		// Assert
		firstStatus.Should().NotBe(HttpStatusCode.TooManyRequests)
			.And.NotBe(HttpStatusCode.InternalServerError);
		secondStatus.Should().Be(HttpStatusCode.TooManyRequests);
	}

	private async Task<HttpStatusCode> SendLoginAsync(
		HttpClient client,
		string remoteAddress)
	{
		using var request = new HttpRequestMessage(HttpMethod.Post, "/api/users/login")
		{
			Content = JsonContent.Create(new { email = "partition@example.com", password = "Wrong1!pass" }),
		};
		request.Headers.Add(RemoteAddressStartupFilter.HeaderName, remoteAddress);

		var response = await client.SendAsync(
			request,
			TestCancellationToken);

		return response.StatusCode;
	}
}
