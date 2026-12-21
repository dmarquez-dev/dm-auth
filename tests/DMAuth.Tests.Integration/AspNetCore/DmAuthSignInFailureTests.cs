using System.Net;
using DMAuth.AspNetCore;
using DMAuth.Tests.Integration.AspNetCore.Common;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;

namespace DMAuth.Tests.Integration.AspNetCore;

/// <summary>
///		End-to-end tests of a <c>/signin-oidc</c> callback that fails, in a client app signing in
///		against the DM Auth host in-process.
/// </summary>
public class DmAuthSignInFailureTests(IntegrationTestFactory factory)
	: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	[Fact]
	public async Task SignInCallback_WhenAccessDeniedWithFailureRedirect_RedirectsToConfiguredUri()
	{
		// Arrange
		await using var host = await StartHostAsync(options =>
			options.SignInFailureRedirectUri = "https://client.test/signed-out");
		var state = await StartSignInAsync(host);

		// Act
		using var response = await host.GetAppAsync(
			$"/signin-oidc?error=access_denied&state={Uri.EscapeDataString(state)}",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Found);
		response.Headers.Location!.OriginalString.Should().Be("https://client.test/signed-out");
		host.LogEntries.Should().ContainSingle(entry =>
				entry.Category.StartsWith("DMAuth.AspNetCore", StringComparison.Ordinal))
			.Which.Level.Should().Be(LogLevel.Warning);
	}

	[Fact]
	public async Task SignInCallback_WhenStateInvalidWithFailureRedirect_RedirectsToConfiguredUri()
	{
		// Arrange
		await using var host = await StartHostAsync(options =>
			options.SignInFailureRedirectUri = "/signed-out");

		// Act
		using var response = await host.GetAppAsync(
			"/signin-oidc?code=x&state=not-a-state",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.Found);
		response.Headers.Location!.OriginalString.Should().Be("/signed-out");
	}

	// The client-app host runs in Development, whose exception page answers the handler's
	// exception with 500.
	[Fact]
	public async Task SignInCallback_WhenAccessDeniedWithoutFailureRedirect_DoesNotRedirect()
	{
		// Arrange
		await using var host = await StartHostAsync(options =>
		{
		});
		var state = await StartSignInAsync(host);

		// Act
		using var response = await host.GetAppAsync(
			$"/signin-oidc?error=access_denied&state={Uri.EscapeDataString(state)}",
			TestCancellationToken);

		// Assert
		((int)response.StatusCode).Should().NotBeInRange(300, 399);
		response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
		response.Headers.Location.Should().BeNull();
	}

	private async Task<string> StartSignInAsync(ClientAppHost host)
	{
		using var challenge = await host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);

		challenge.StatusCode.Should().Be(HttpStatusCode.Found);
		challenge.Headers.Location!.OriginalString.Should().StartWith(
			$"{ClientAppHost.DmAuthOrigin}/connect/authorize?");

		return QueryHelpers.ParseQuery(challenge.Headers.Location.Query)["state"].ToString();
	}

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
