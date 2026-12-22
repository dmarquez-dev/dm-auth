using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DMAuth.AspNetCore;
using DMAuth.Tests.Integration.AspNetCore.Common;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.JsonWebTokens;

namespace DMAuth.Tests.Integration.AspNetCore;

/// <summary>
///		End-to-end tests of the session refresh the package runs on every request that
///		authenticates with the session cookie, against the DM Auth host in-process, with the
///		client-app host's clock moved past the saved <c>expires_at</c>.
/// </summary>
public class DmAuthSessionRefreshTests(IntegrationTestFactory factory)
	: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	/// <summary>
	///		The test host's access token lifetime in seconds: <c>AccessTokenExpiryMinutes</c> 15 in
	///		<see cref="IntegrationTestFactory"/>, answered as the refresh response's <c>expires_in</c>.
	/// </summary>
	private const int AccessTokenLifetimeSeconds = 900;

	[Fact]
	public async Task AuthenticatedRequest_WhenAccessTokenExpired_RefreshesAndStaysAuthenticated()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		var tokens = await host.GetSavedTokensAsync(TestCancellationToken);
		host.AdvanceClockPastExpiry(tokens);

		// Act
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		var refresh = host.Backchannel.Requests.Should().ContainSingle(request =>
			request.IsTokenRequest("refresh_token")).Subject;
		refresh.Form.Should().ContainKey("client_id")
			.WhoseValue.Should().Be(host.Account.OAuthClientId);
		refresh.Form.Should().ContainKey("client_secret")
			.WhoseValue.Should().Be(host.Account.ClientSecret);
		refresh.HasAuthorizationHeader.Should().BeFalse();
	}

	[Fact]
	public async Task AuthenticatedRequest_WhenAccessTokenExpired_SavesRotatedTokensAndExpiry()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		var before = await host.GetSavedTokensAsync(TestCancellationToken);
		host.AdvanceClockPastExpiry(before);

		// DM Auth stamps iat, nbf and exp in whole seconds from its own clock, and nothing else in
		// its access token varies between two issues for one grant, so a refresh within the second
		// the first token was issued answers a byte-identical access token. Wait, on that condition
		// and with a timeout, until DM Auth's clock (the process clock, it runs in-process) has
		// passed that second.
		var issuedAt = new JsonWebToken(before.AccessToken).IssuedAt;
		SpinWait.SpinUntil(
				() =>
					DateTime.UtcNow >= issuedAt.AddSeconds(1),
				TimeSpan.FromSeconds(5))
			.Should().BeTrue();

		// Act
		using var refreshing = await host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);
		var after = await host.GetSavedTokensAsync(TestCancellationToken);

		// Assert
		refreshing.StatusCode.Should().Be(HttpStatusCode.OK);
		after.RefreshToken.Should().NotBeNullOrEmpty().And.NotBe(before.RefreshToken);
		after.AccessToken.Should().NotBeNullOrEmpty().And.NotBe(before.AccessToken);
		DateTimeOffset.ParseExact(
				after.ExpiresAt!,
				"o",
				CultureInfo.InvariantCulture,
				DateTimeStyles.RoundtripKind)
			.Should().Be(host.Clock.GetUtcNow().AddSeconds(AccessTokenLifetimeSeconds));
	}

	[Fact]
	public async Task AuthenticatedRequest_AfterRefresh_DoesNotRefreshAgain()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		var tokens = await host.GetSavedTokensAsync(TestCancellationToken);
		host.AdvanceClockPastExpiry(tokens);
		using var refreshing = await host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);
		var refreshesBefore = CountRefreshRequests(host);

		// Act
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);

		// Assert
		refreshing.StatusCode.Should().Be(HttpStatusCode.OK);
		refreshesBefore.Should().Be(1);
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		CountRefreshRequests(host).Should().Be(refreshesBefore);
	}

	[Fact]
	public async Task AuthenticatedRequest_WhenAccessTokenNotExpired_DoesNotRefresh()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();

		// Act
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		CountRefreshRequests(host).Should().Be(0);
	}

	[Fact]
	public async Task AuthenticatedRequest_WhenRefreshTokenRevoked_IsUnauthenticated()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		var tokens = await RevokeSavedRefreshTokenAsync(host);
		host.AdvanceClockPastExpiry(tokens);

		// Act
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.AnonymousPath,
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		body.GetProperty("isAuthenticated").GetBoolean().Should().BeFalse();
	}

	[Fact]
	public async Task AuthenticatedRequest_WhenRefreshTokenRevoked_DeletesSessionCookie()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		var tokens = await RevokeSavedRefreshTokenAsync(host);
		host.AdvanceClockPastExpiry(tokens);

		// Act
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.AnonymousPath,
			TestCancellationToken);
		using var next = await host.GetAppAsync(
			ClientAppEndpoints.AnonymousPath,
			TestCancellationToken);

		// Assert
		SetCookieHeaders.Deletes(response, DmAuthDefaults.SessionCookieName).Should().BeTrue();
		var nextBody = await next.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		nextBody.GetProperty("hasSessionCookie").GetBoolean().Should().BeFalse();
	}

	[Fact]
	public async Task AuthenticatedRequest_WhenExpiresAtMissing_RefreshesAndStaysAuthenticated()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		await host.ReplaceExpiresAtAsync(
			expiresAt: null,
			TestCancellationToken);

		// Act
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);
		var after = await host.GetSavedTokensAsync(TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		CountRefreshRequests(host).Should().Be(1);
		ParseExpiresAt(after).Should().Be(host.Clock.GetUtcNow().AddSeconds(AccessTokenLifetimeSeconds));
	}

	[Fact]
	public async Task AuthenticatedRequest_WhenExpiresAtUnparsable_RefreshesAndStaysAuthenticated()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		await host.ReplaceExpiresAtAsync(
			"not-a-date",
			TestCancellationToken);

		// Act
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);
		var after = await host.GetSavedTokensAsync(TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		CountRefreshRequests(host).Should().Be(1);
		ParseExpiresAt(after).Should().Be(host.Clock.GetUtcNow().AddSeconds(AccessTokenLifetimeSeconds));
	}

	[Fact]
	public async Task AuthenticatedRequest_WhenRefreshResponseHasNoExpiresIn_SavesExpiresAtFiveMinutesAhead()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		host.AdvanceClockPastExpiry(await host.GetSavedTokensAsync(TestCancellationToken));
		host.Backchannel.AnswerTokenRequests(() =>
			CreateJsonResponse(
				HttpStatusCode.OK,
				"""{"access_token":"new-access-token","refresh_token":"new-refresh-token","token_type":"Bearer"}"""));

		// Act
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);
		var after = await host.GetSavedTokensAsync(TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		after.ExpiresAt.Should().NotBeNull();
		ParseExpiresAt(after).Should().Be(host.Clock.GetUtcNow().AddMinutes(5));
	}

	[Fact]
	public async Task AuthenticatedRequest_WhenRefreshUnreachable_Returns503ProblemDetailsAndKeepsCookie()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		host.AdvanceClockPastExpiry(await host.GetSavedTokensAsync(TestCancellationToken));
		host.Backchannel.FailTokenRequests();

		// Act
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);

		// Assert
		await AssertUnavailableAndCookieKeptAsync(
			host,
			response);
	}

	[Fact]
	public async Task AuthenticatedRequest_WhenRefreshTimesOut_Returns503ProblemDetailsAndKeepsCookie()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		host.AdvanceClockPastExpiry(await host.GetSavedTokensAsync(TestCancellationToken));
		host.Backchannel.AnswerTokenRequests(() =>
			throw new TaskCanceledException(
				"The request timed out in this test.",
				new TimeoutException()));

		// Act
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);

		// Assert
		await AssertUnavailableAndCookieKeptAsync(
			host,
			response);
	}

	[Fact]
	public async Task AuthenticatedRequest_WhenRefreshAnswers500_Returns503ProblemDetailsAndKeepsCookie()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		host.AdvanceClockPastExpiry(await host.GetSavedTokensAsync(TestCancellationToken));
		host.Backchannel.AnswerTokenRequests(() =>
			new HttpResponseMessage(HttpStatusCode.InternalServerError));

		// Act
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);

		// Assert
		await AssertUnavailableAndCookieKeptAsync(
			host,
			response);
	}

	[Theory]
	[InlineData("<html>", "text/html")]
	[InlineData("""{"token_type":"Bearer"}""", "application/json")]
	public async Task AuthenticatedRequest_WhenRefreshAnswersMalformedBody_Returns503ProblemDetailsAndKeepsCookie(
		string body,
		string mediaType)
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		host.AdvanceClockPastExpiry(await host.GetSavedTokensAsync(TestCancellationToken));
		host.Backchannel.AnswerTokenRequests(() =>
			new HttpResponseMessage(HttpStatusCode.OK)
			{
				Content = new StringContent(
					body,
					Encoding.UTF8,
					mediaType),
			});

		// Act
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);

		// Assert
		await AssertUnavailableAndCookieKeptAsync(
			host,
			response);
	}

	// \ud800 is the JSON escape of an unpaired surrogate: the body parses, and the string cannot be
	// read. One case per field the package reads as a string.
	[Theory]
	[InlineData("""{"access_token":"\ud800","refresh_token":"new-refresh-token"}""")]
	[InlineData("""{"access_token":"new-access-token","refresh_token":"\ud800"}""")]
	[InlineData("""{"access_token":"new-access-token","id_token":"\ud800"}""")]
	[InlineData("""{"access_token":"new-access-token","expires_in":"\ud800"}""")]
	public async Task AuthenticatedRequest_WhenRefreshAnswersInvalidEscape_Returns503ProblemDetailsAndKeepsCookie(string json)
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		host.AdvanceClockPastExpiry(await host.GetSavedTokensAsync(TestCancellationToken));
		host.Backchannel.AnswerTokenRequests(() =>
			CreateJsonResponse(
				HttpStatusCode.OK,
				json));

		// Act
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);

		// Assert
		await AssertUnavailableAndCookieKeptAsync(
			host,
			response);
		var entries = host.LogEntries;
		entries.Should().ContainSingle(entry =>
			entry.Level >= LogLevel.Warning
				&& entry.Category.StartsWith("DMAuth.AspNetCore", StringComparison.Ordinal))
			.Which.Level.Should().Be(LogLevel.Warning);
		entries.Should().NotContain(entry =>
			entry.Message.Contains("new-access-token")
				|| entry.Message.Contains("new-refresh-token"));
	}

	[Fact]
	public async Task AuthenticatedRequest_AfterUnavailableRefresh_RefreshesAgainOnNextRequest()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		var before = await host.GetSavedTokensAsync(TestCancellationToken);
		host.AdvanceClockPastExpiry(before);
		host.Backchannel.FailTokenRequests();
		using var unavailable = await host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);
		host.Backchannel.Intercept(null);

		// Act
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);
		var refreshes = CountRefreshRequests(host);

		// Assert
		unavailable.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		refreshes.Should().Be(2);
		var after = await host.GetSavedTokensAsync(TestCancellationToken);
		after.RefreshToken.Should().NotBeNullOrEmpty().And.NotBe(before.RefreshToken);
	}

	[Fact]
	public async Task AuthenticatedRequest_WhenRefreshRefusedWith401_EndsSession()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		host.AdvanceClockPastExpiry(await host.GetSavedTokensAsync(TestCancellationToken));
		host.Backchannel.AnswerTokenRequests(() =>
			CreateJsonResponse(
				HttpStatusCode.Unauthorized,
				"""{"error":"invalid_client"}"""));

		// Act
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.AnonymousPath,
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		body.GetProperty("isAuthenticated").GetBoolean().Should().BeFalse();
		SetCookieHeaders.Deletes(response, DmAuthDefaults.SessionCookieName).Should().BeTrue();
	}

	// The clock passes half the session cookie's 14-day lifetime, where the cookie handler's sliding
	// expiration would otherwise reissue the cookie in this response.
	[Fact]
	public async Task AnonymousRequest_WhenRefreshUnavailable_IsUnauthenticatedAndKeepsCookie()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		host.Clock.Advance(TimeSpan.FromDays(8));
		host.Backchannel.FailTokenRequests();

		// Act
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.AnonymousPath,
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		body.GetProperty("isAuthenticated").GetBoolean().Should().BeFalse();
		SetCookieHeaders.Deletes(response, DmAuthDefaults.SessionCookieName).Should().BeFalse();
		SetCookieHeaders.Read(response).Should().BeEmpty();
		host.BrowserHasSessionCookie().Should().BeTrue();
	}

	private static HttpResponseMessage CreateJsonResponse(
		HttpStatusCode statusCode,
		string json) =>
		new(statusCode)
		{
			Content = new StringContent(
				json,
				Encoding.UTF8,
				"application/json"),
		};

	private static DateTimeOffset ParseExpiresAt(SavedTokens tokens) =>
		DateTimeOffset.ParseExact(
			tokens.ExpiresAt!,
			"o",
			CultureInfo.InvariantCulture,
			DateTimeStyles.RoundtripKind);

	private async Task AssertUnavailableAndCookieKeptAsync(
		ClientAppHost host,
		HttpResponseMessage response)
	{
		await response.ShouldBeProblemAsync(
			HttpStatusCode.ServiceUnavailable,
			ProblemDetailsResponses.RefreshUnavailableTitle,
			TestCancellationToken);
		SetCookieHeaders.Deletes(response, DmAuthDefaults.SessionCookieName).Should().BeFalse();
		host.BrowserHasSessionCookie().Should().BeTrue();
		CountRefreshRequests(host).Should().Be(1);
	}

	private static int CountRefreshRequests(ClientAppHost host) =>
		host.Backchannel.Requests.Count(request =>
			request.IsTokenRequest("refresh_token"));

	private async Task<SavedTokens> RevokeSavedRefreshTokenAsync(ClientAppHost host)
	{
		var tokens = await host.GetSavedTokensAsync(TestCancellationToken);

		using var revocation = await host.Browser.PostAsync(
			new Uri($"{ClientAppHost.DmAuthOrigin}/connect/revoke"),
			new FormUrlEncodedContent(
			[
				new("token", tokens.RefreshToken!),
				new("client_id", host.Account.OAuthClientId),
				new("client_secret", host.Account.ClientSecret),
			]),
			TestCancellationToken);

		revocation.StatusCode.Should().Be(HttpStatusCode.OK);

		return tokens;
	}

	private async Task<ClientAppHost> StartSignedInHostAsync()
	{
		var host = await ClientAppHost.StartAsync(
			factory,
			services =>
			{
			},
			ClientAppEndpoints.Map,
			TestCancellationToken);

		try
		{
			using var callback = await host.SignInAsync(
				ClientAppEndpoints.ProtectedPath,
				TestCancellationToken);

			callback.StatusCode.Should().Be(HttpStatusCode.Found);

			return host;
		}
		catch
		{
			await host.DisposeAsync();
			throw;
		}
	}
}
