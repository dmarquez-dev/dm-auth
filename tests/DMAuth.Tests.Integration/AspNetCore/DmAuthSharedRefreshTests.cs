using System.Net;
using DMAuth.AspNetCore;
using DMAuth.Tests.Integration.AspNetCore.Common;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace DMAuth.Tests.Integration.AspNetCore;

/// <summary>
///		End-to-end tests of the refresh that requests carrying the same refresh token share, against
///		the DM Auth host in-process, which revokes the session when a refresh token is redeemed twice.
/// </summary>
public class DmAuthSharedRefreshTests(IntegrationTestFactory factory)
	: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	private readonly PipelineProbe _probe = new();

	[Fact]
	public async Task AuthenticatedRequest_WhenTwoRequestsRefreshConcurrently_MakesOneRefreshAndBothReturn200()
	{
		// Arrange
		await using var host = await StartHostWithExpiredSessionAsync();
		var held = host.Backchannel.HoldNextTokenRequest();

		// Act
		var first = GetProtectedAsync(host);
		await held.WaitUntilHeldAsync(TestCancellationToken);
		var secondWaits = _probe.WatchNextRequestAsync(TestCancellationToken);
		var second = GetProtectedAsync(host);
		await secondWaits;
		held.Release();
		var responses = await Task.WhenAll(first, second);

		// Assert
		host.Backchannel.CountRefreshGrants().Should().Be(1);
		responses.Select(response =>
				response.StatusCode)
			.Should().Equal(HttpStatusCode.OK, HttpStatusCode.OK);
	}

	[Fact]
	public async Task AuthenticatedRequest_WithOldCookie29SecondsAfterRefresh_Returns200WithoutRefreshingAgain()
	{
		// Arrange
		await using var host = await StartHostWithExpiredSessionAsync();
		var oldCookies = host.GetAppCookieHeader();
		using var refreshing = await GetProtectedAsync(host);
		refreshing.StatusCode.Should().Be(HttpStatusCode.OK);
		host.Clock.Advance(TimeSpan.FromSeconds(29));

		// Act
		using var response = await host.GetAppWithCookiesAsync(
			ClientAppEndpoints.ProtectedPath,
			oldCookies,
			TestCancellationToken);

		// Assert
		host.Backchannel.CountRefreshGrants().Should().Be(1);
		response.StatusCode.Should().Be(HttpStatusCode.OK);
	}

	[Fact]
	public async Task AuthenticatedRequest_WithOldCookie30SecondsAfterRefresh_RefreshesAgain()
	{
		// Arrange
		await using var host = await StartHostWithExpiredSessionAsync();
		var oldCookies = host.GetAppCookieHeader();
		using var refreshing = await GetProtectedAsync(host);
		refreshing.StatusCode.Should().Be(HttpStatusCode.OK);
		host.Clock.Advance(TimeSpan.FromSeconds(30));

		// Act
		using var response = await host.GetAppWithCookiesAsync(
			ClientAppEndpoints.ProtectedPath,
			oldCookies,
			TestCancellationToken);

		// Assert
		host.Backchannel.CountRefreshGrants().Should().Be(2);
	}

	// DM Auth answers the refresh in the first case and rotates the refresh token. The second case's
	// answer carries no refresh token, so the session keeps the one it redeemed.
	[Theory]
	[InlineData(null)]
	[InlineData("""{"access_token":"new-access-token","token_type":"Bearer","expires_in":900}""")]
	public async Task AuthenticatedRequest_WithOldCookieAfterSignOut_RefreshesAgainAndGetsNoSession(string? refreshAnswer)
	{
		// Arrange
		await using var host = await StartHostWithExpiredSessionAsync();
		var oldCookies = host.GetAppCookieHeader();
		host.Backchannel.Intercept(request =>
			refreshAnswer is not null
				&& request.RequestUri!.AbsolutePath == DmAuthBackchannelExtensions.TokenPath
					? new HttpResponseMessage(HttpStatusCode.OK)
					{
						Content = new StringContent(refreshAnswer),
					}
					: null);
		using var refreshing = await GetProtectedAsync(host);
		refreshing.StatusCode.Should().Be(HttpStatusCode.OK);
		host.Backchannel.CountRefreshGrants().Should().Be(1);
		host.Backchannel.Intercept(null);
		using var logout = await PostLogoutAsync(host);
		logout.StatusCode.Should().Be(HttpStatusCode.NoContent);

		// Act
		using var response = await host.GetAppWithCookiesAsync(
			ClientAppEndpoints.ProtectedPath,
			oldCookies,
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().NotBe(HttpStatusCode.OK);
		SetCookieHeaders.Read(response).Should().NotContain(setCookie =>
			setCookie.Name == DmAuthDefaults.SessionCookieName
				&& setCookie.Value.Length > 0);
		host.Backchannel.CountRefreshGrants().Should().Be(2);
	}

	[Fact]
	public async Task AuthenticatedRequest_WhenWaitingRequestIsAborted_OtherRequestReturns200WithOneRefresh()
	{
		// Arrange
		await using var host = await StartHostWithExpiredSessionAsync();
		var held = host.Backchannel.HoldNextTokenRequest();
		using var firstAborted = CancellationTokenSource.CreateLinkedTokenSource(TestCancellationToken);

		// Act
		var first = host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			firstAborted.Token);
		await held.WaitUntilHeldAsync(TestCancellationToken);
		var secondWaits = _probe.WatchNextRequestAsync(TestCancellationToken);
		var second = GetProtectedAsync(host);
		await secondWaits;
		await firstAborted.CancelAsync();
		var awaitFirst = async () =>
			await first;
		await awaitFirst.Should().ThrowAsync<OperationCanceledException>();
		held.Release();
		using var response = await second;

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		host.Backchannel.CountRefreshGrants().Should().Be(1);
	}

	[Fact]
	public async Task AuthenticatedRequest_WhenConcurrentRefreshIsUnavailable_BothReturn503AndKeepCookie()
	{
		// Arrange
		await using var host = await StartHostWithExpiredSessionAsync();
		var held = host.Backchannel.HoldNextTokenRequest();

		// Act
		var first = GetProtectedAsync(host);
		await held.WaitUntilHeldAsync(TestCancellationToken);
		var secondWaits = _probe.WatchNextRequestAsync(TestCancellationToken);
		var second = GetProtectedAsync(host);
		await secondWaits;
		held.Fail(new HttpRequestException("DM Auth is unreachable in this test."));
		var responses = await Task.WhenAll(first, second);

		// Assert
		foreach (var response in responses)
		{
			await response.ShouldBeProblemAsync(
				HttpStatusCode.ServiceUnavailable,
				ProblemDetailsResponses.RefreshUnavailableTitle,
				TestCancellationToken);
			SetCookieHeaders.Deletes(response, DmAuthDefaults.SessionCookieName).Should().BeFalse();
		}

		host.Backchannel.CountRefreshGrants().Should().Be(1);
	}

	[Fact]
	public async Task AuthenticatedRequest_WithOldCookieAfterRefusedRefresh_RefreshesAgain()
	{
		// Arrange
		await using var host = await StartHostWithExpiredSessionAsync();
		var oldCookies = host.GetAppCookieHeader();
		host.Backchannel.AnswerTokenRequests(() =>
			new HttpResponseMessage(HttpStatusCode.BadRequest)
			{
				Content = new StringContent("""{"error":"invalid_grant"}"""),
			});
		using var refused = await GetProtectedAsync(host);
		host.Backchannel.CountRefreshGrants().Should().Be(1);

		// Act
		using var response = await host.GetAppWithCookiesAsync(
			ClientAppEndpoints.ProtectedPath,
			oldCookies,
			TestCancellationToken);

		// Assert
		host.Backchannel.CountRefreshGrants().Should().Be(2);
	}

	[Fact]
	public async Task AuthenticatedRequest_WhenRefreshUnavailable_LogsNoRefreshTokenOrClientSecret()
	{
		// Arrange
		await using var host = await StartHostAsync();
		var tokens = await host.GetSavedTokensAsync(TestCancellationToken);
		host.AdvanceClockPastExpiry(tokens);
		host.Backchannel.FailTokenRequests();

		// Act
		using var response = await GetProtectedAsync(host);

		// Assert
		host.Backchannel.CountRefreshGrants().Should().Be(1);
		var entries = host.LogEntries;
		entries.Should().Contain(entry =>
			entry.Level == LogLevel.Warning
				&& entry.Category.StartsWith("DMAuth.AspNetCore", StringComparison.Ordinal));
		entries.Should().NotContain(entry =>
			entry.Message.Contains(host.Account.ClientSecret)
				|| entry.Message.Contains(tokens.RefreshToken!)
				|| (entry.Exception != null
					&& (entry.Exception.Contains(host.Account.ClientSecret)
						|| entry.Exception.Contains(tokens.RefreshToken!))));
	}

	private Task<HttpResponseMessage> GetProtectedAsync(ClientAppHost host) =>
		host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);

	private async Task<HttpResponseMessage> PostLogoutAsync(ClientAppHost host)
	{
		using var request = new HttpRequestMessage(
			HttpMethod.Post,
			new Uri(ClientAppHost.AppOrigin + DmAuthDefaults.LogoutPath));
		request.Headers.Add("X-Requested-With", "XMLHttpRequest");

		return await host.Browser.SendAsync(
			request,
			TestCancellationToken);
	}

	private Task<ClientAppHost> StartHostAsync() =>
		SignedInClientApp.StartAsync(
			factory,
			options =>
			{
			},
			services =>
				services.AddSingleton<IStartupFilter>(_probe),
			TestCancellationToken);

	private async Task<ClientAppHost> StartHostWithExpiredSessionAsync()
	{
		var host = await StartHostAsync();

		try
		{
			host.AdvanceClockPastExpiry(await host.GetSavedTokensAsync(TestCancellationToken));

			return host;
		}
		catch
		{
			await host.DisposeAsync();
			throw;
		}
	}
}
