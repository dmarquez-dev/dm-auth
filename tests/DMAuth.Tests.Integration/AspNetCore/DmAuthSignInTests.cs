using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DMAuth.AspNetCore;
using DMAuth.Tests.Integration.AspNetCore.Common;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.WebUtilities;

namespace DMAuth.Tests.Integration.AspNetCore;

/// <summary>
///		End-to-end tests of signing in through the package against the DM Auth host in-process:
///		the app's challenge, DM Auth's login and consent, and the <c>/signin-oidc</c> callback.
/// </summary>
public class DmAuthSignInTests(IntegrationTestFactory factory)
	: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	[Fact]
	public async Task SignIn_ThroughDmAuth_AuthenticatesUserWithSubAndName()
	{
		// Arrange
		await using var host = await StartHostAsync();

		// Act
		using var callback = await host.SignInAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);

		// Assert
		callback.StatusCode.Should().Be(HttpStatusCode.Found);
		callback.Headers.Location!.OriginalString.Should().Be(ClientAppEndpoints.ProtectedPath);
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		body.GetProperty("sub").GetString().Should().Be(host.Account.UserId.ToString());
		body.GetProperty("name").GetString().Should().Be(host.Account.DisplayName);
	}

	[Fact]
	public async Task SignIn_ThroughDmAuth_SavesAccessRefreshAndIdTokens()
	{
		// Arrange
		await using var host = await StartHostAsync();

		// Act
		using var callback = await host.SignInAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);
		var tokens = await host.GetSavedTokensAsync(TestCancellationToken);

		// Assert
		tokens.AccessToken.Should().NotBeNullOrEmpty();
		tokens.RefreshToken.Should().NotBeNullOrEmpty();
		tokens.IdToken.Should().NotBeNullOrEmpty();
		DateTimeOffset.TryParseExact(
				tokens.ExpiresAt,
				"o",
				CultureInfo.InvariantCulture,
				DateTimeStyles.RoundtripKind,
				out _)
			.Should().BeTrue();
	}

	[Fact]
	public async Task SignIn_ThroughDmAuth_ExchangesCodeWithClientSecretPost()
	{
		// Arrange
		await using var host = await StartHostAsync();

		// Act
		using var callback = await host.SignInAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);

		// Assert
		var challenge = host.BrowserExchanges.First(exchange =>
			exchange.RequestUri.AbsoluteUri.StartsWith(ClientAppHost.AppOrigin, StringComparison.Ordinal)
				&& exchange.StatusCode == HttpStatusCode.Found
				&& exchange.Location is not null
				&& exchange.Location.AbsoluteUri.StartsWith(
					$"{ClientAppHost.DmAuthOrigin}/connect/authorize",
					StringComparison.Ordinal));
		var authorizeQuery = QueryHelpers.ParseQuery(challenge.Location!.Query);
		authorizeQuery["code_challenge_method"].ToString().Should().Be("S256");
		authorizeQuery["code_challenge"].ToString().Should().NotBeNullOrEmpty();

		var codeExchange = host.Backchannel.Requests.Should().ContainSingle(request =>
			request.IsTokenRequest("authorization_code")).Subject;
		codeExchange.Form.Should().ContainKey("client_id")
			.WhoseValue.Should().Be(host.Account.OAuthClientId);
		codeExchange.Form.Should().ContainKey("client_secret")
			.WhoseValue.Should().Be(host.Account.ClientSecret);
		codeExchange.Form.Should().ContainKey("code_verifier")
			.WhoseValue.Should().NotBeNullOrEmpty();
		codeExchange.HasAuthorizationHeader.Should().BeFalse();
	}

	[Fact]
	public async Task SignIn_WithSessionCookieName_IssuesSessionUnderThatName()
	{
		// Arrange
		await using var host = await StartHostAsync(options =>
			options.SessionCookieName = "Test.Session");

		// Act
		using var callback = await host.SignInAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);

		// Assert
		var cookieNames = SetCookieHeaders.Read(callback)
			.Select(cookie =>
				cookie.Name.ToString());
		cookieNames.Should().Contain("Test.Session")
			.And.NotContain("DMAuth.AspNetCore.Session");
		response.StatusCode.Should().Be(HttpStatusCode.OK);
	}

	[Fact]
	public async Task Challenge_OverHttpWithRequireSecureCookies_SetsSecureCorrelationAndNonceCookies()
	{
		// Arrange
		await using var host = await StartHostAsync(options =>
			options.RequireSecureCookies = true);

		// Act
		using var response = await host.Browser.GetAsync(
			new Uri(ClientAppHost.PlainHttpAppOrigin + ClientAppEndpoints.ProtectedPath),
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Found);
		response.Headers.Location!.OriginalString.Should().StartWith(
			$"{ClientAppHost.DmAuthOrigin}/connect/authorize?");
		var cookies = SetCookieHeaders.Read(response);

		foreach (var prefix in new[] { ".AspNetCore.Correlation.", ".AspNetCore.OpenIdConnect.Nonce." })
		{
			cookies.Where(cookie =>
					cookie.Name.StartsWith(prefix, StringComparison.Ordinal))
				.Should().NotBeEmpty()
				.And.OnlyContain(cookie =>
					cookie.Secure);
		}
	}

	private Task<ClientAppHost> StartHostAsync() =>
		StartHostAsync(options =>
		{
		});

	private Task<ClientAppHost> StartHostAsync(Action<DmAuthOptions> configureOptions) =>
		ClientAppHost.StartAsync(
			factory,
			configureOptions,
			services =>
			{
			},
			ClientAppEndpoints.Map,
			TestCancellationToken);
}
