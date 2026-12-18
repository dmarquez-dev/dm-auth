using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DMAuth.AspNetCore;
using DMAuth.Tests.Integration.AspNetCore.Common;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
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
