using System.Net;
using DMAuth.AspNetCore;
using DMAuth.Tests.Integration.AspNetCore.Common;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;

namespace DMAuth.Tests.Integration.AspNetCore;

/// <summary>
///		End-to-end tests of the return URLs the login endpoint honours with and without
///		<see cref="DmAuthOptions.AllowedReturnOrigins"/>, in a client app signing in against the
///		DM Auth host in-process.
/// </summary>
/// <param name="factory">
///		The DM Auth host.
/// </param>
public class DmAuthAllowedReturnOriginsTests(
	IntegrationTestFactory factory)
		: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	private const string DevServerOrigin = "http://localhost:5173";

	private const string HttpsOrigin = "https://app.example.com";

	/// <summary>
	///		Verifies that a signed-in user is redirected to a return URL on a listed origin, with its
	///		path, query and fragment.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Login_WhenSignedInWithReturnUrlOnListedOrigin_RedirectsThere()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync(DevServerOrigin, HttpsOrigin);

		// Act
		using var response = await GetLoginAsync(
			host,
			"http://localhost:5173/orders?tab=1#top");

		// Assert
		AssertRedirectsTo(
			response,
			"http://localhost:5173/orders?tab=1#top");
	}

	/// <summary>
	///		Verifies that the letter case of the scheme and host, and an explicit default port, do not
	///		keep a return URL from matching a listed origin.
	/// </summary>
	/// <param name="returnUrl">
	///		The return URL, whose origin is written differently from the listed one.
	/// </param>
	/// <param name="expectedLocation">
	///		The URL redirected to.
	/// </param>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Theory]
	[InlineData("HTTP://LOCALHOST:5173/orders", "http://localhost:5173/orders")]
	[InlineData("https://app.example.com:443/orders", "https://app.example.com/orders")]
	public async Task Login_WithListedOriginWrittenDifferently_RedirectsThere(
		string returnUrl,
		string expectedLocation)
	{
		// Arrange
		await using var host = await StartSignedInHostAsync(DevServerOrigin, HttpsOrigin);

		// Act
		using var response = await GetLoginAsync(
			host,
			returnUrl);

		// Assert
		AssertRedirectsTo(
			response,
			expectedLocation);
	}

	/// <summary>
	///		Verifies that a return URL on a listed IPv6 origin keeps the brackets around its host.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Login_WithReturnUrlOnListedIPv6Origin_RedirectsThere()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync("http://[::1]:5173");

		// Act
		using var response = await GetLoginAsync(
			host,
			"http://[::1]:5173/orders");

		// Assert
		AssertRedirectsTo(
			response,
			"http://[::1]:5173/orders");
	}

	/// <summary>
	///		Verifies that a signed-out user returns to a listed origin after the callback, with the
	///		origin bound from a configuration section.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Login_WhenSignedOutWithOriginFromConfiguration_RedirectsThereAfterSignIn()
	{
		// Arrange
		var configuration = new ConfigurationBuilder()
			.AddInMemoryCollection(new Dictionary<string, string?>
			{
				["DmAuth:AllowedReturnOrigins:0"] = DevServerOrigin,
			})
			.Build();
		await using var host = await ClientAppHost.StartAsync(
			factory,
			options =>
				configuration.GetSection("DmAuth").Bind(options),
			services =>
			{
			},
			app =>
				app.MapDmAuthEndpoints(),
			TestCancellationToken);

		// Act
		using var callback = await host.SignInAsync(
			"/auth/login?returnUrl=http%3A%2F%2Flocalhost%3A5173%2Forders%3Ftab%3D1",
			TestCancellationToken);

		// Assert
		AssertRedirectsTo(
			callback,
			"http://localhost:5173/orders?tab=1");
	}

	/// <summary>
	///		Verifies that an accepted absolute return URL is sent with its path and query
	///		percent-encoded and its host in punycode, because Kestrel refuses a non-ASCII header.
	/// </summary>
	/// <param name="returnUrl">
	///		The return URL, which holds a non-ASCII character.
	/// </param>
	/// <param name="expectedLocation">
	///		The URL redirected to.
	/// </param>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Theory]
	[InlineData("http://localhost:5173/caf\u00E9?q=\u00E9", "http://localhost:5173/caf%C3%A9?q=%C3%A9")]
	[InlineData("http://m\u00FCnchen.example/a", "http://xn--mnchen-3ya.example/a")]
	public async Task Login_WithNonAsciiReturnUrlOnListedOrigin_RedirectsToAsciiForm(
		string returnUrl,
		string expectedLocation)
	{
		// Arrange
		await using var host = await StartSignedInHostAsync(DevServerOrigin, "http://m\u00FCnchen.example");

		// Act
		using var response = await GetLoginAsync(
			host,
			returnUrl);

		// Assert
		AssertRedirectsTo(
			response,
			expectedLocation);
	}

	/// <summary>
	///		Verifies that a return URL whose origin is not the listed one resolves to the root.
	/// </summary>
	/// <param name="returnUrl">
	///		The return URL, which resembles the listed origin.
	/// </param>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Theory]
	[InlineData("http://localhost:5174/")]
	[InlineData("http://localhost/")]
	[InlineData("https://localhost:5173/")]
	[InlineData("http://localhost:5173@evil")]
	[InlineData("http://localhost:5173.evil.com")]
	[InlineData("//localhost:5173")]
	[InlineData("file:///localhost:5173")]
	public async Task Login_WithReturnUrlOnUnlistedOrigin_RedirectsToRoot(string returnUrl)
	{
		// Arrange
		await using var host = await StartSignedInHostAsync(DevServerOrigin);

		// Act
		using var response = await GetLoginAsync(
			host,
			returnUrl);

		// Assert
		AssertRedirectsTo(
			response,
			"/");
	}

	/// <summary>
	///		Verifies that a return URL on a listed origin resolves to the root when it holds user
	///		information, a backslash, whitespace or a control character.
	/// </summary>
	/// <param name="returnUrl">
	///		The return URL.
	/// </param>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Theory]
	[InlineData("http://user@localhost:5173/")]
	[InlineData("http://localhost:5173/a\\b")]
	[InlineData("http://localhost:5173/a b")]
	[InlineData(" http://localhost:5173/")]
	[InlineData("http://localhost:5173/a\tb")]
	[InlineData("http://localhost:5173/a\u007Fb")]
	public async Task Login_WithUnsafeReturnUrlOnListedOrigin_RedirectsToRoot(string returnUrl)
	{
		// Arrange
		await using var host = await StartSignedInHostAsync(DevServerOrigin);

		// Act
		using var response = await GetLoginAsync(
			host,
			returnUrl);

		// Assert
		AssertRedirectsTo(
			response,
			"/");
	}

	/// <summary>
	///		Verifies that a return URL whose host parses but has no ASCII form resolves to the root
	///		instead of failing the request.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Login_WithReturnUrlHostThatHasNoAsciiForm_RedirectsToRoot()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync(DevServerOrigin);

		// Act
		using var response = await GetLoginAsync(
			host,
			"http://a\u2100b/");

		// Assert
		AssertRedirectsTo(
			response,
			"/");
	}

	/// <summary>
	///		Verifies that a local return URL is still honoured when origins are listed.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Login_WithLocalReturnUrlAndListedOrigin_RedirectsThere()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync(DevServerOrigin);

		// Act
		using var response = await GetLoginAsync(
			host,
			"/orders?tab=1");

		// Assert
		AssertRedirectsTo(
			response,
			"/orders?tab=1");
	}

	/// <summary>
	///		Verifies that a local return URL holding non-ASCII characters is sent percent-encoded,
	///		because Kestrel refuses a non-ASCII header.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Login_WithNonAsciiLocalReturnUrl_RedirectsToPercentEncodedForm()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();

		// Act
		using var response = await GetLoginAsync(
			host,
			"/caf\u00E9?q=\u00E9");

		// Assert
		AssertRedirectsTo(
			response,
			"/caf%C3%A9?q=%C3%A9");
	}

	/// <summary>
	///		Verifies that a local return URL that is already percent-encoded is not encoded again.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Login_WithPercentEncodedLocalReturnUrl_RedirectsThereUnchanged()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();

		// Act
		using var response = await GetLoginAsync(
			host,
			"/caf%C3%A9");

		// Assert
		AssertRedirectsTo(
			response,
			"/caf%C3%A9");
	}

	/// <summary>
	///		Verifies that mapping the package's endpoints without registering the package leaves the
	///		app's other endpoints working.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task MapDmAuthEndpoints_WithoutAddDmAuth_LeavesOtherEndpointsAnswering()
	{
		// Arrange
		var builder = WebApplication.CreateBuilder();
		builder.Configuration.Sources.Clear();
		builder.WebHost.UseTestServer();
		await using var app = builder.Build();
		app.MapDmAuthEndpoints();
		app.MapGet(
			"/own",
			() =>
				Results.Ok());
		await app.StartAsync(TestCancellationToken);
		using var httpClient = app.GetTestClient();

		// Act
		using var response = await httpClient.GetAsync(
			"/own",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
	}

	/// <summary>
	///		Asserts that a response is a 302 whose Location is exactly the expected one. It
	///		compares the original string, because every other reading of the header is normalized and
	///		would hide a non-ASCII character. A Location that is not a valid URL reads as null.
	/// </summary>
	/// <param name="response">
	///		The response to check.
	/// </param>
	/// <param name="expectedLocation">
	///		The expected Location.
	/// </param>
	private static void AssertRedirectsTo(
		HttpResponseMessage response,
		string expectedLocation)
	{
		response.StatusCode.Should().Be(HttpStatusCode.Found);
		(response.Headers.Location?.OriginalString).Should().Be(expectedLocation);
	}

	/// <summary>
	///		Sends <c>GET /auth/login</c> with a return URL through the host's browser.
	/// </summary>
	/// <param name="host">
	///		The host whose browser sends the request.
	/// </param>
	/// <param name="returnUrl">
	///		The return URL, unencoded.
	/// </param>
	/// <returns>
	///		The app's response, unfollowed.
	/// </returns>
	private Task<HttpResponseMessage> GetLoginAsync(
		ClientAppHost host,
		string returnUrl) =>
		host.GetAppAsync(
			$"{DmAuthDefaults.LoginPath}?returnUrl={Uri.EscapeDataString(returnUrl)}",
			TestCancellationToken);

	/// <summary>
	///		Starts a client app that lists the given origins, and signs its user in.
	/// </summary>
	/// <param name="allowedReturnOrigins">
	///		The origins to list; none leaves the setting at its default.
	/// </param>
	/// <returns>
	///		The started host.
	/// </returns>
	private Task<ClientAppHost> StartSignedInHostAsync(params string[] allowedReturnOrigins) =>
		SignedInClientApp.StartAsync(
			factory,
			options =>
			{
				foreach (var origin in allowedReturnOrigins)
				{
					options.AllowedReturnOrigins.Add(origin);
				}
			},
			services =>
			{
			},
			TestCancellationToken);
}
