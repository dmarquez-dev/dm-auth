using System.Net;
using System.Net.Http.Json;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DMAuth.Tests.Integration.RateLimiting;

/// <summary>
///		Integration tests for the per-endpoint rate limits on the anonymous credential endpoints,
///		for the per-account limit shared by the signed-in endpoints that check the current
///		password, and for an endpoint that carries no limit. Each test builds and disposes its own
///		host, and every limit a test lowers has a one-hour window, so no window boundary falls
///		inside a test.
/// </summary>
public class EndpointRateLimitingTests
	: IntegrationTestBase
{
	/// <summary>
	///		The password every password-check test user registers with.
	/// </summary>
	private const string CurrentPassword = "Secure1!";

	/// <summary>
	///		The wrong current password every password-check request sends, so no request changes
	///		the password or deletes the account.
	/// </summary>
	private const string WrongCurrentPassword = "WrongPassword1!";

	/// <summary>
	///		The new password every change-password request sends. It passes validation, so each
	///		request reaches the current-password check.
	/// </summary>
	private const string NewPassword = "NewSecure2@";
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

	/// <summary>
	///		Verifies that, under a password-check limit of two, a signed-in user's first two
	///		wrong-current-password requests to change the password are answered 401 and the third
	///		is answered 429 with a <c>Retry-After</c> header.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task ChangePasswordAsync_WithThreeWrongPasswordsAndPermitLimitOfTwo_RejectsOnlyTheThirdWith429()
	{
		// Arrange
		using var baseFactory = new IntegrationTestFactory();
		using var factory = RateLimitingTestHost.Create(
			baseFactory,
			new Dictionary<string, string>
			{
				["RateLimiting:PasswordCheck:PermitLimit"] = "2",
				["RateLimiting:PasswordCheck:WindowSeconds"] = "3600",
			});
		var client = await CreateSignedInClientAsync(
			factory,
			"change-password-limit@example.com",
			"changepasswordlimit");
		var responses = new List<HttpResponseMessage>();

		// Act
		for (var attempt = 0; attempt < 3; attempt++)
		{
			responses.Add(await PostWrongPasswordChangeAsync(client));
		}

		// Assert
		responses[0].StatusCode.Should().Be(HttpStatusCode.Unauthorized);
		responses[1].StatusCode.Should().Be(HttpStatusCode.Unauthorized);
		responses[2].StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
		responses[2].Headers.RetryAfter.Should().NotBeNull();
	}

	/// <summary>
	///		Verifies that, under a password-check limit of two, a signed-in user's first two
	///		wrong-current-password requests to delete the account are answered 400, the status the
	///		delete endpoint gives a wrong current password, and the third is answered 429 with a
	///		<c>Retry-After</c> header.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task DeleteAccountAsync_WithThreeWrongPasswordsAndPermitLimitOfTwo_RejectsOnlyTheThirdWith429()
	{
		// Arrange
		using var baseFactory = new IntegrationTestFactory();
		using var factory = RateLimitingTestHost.Create(
			baseFactory,
			new Dictionary<string, string>
			{
				["RateLimiting:PasswordCheck:PermitLimit"] = "2",
				["RateLimiting:PasswordCheck:WindowSeconds"] = "3600",
			});
		var client = await CreateSignedInClientAsync(
			factory,
			"delete-account-limit@example.com",
			"deleteaccountlimit");
		var responses = new List<HttpResponseMessage>();

		// Act
		for (var attempt = 0; attempt < 3; attempt++)
		{
			responses.Add(await PostWrongPasswordDeleteAsync(client));
		}

		// Assert
		responses[0].StatusCode.Should().Be(HttpStatusCode.BadRequest);
		responses[1].StatusCode.Should().Be(HttpStatusCode.BadRequest);
		responses[2].StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
		responses[2].Headers.RetryAfter.Should().NotBeNull();
	}

	/// <summary>
	///		Verifies that change-password and delete share one password-check count per user:
	///		after two wrong-current-password requests to change the password, the same user's
	///		request to delete the account is answered 429 under a limit of two.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task DeleteAccountAsync_AfterTwoWrongPasswordChangesBySameUser_RejectsWith429()
	{
		// Arrange
		using var baseFactory = new IntegrationTestFactory();
		using var factory = RateLimitingTestHost.Create(
			baseFactory,
			new Dictionary<string, string>
			{
				["RateLimiting:PasswordCheck:PermitLimit"] = "2",
				["RateLimiting:PasswordCheck:WindowSeconds"] = "3600",
			});
		var client = await CreateSignedInClientAsync(
			factory,
			"shared-count-limit@example.com",
			"sharedcountlimit");
		var changePasswordResponses = new List<HttpResponseMessage>();

		for (var attempt = 0; attempt < 2; attempt++)
		{
			changePasswordResponses.Add(await PostWrongPasswordChangeAsync(client));
		}

		// Act
		var response = await PostWrongPasswordDeleteAsync(client);

		// Assert
		changePasswordResponses[0].StatusCode.Should().Be(HttpStatusCode.Unauthorized);
		changePasswordResponses[1].StatusCode.Should().Be(HttpStatusCode.Unauthorized);
		response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
	}

	/// <summary>
	///		Verifies that the password-check count is kept per signed-in user: after one user's
	///		two wrong-current-password requests under a limit of two, a second user's first request
	///		is not answered 429.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task ChangePasswordAsync_AfterAnotherUserUsesTheLimit_DoesNotRejectWith429()
	{
		// Arrange
		using var baseFactory = new IntegrationTestFactory();
		using var factory = RateLimitingTestHost.Create(
			baseFactory,
			new Dictionary<string, string>
			{
				["RateLimiting:PasswordCheck:PermitLimit"] = "2",
				["RateLimiting:PasswordCheck:WindowSeconds"] = "3600",
			});
		var firstUserClient = await CreateSignedInClientAsync(
			factory,
			"first-user-limit@example.com",
			"firstuserlimit");
		var secondUserClient = await CreateSignedInClientAsync(
			factory,
			"second-user-limit@example.com",
			"seconduserlimit");
		var firstUserResponses = new List<HttpResponseMessage>();

		for (var attempt = 0; attempt < 2; attempt++)
		{
			firstUserResponses.Add(await PostWrongPasswordChangeAsync(firstUserClient));
		}

		// Act
		var response = await PostWrongPasswordChangeAsync(secondUserClient);

		// Assert
		firstUserResponses[0].StatusCode.Should().Be(HttpStatusCode.Unauthorized);
		firstUserResponses[1].StatusCode.Should().Be(HttpStatusCode.Unauthorized);
		response.StatusCode.Should().NotBe(HttpStatusCode.TooManyRequests);
		response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
	}

	/// <summary>
	///		Registers a user on <paramref name="factory"/> and signs it in with a client of that
	///		host, asserting that both the registration and the login succeeded.
	/// </summary>
	/// <param name="factory">
	///		The test host whose database and rate limiters the user belongs to.
	/// </param>
	/// <param name="email">
	///		The email address of the user.
	/// </param>
	/// <param name="username">
	///		The username of the user.
	/// </param>
	/// <returns>
	///		A client whose cookie container holds the user's session.
	/// </returns>
	private async Task<HttpClient> CreateSignedInClientAsync(
		WebApplicationFactory<Program> factory,
		string email,
		string username)
	{
		var client = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false,
		});

		var registerResponse = await client.PostAsJsonAsync(
			"/api/users/register",
			new { email, username, password = CurrentPassword, displayName = "Password Check" },
			TestCancellationToken);
		var loginResponse = await client.PostAsJsonAsync(
			"/api/users/login",
			new { email, password = CurrentPassword },
			TestCancellationToken);

		registerResponse.StatusCode.Should().Be(HttpStatusCode.Created);
		loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);

		return client;
	}

	/// <summary>
	///		Sends a change-password request with a wrong current password.
	/// </summary>
	/// <param name="client">
	///		The signed-in client that sends the request.
	/// </param>
	/// <returns>
	///		The response to the request.
	/// </returns>
	private Task<HttpResponseMessage> PostWrongPasswordChangeAsync(HttpClient client) =>
		client.PostAsJsonAsync(
			"/api/users/me/change-password",
			new { currentPassword = WrongCurrentPassword, newPassword = NewPassword },
			TestCancellationToken);

	/// <summary>
	///		Sends a delete-account request with a wrong current password.
	/// </summary>
	/// <param name="client">
	///		The signed-in client that sends the request.
	/// </param>
	/// <returns>
	///		The response to the request.
	/// </returns>
	private Task<HttpResponseMessage> PostWrongPasswordDeleteAsync(HttpClient client) =>
		client.PostAsJsonAsync(
			"/api/users/me/delete",
			new { currentPassword = WrongCurrentPassword },
			TestCancellationToken);
}
