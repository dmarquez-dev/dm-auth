using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;

namespace DMAuth.Tests.Integration.RateLimiting;

/// <summary>
///		Integration tests for the per-account login limit on POST /api/users/login: which attempts
///		it counts, how it keys an email address, and the 429 it answers with. Each test builds and
///		disposes its own host, lowers only the per-account limit, on a one-hour window so no window
///		boundary falls inside a test, and sends each login from its own client address through
///		<see cref="RemoteAddressStartupFilter"/>, so the per-IP limit plays no part.
/// </summary>
public class LoginAccountRateLimitFilterTests
	: IntegrationTestBase
{
	private const string SpaOrigin = "http://localhost:5173";

	private const string WrongPassword = "Wrong1!pass";

	[Fact]
	public async Task LoginAsync_WithOneEmailFromThreeAddressesAndAccountPermitLimitOfTwo_RejectsOnlyTheThirdWith429()
	{
		// Arrange
		using var baseFactory = new IntegrationTestFactory();
		using var factory = RateLimitingTestHost.Create(
			baseFactory,
			new Dictionary<string, string>
			{
				["RateLimiting:LoginAccount:PermitLimit"] = "2",
				["RateLimiting:LoginAccount:WindowSeconds"] = "3600",
			});
		var client = factory.CreateClient();
		var email = "account-limit@example.com";
		await RegisterAsync(
			client,
			email,
			"Secure1!");

		// Act
		var firstStatus = await SendLoginAsync(client, email, WrongPassword, "203.0.113.1");
		var secondStatus = await SendLoginAsync(client, email, WrongPassword, "203.0.113.2");
		var thirdStatus = await SendLoginAsync(client, email, WrongPassword, "203.0.113.3");

		// Assert
		firstStatus.Should().NotBe(HttpStatusCode.TooManyRequests);
		secondStatus.Should().NotBe(HttpStatusCode.TooManyRequests);
		thirdStatus.Should().Be(HttpStatusCode.TooManyRequests);
	}

	[Fact]
	public async Task LoginAsync_WithEmailsDifferingOnlyInCaseAndAccountPermitLimitOfTwo_RejectsTheThirdWith429()
	{
		// Arrange
		using var baseFactory = new IntegrationTestFactory();
		using var factory = RateLimitingTestHost.Create(
			baseFactory,
			new Dictionary<string, string>
			{
				["RateLimiting:LoginAccount:PermitLimit"] = "2",
				["RateLimiting:LoginAccount:WindowSeconds"] = "3600",
			});
		var client = factory.CreateClient();

		// Act
		var firstStatus = await SendLoginAsync(client, "case-fold@example.com", WrongPassword, "203.0.113.1");
		var secondStatus = await SendLoginAsync(client, "Case-Fold@Example.com", WrongPassword, "203.0.113.2");
		var thirdStatus = await SendLoginAsync(client, "CASE-FOLD@EXAMPLE.COM", WrongPassword, "203.0.113.3");

		// Assert
		firstStatus.Should().NotBe(HttpStatusCode.TooManyRequests);
		secondStatus.Should().NotBe(HttpStatusCode.TooManyRequests);
		thirdStatus.Should().Be(HttpStatusCode.TooManyRequests);
	}

	[Fact]
	public async Task LoginAsync_WithEmailsDifferingOnlyInSurroundingWhitespaceAndAccountPermitLimitOfTwo_RejectsTheThirdWith429()
	{
		// Arrange
		using var baseFactory = new IntegrationTestFactory();
		using var factory = RateLimitingTestHost.Create(
			baseFactory,
			new Dictionary<string, string>
			{
				["RateLimiting:LoginAccount:PermitLimit"] = "2",
				["RateLimiting:LoginAccount:WindowSeconds"] = "3600",
			});
		var client = factory.CreateClient();

		// Act
		var firstStatus = await SendLoginAsync(client, "trim@example.com", WrongPassword, "203.0.113.1");
		var secondStatus = await SendLoginAsync(client, " trim@example.com", WrongPassword, "203.0.113.2");
		var thirdStatus = await SendLoginAsync(client, "trim@example.com  ", WrongPassword, "203.0.113.3");

		// Assert
		firstStatus.Should().NotBe(HttpStatusCode.TooManyRequests);
		secondStatus.Should().NotBe(HttpStatusCode.TooManyRequests);
		thirdStatus.Should().Be(HttpStatusCode.TooManyRequests);
	}

	[Fact]
	public async Task LoginAsync_WithTwoEmailsTwiceEachAndAccountPermitLimitOfTwo_RejectsNone()
	{
		// Arrange
		using var baseFactory = new IntegrationTestFactory();
		using var factory = RateLimitingTestHost.Create(
			baseFactory,
			new Dictionary<string, string>
			{
				["RateLimiting:LoginAccount:PermitLimit"] = "2",
				["RateLimiting:LoginAccount:WindowSeconds"] = "3600",
			});
		var client = factory.CreateClient();

		// Act
		var firstEmailFirstStatus = await SendLoginAsync(client, "first-account@example.com", WrongPassword, "203.0.113.1");
		var secondEmailFirstStatus = await SendLoginAsync(client, "second-account@example.com", WrongPassword, "203.0.113.2");
		var firstEmailSecondStatus = await SendLoginAsync(client, "first-account@example.com", WrongPassword, "203.0.113.3");
		var secondEmailSecondStatus = await SendLoginAsync(client, "second-account@example.com", WrongPassword, "203.0.113.4");

		// Assert
		firstEmailFirstStatus.Should().NotBe(HttpStatusCode.TooManyRequests);
		secondEmailFirstStatus.Should().NotBe(HttpStatusCode.TooManyRequests);
		firstEmailSecondStatus.Should().NotBe(HttpStatusCode.TooManyRequests);
		secondEmailSecondStatus.Should().NotBe(HttpStatusCode.TooManyRequests);
	}

	[Fact]
	public async Task LoginAsync_WithCorrectPasswordThreeTimesAndAccountPermitLimitOfTwo_ReturnsOkTwiceThen429()
	{
		// Arrange
		using var baseFactory = new IntegrationTestFactory();
		using var factory = RateLimitingTestHost.Create(
			baseFactory,
			new Dictionary<string, string>
			{
				["RateLimiting:LoginAccount:PermitLimit"] = "2",
				["RateLimiting:LoginAccount:WindowSeconds"] = "3600",
			});
		var client = factory.CreateClient();
		var email = "correct-password@example.com";
		var password = "Secure1!";
		await RegisterAsync(
			client,
			email,
			password);

		// Act
		var firstStatus = await SendLoginAsync(client, email, password, "203.0.113.1");
		var secondStatus = await SendLoginAsync(client, email, password, "203.0.113.2");
		var thirdStatus = await SendLoginAsync(client, email, password, "203.0.113.3");

		// Assert
		firstStatus.Should().Be(HttpStatusCode.OK);
		secondStatus.Should().Be(HttpStatusCode.OK);
		thirdStatus.Should().Be(HttpStatusCode.TooManyRequests);
	}

	[Fact]
	public async Task LoginAsync_WhenAnswered429ByAccountLimit_ReturnsOneRetryAfterValueOfWholeSecondsWithinTheWindow()
	{
		// Arrange
		using var baseFactory = new IntegrationTestFactory();
		using var factory = RateLimitingTestHost.Create(
			baseFactory,
			new Dictionary<string, string>
			{
				["RateLimiting:LoginAccount:PermitLimit"] = "1",
				["RateLimiting:LoginAccount:WindowSeconds"] = "3600",
			});
		var client = factory.CreateClient();
		var email = "account-retry-after@example.com";

		await SendLoginAsync(client, email, WrongPassword, "203.0.113.1");

		// Act
		using var response = await SendLoginRequestAsync(client, email, WrongPassword, "203.0.113.2");

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
		response.Headers.TryGetValues("Retry-After", out var retryAfterValues).Should().BeTrue();
		retryAfterValues.Should().ContainSingle()
			.Which.Should().MatchRegex("^[0-9]+$");
		int.Parse(retryAfterValues!.Single(), CultureInfo.InvariantCulture)
			.Should().BeInRange(1, 3600);
	}

	[Fact]
	public async Task LoginAsync_WhenAnswered429ByAccountLimit_ReturnsAnEmptyBody()
	{
		// Arrange
		using var baseFactory = new IntegrationTestFactory();
		using var factory = RateLimitingTestHost.Create(
			baseFactory,
			new Dictionary<string, string>
			{
				["RateLimiting:LoginAccount:PermitLimit"] = "1",
				["RateLimiting:LoginAccount:WindowSeconds"] = "3600",
			});
		var client = factory.CreateClient();
		var email = "account-empty-body@example.com";

		await SendLoginAsync(client, email, WrongPassword, "203.0.113.1");

		// Act
		using var response = await SendLoginRequestAsync(client, email, WrongPassword, "203.0.113.2");
		var body = await response.Content.ReadAsStringAsync(TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
		body.Should().BeEmpty();
	}

	[Fact]
	public async Task LoginAsync_WhenAnswered429ByAccountLimitToAllowedOrigin_ReturnsAccessControlAllowOriginForThatOrigin()
	{
		// Arrange
		using var baseFactory = new IntegrationTestFactory();
		using var factory = RateLimitingTestHost.Create(
			baseFactory,
			new Dictionary<string, string>
			{
				["RateLimiting:LoginAccount:PermitLimit"] = "1",
				["RateLimiting:LoginAccount:WindowSeconds"] = "3600",
			});
		var client = factory.CreateClient();
		var email = "account-cors@example.com";

		await SendLoginAsync(client, email, WrongPassword, "203.0.113.1", SpaOrigin);

		// Act
		using var response = await SendLoginRequestAsync(client, email, WrongPassword, "203.0.113.2", SpaOrigin);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
		response.Headers.TryGetValues("Access-Control-Allow-Origin", out var allowedOrigins).Should().BeTrue();
		allowedOrigins.Should().ContainSingle()
			.Which.Should().Be(SpaOrigin);
	}

	[Fact]
	public async Task LoginAsync_WithZeroWidthSpaceEmailThreeTimesAndAccountPermitLimitOfOne_ReturnsBadRequestEachTime()
	{
		// Arrange
		using var baseFactory = new IntegrationTestFactory();
		using var factory = RateLimitingTestHost.Create(
			baseFactory,
			new Dictionary<string, string>
			{
				["RateLimiting:LoginAccount:PermitLimit"] = "1",
				["RateLimiting:LoginAccount:WindowSeconds"] = "3600",
			});
		var client = factory.CreateClient();
		var email = "zero-width​@example.com";

		// Act
		var firstStatus = await SendLoginAsync(client, email, WrongPassword, "203.0.113.1");
		var secondStatus = await SendLoginAsync(client, email, WrongPassword, "203.0.113.2");
		var thirdStatus = await SendLoginAsync(client, email, WrongPassword, "203.0.113.3");

		// Assert
		firstStatus.Should().Be(HttpStatusCode.BadRequest);
		secondStatus.Should().Be(HttpStatusCode.BadRequest);
		thirdStatus.Should().Be(HttpStatusCode.BadRequest);
	}

	[Fact]
	public async Task LoginAsync_WithZeroWidthSpaceVariantOfRegisteredEmailAndAccountPermitLimitOfTwo_Returns400AndTakesNoAccountPermit()
	{
		// Arrange
		using var baseFactory = new IntegrationTestFactory();
		using var factory = RateLimitingTestHost.Create(
			baseFactory,
			new Dictionary<string, string>
			{
				["RateLimiting:LoginAccount:PermitLimit"] = "2",
				["RateLimiting:LoginAccount:WindowSeconds"] = "3600",
			});
		var client = factory.CreateClient();
		var email = "zero-width-variant@example.com";
		var variantEmail = "zero-width-variant​@example.com";
		var password = "Secure1!";
		await RegisterAsync(
			client,
			email,
			password);

		// Act
		var firstOriginalStatus = await SendLoginAsync(client, email, password, "203.0.113.1");
		var variantStatus = await SendLoginAsync(client, variantEmail, password, "203.0.113.2");
		var secondOriginalStatus = await SendLoginAsync(client, email, password, "203.0.113.3");
		var thirdOriginalStatus = await SendLoginAsync(client, email, password, "203.0.113.4");

		// Assert
		firstOriginalStatus.Should().NotBe(HttpStatusCode.TooManyRequests);
		variantStatus.Should().Be(HttpStatusCode.BadRequest);
		secondOriginalStatus.Should().NotBe(HttpStatusCode.TooManyRequests);
		thirdOriginalStatus.Should().Be(HttpStatusCode.TooManyRequests);
	}

	private async Task RegisterAsync(
		HttpClient client,
		string email,
		string password)
	{
		var username = email.Split('@')[0];

		using var response = await client.PostAsJsonAsync(
			"/api/users/register",
			new { email, username, password, displayName = "Account Limit User" },
			TestCancellationToken);

		response.IsSuccessStatusCode.Should().BeTrue();
	}

	private async Task<HttpStatusCode> SendLoginAsync(
		HttpClient client,
		string email,
		string password,
		string remoteAddress,
		string? origin = null)
	{
		using var response = await SendLoginRequestAsync(
			client,
			email,
			password,
			remoteAddress,
			origin);

		return response.StatusCode;
	}

	private async Task<HttpResponseMessage> SendLoginRequestAsync(
		HttpClient client,
		string email,
		string password,
		string remoteAddress,
		string? origin = null)
	{
		using var request = new HttpRequestMessage(HttpMethod.Post, "/api/users/login")
		{
			Content = JsonContent.Create(new { email, password }),
		};
		request.Headers.Add(RemoteAddressStartupFilter.HeaderName, remoteAddress);

		if (origin is not null)
		{
			request.Headers.Add("Origin", origin);
		}

		return await client.SendAsync(
			request,
			TestCancellationToken);
	}
}
