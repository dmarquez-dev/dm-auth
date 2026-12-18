using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DMAuth.AspNetCore;
using DMAuth.Tests.Integration.AspNetCore.Common;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Net.Http.Headers;

namespace DMAuth.Tests.Integration.AspNetCore.Endpoints;

/// <summary>
///		End-to-end tests of the login and logout endpoints that
///		<see cref="DmAuthEndpointRouteBuilderExtensions.MapDmAuthEndpoints"/> maps, in a client app
///		signing in against the DM Auth host in-process.
/// </summary>
public class DmAuthEndpointRouteBuilderExtensionsTests(IntegrationTestFactory factory)
	: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	private const string RefreshTokenPath = "/test/refresh-token";

	[Fact]
	public async Task Login_WhenSignedOut_ChallengesDmAuth()
	{
		// Arrange
		await using var host = await StartHostAsync();

		// Act
		using var response = await GetAppAsync(
			host,
			DmAuthDefaults.LoginPath);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Found);
		response.Headers.Location!.OriginalString.Should().StartWith(
			$"{ClientAppHost.DmAuthOrigin}/connect/authorize?");
	}

	[Fact]
	public async Task Login_WithLocalReturnUrl_RedirectsThereAfterSignIn()
	{
		// Arrange
		await using var host = await StartHostAsync();

		// Act
		using var callback = await host.SignInAsync(
			"/auth/login?returnUrl=%2Fdashboard%3Ftab%3D1",
			TestCancellationToken);

		// Assert
		callback.StatusCode.Should().Be(HttpStatusCode.Found);
		callback.Headers.Location!.OriginalString.Should().Be("/dashboard?tab=1");
	}

	[Fact]
	public async Task Login_WithNonLocalReturnUrl_RedirectsToRootAfterSignIn()
	{
		// Arrange
		await using var host = await StartHostAsync();

		// Act
		using var callback = await host.SignInAsync(
			"/auth/login?returnUrl=https%3A%2F%2Fevil.example%2F",
			TestCancellationToken);

		// Assert
		callback.StatusCode.Should().Be(HttpStatusCode.Found);
		callback.Headers.Location!.OriginalString.Should().Be("/");
	}

	[Theory]
	[InlineData("/")]
	[InlineData("/dashboard")]
	[InlineData("/a/b?c=d")]
	public async Task Login_WhenSignedInWithLocalReturnUrl_RedirectsThere(string returnUrl)
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();

		// Act
		using var response = await GetAppAsync(
			host,
			$"{DmAuthDefaults.LoginPath}?returnUrl={Uri.EscapeDataString(returnUrl)}");

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Found);
		response.Headers.Location!.OriginalString.Should().Be(returnUrl);
	}

	// A null return URL sends no returnUrl parameter at all.
	[Theory]
	[InlineData("https://evil.example/")]
	[InlineData("//evil.example")]
	[InlineData("/\\evil.example")]
	[InlineData("file:///relative/path")]
	[InlineData("javascript:alert(1)")]
	[InlineData("/\t/evil.example")]
	[InlineData("")]
	[InlineData(null)]
	public async Task Login_WhenSignedInWithNonLocalReturnUrl_RedirectsToRoot(string? returnUrl)
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		var pathAndQuery = returnUrl is null
			? DmAuthDefaults.LoginPath
			: $"{DmAuthDefaults.LoginPath}?returnUrl={Uri.EscapeDataString(returnUrl)}";

		// Act
		using var response = await GetAppAsync(
			host,
			pathAndQuery);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Found);
		response.Headers.Location!.OriginalString.Should().Be("/");
	}

	[Fact]
	public async Task Logout_WhenSignedIn_Returns204AndDeletesSessionCookie()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();

		// Act
		using var response = await PostLogoutAsync(host);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.NoContent);
		DeletesSessionCookie(response).Should().BeTrue();
	}

	[Fact]
	public async Task Logout_WhenSignedIn_RevokesRefreshToken()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		var refreshToken = await ReadRefreshTokenAsync(host);

		// Act
		using var logout = await PostLogoutAsync(host);
		using var refresh = await host.Browser.PostAsync(
			new Uri($"{ClientAppHost.DmAuthOrigin}/connect/token"),
			new FormUrlEncodedContent(
			[
				new("grant_type", "refresh_token"),
				new("refresh_token", refreshToken),
				new("client_id", host.Account.OAuthClientId),
				new("client_secret", host.Account.ClientSecret),
			]),
			TestCancellationToken);

		// Assert
		logout.StatusCode.Should().Be(HttpStatusCode.NoContent);
		refresh.StatusCode.Should().Be(HttpStatusCode.BadRequest);
		var body = await refresh.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		body.GetProperty("error").GetString().Should().Be("invalid_grant");
	}

	[Fact]
	public async Task Logout_WhenNotSignedIn_Returns401()
	{
		// Arrange
		await using var host = await ClientAppHost.StartAsync(
			factory,
			services =>
				services.AddAuthorization(authorization =>
					authorization.FallbackPolicy = new AuthorizationPolicyBuilder()
						.RequireAuthenticatedUser()
						.Build()),
			MapEndpoints,
			TestCancellationToken);

		// Act
		using var response = await PostLogoutAsync(host);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
		(await response.Content.ReadAsStringAsync(TestCancellationToken)).Should().BeEmpty();
	}

	private static void MapEndpoints(WebApplication app)
	{
		app.MapDmAuthEndpoints();

		// The explicit return type keeps this lambda from binding as a RequestDelegate, which would
		// discard the result and answer an empty 200.
		app.MapGet(
			RefreshTokenPath,
			async Task<IResult> (HttpContext httpContext) =>
				Results.Json(new
				{
					refreshToken = await httpContext.GetTokenAsync("refresh_token"),
				}));
	}

	private static bool DeletesSessionCookie(HttpResponseMessage response) =>
		response.Headers.TryGetValues(HeaderNames.SetCookie, out var values)
			&& values.Any(value =>
				SetCookieHeaderValue.TryParse(value, out var setCookie)
					&& setCookie.Name.Equals(DmAuthDefaults.SessionCookieName, StringComparison.Ordinal)
					&& setCookie.Expires is { } expires
					&& expires < DateTimeOffset.UtcNow);

	private Task<HttpResponseMessage> GetAppAsync(
		ClientAppHost host,
		string appPathAndQuery) =>
		host.Browser.GetAsync(
			new Uri(ClientAppHost.AppOrigin + appPathAndQuery),
			TestCancellationToken);

	private Task<HttpResponseMessage> PostLogoutAsync(ClientAppHost host) =>
		host.Browser.PostAsync(
			new Uri(ClientAppHost.AppOrigin + DmAuthDefaults.LogoutPath),
			content: null,
			TestCancellationToken);

	private async Task<string> ReadRefreshTokenAsync(ClientAppHost host)
	{
		using var response = await GetAppAsync(
			host,
			RefreshTokenPath);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		var refreshToken = body.GetProperty("refreshToken").GetString();

		refreshToken.Should().NotBeNullOrEmpty();

		return refreshToken!;
	}

	private Task<ClientAppHost> StartHostAsync() =>
		ClientAppHost.StartAsync(
			factory,
			services =>
			{
			},
			MapEndpoints,
			TestCancellationToken);

	private async Task<ClientAppHost> StartSignedInHostAsync()
	{
		var host = await StartHostAsync();

		try
		{
			using var callback = await host.SignInAsync(
				DmAuthDefaults.LoginPath,
				TestCancellationToken);

			callback.StatusCode.Should().Be(HttpStatusCode.Found);
			callback.Headers.Location!.OriginalString.Should().Be("/");

			return host;
		}
		catch
		{
			await host.DisposeAsync();
			throw;
		}
	}
}
