using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DMAuth.AspNetCore;
using DMAuth.Tests.Integration.AspNetCore.Common;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.Extensions.Logging;

namespace DMAuth.Tests.Integration.AspNetCore;

/// <summary>
///		End-to-end tests of <see cref="IDmAuthSignOut"/>, received as a minimal-API handler
///		parameter, against the DM Auth host in-process.
/// </summary>
public class DmAuthSignOutTests(IntegrationTestFactory factory)
	: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	private const string RevocationPath = "/connect/revoke";

	[Fact]
	public async Task SignOutAsync_WhenSignedIn_DeletesSessionCookieAndReturnsTrue()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();

		// Act
		using var response = await PostSignOutAsync(host);
		using var next = await host.GetAppAsync(
			ClientAppEndpoints.AnonymousPath,
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		(await ReadSignedOutAsync(response)).Should().BeTrue();
		SetCookieHeaders.Deletes(response, DmAuthDefaults.SessionCookieName).Should().BeTrue();
		var nextBody = await next.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		nextBody.GetProperty("isAuthenticated").GetBoolean().Should().BeFalse();
	}

	[Fact]
	public async Task SignOutAsync_WhenSignedIn_RevokesRefreshToken()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		var tokens = await host.GetSavedTokensAsync(TestCancellationToken);

		// Act
		using var response = await PostSignOutAsync(host);
		using var refresh = await host.PostRefreshGrantToDmAuthAsync(
			tokens.RefreshToken!,
			TestCancellationToken);

		// Assert
		(await ReadSignedOutAsync(response)).Should().BeTrue();
		refresh.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var body = await refresh.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		body.GetProperty("error").GetString().Should().Be("invalid_grant");
	}

	[Fact]
	public async Task SignOutAsync_WhenRevocationRefused_StillSignsOut()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		host.Backchannel.Intercept(request =>
			request.RequestUri!.AbsolutePath == RevocationPath
				? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
				: null);

		// Act
		using var response = await PostSignOutAsync(host);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		(await ReadSignedOutAsync(response)).Should().BeTrue();
		SetCookieHeaders.Deletes(response, DmAuthDefaults.SessionCookieName).Should().BeTrue();
		host.Backchannel.Requests.Should().Contain(request =>
			request.RequestUri.AbsolutePath == RevocationPath);
	}

	[Fact]
	public async Task SignOutAsync_WhenRevocationUnreachable_StillSignsOut()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		host.Backchannel.Intercept(request =>
			request.RequestUri!.AbsolutePath == RevocationPath
				? throw new HttpRequestException("DM Auth is unreachable in this test.")
				: null);

		// Act
		using var response = await PostSignOutAsync(host);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		(await ReadSignedOutAsync(response)).Should().BeTrue();
		SetCookieHeaders.Deletes(response, DmAuthDefaults.SessionCookieName).Should().BeTrue();
		host.Backchannel.Requests.Should().Contain(request =>
			request.RequestUri.AbsolutePath == RevocationPath);
	}

	[Fact]
	public async Task SignOutAsync_WhenRevocationRefused_LogsWarningWithoutSecrets()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		var tokens = await host.GetSavedTokensAsync(TestCancellationToken);
		host.Backchannel.Intercept(request =>
			request.RequestUri!.AbsolutePath == RevocationPath
				? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable)
				: null);

		// Act
		using var response = await PostSignOutAsync(host);

		// Assert
		(await ReadSignedOutAsync(response)).Should().BeTrue();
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

	[Fact]
	public async Task SignOutAsync_WhenNotSignedIn_ReturnsFalseWithoutCallingDmAuth()
	{
		// Arrange
		await using var host = await StartHostAsync();

		// Act
		using var response = await PostSignOutAsync(host);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		(await ReadSignedOutAsync(response)).Should().BeFalse();
		host.Backchannel.Requests.Should().BeEmpty();
	}

	private Task<HttpResponseMessage> PostSignOutAsync(ClientAppHost host) =>
		host.Browser.PostAsync(
			new Uri(ClientAppHost.AppOrigin + ClientAppEndpoints.SignOutPath),
			content: null,
			TestCancellationToken);

	private async Task<bool> ReadSignedOutAsync(HttpResponseMessage response)
	{
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);

		return body.GetProperty("signedOut").GetBoolean();
	}

	private Task<ClientAppHost> StartHostAsync() =>
		ClientAppHost.StartAsync(
			factory,
			services =>
			{
			},
			ClientAppEndpoints.Map,
			TestCancellationToken);

	private async Task<ClientAppHost> StartSignedInHostAsync()
	{
		var host = await StartHostAsync();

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
