using System.Net;
using System.Text;
using DMAuth.AspNetCore;
using DMAuth.Tests.Integration.AspNetCore.Common;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;

namespace DMAuth.Tests.Integration.AspNetCore;

/// <summary>
///		End-to-end tests of a client app with <see cref="DmAuthOptions.ApiMode"/> set, against the
///		DM Auth host in-process.
/// </summary>
public class DmAuthApiModeTests(IntegrationTestFactory factory)
	: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	private const string SignInRequiredTitle = "Sign-in is required.";

	[Fact]
	public async Task ProtectedRequest_WhenNotSignedInInApiMode_Returns401ProblemDetails()
	{
		// Arrange
		await using var host = await StartHostAsync();

		// Act
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);

		// Assert
		await response.ShouldBeProblemAsync(
			HttpStatusCode.Unauthorized,
			SignInRequiredTitle,
			TestCancellationToken);
	}

	[Fact]
	public async Task ForbiddenRequest_WhenSignedInInApiMode_Returns403ProblemDetails()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();

		// Act
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.ForbiddenPath,
			TestCancellationToken);

		// Assert
		await response.ShouldBeProblemAsync(
			HttpStatusCode.Forbidden,
			"Access is denied.",
			TestCancellationToken);
	}

	[Fact]
	public async Task Login_InApiMode_ChallengesDmAuthAndSignsIn()
	{
		// Arrange
		await using var host = await StartHostAsync();

		// Act
		using var challenge = await host.GetAppAsync(
			DmAuthDefaults.LoginPath,
			TestCancellationToken);
		challenge.StatusCode.Should().Be(HttpStatusCode.Found);
		using var callback = await host.SignInAsync(
			DmAuthDefaults.LoginPath,
			TestCancellationToken);
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);

		// Assert
		challenge.Headers.Location!.OriginalString.Should().StartWith(
			"https://test.dmauth.local/connect/authorize?");
		callback.StatusCode.Should().Be(HttpStatusCode.Found);
		response.StatusCode.Should().Be(HttpStatusCode.OK);
	}

	[Fact]
	public async Task AuthenticatedRequest_WhenRefreshUnreachableInApiMode_Returns503ProblemDetailsAndKeepsCookie()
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
		await response.ShouldBeProblemAsync(
			HttpStatusCode.ServiceUnavailable,
			ProblemDetailsResponses.RefreshUnavailableTitle,
			TestCancellationToken);
		SetCookieHeaders.Deletes(response, DmAuthDefaults.SessionCookieName).Should().BeFalse();
		host.BrowserHasSessionCookie().Should().BeTrue();
	}

	[Fact]
	public async Task AuthenticatedRequest_WhenRefreshRefusedInApiMode_Returns401ProblemDetailsAndDeletesCookie()
	{
		// Arrange
		await using var host = await StartSignedInHostAsync();
		host.AdvanceClockPastExpiry(await host.GetSavedTokensAsync(TestCancellationToken));
		host.Backchannel.AnswerTokenRequests(() =>
			new HttpResponseMessage(HttpStatusCode.BadRequest)
			{
				Content = new StringContent(
					"""{"error":"invalid_grant"}""",
					Encoding.UTF8,
					"application/json"),
			});

		// Act
		using var response = await host.GetAppAsync(
			ClientAppEndpoints.ProtectedPath,
			TestCancellationToken);

		// Assert
		await response.ShouldBeProblemAsync(
			HttpStatusCode.Unauthorized,
			SignInRequiredTitle,
			TestCancellationToken);
		SetCookieHeaders.Deletes(response, DmAuthDefaults.SessionCookieName).Should().BeTrue();
	}

	private static void EnableApiMode(DmAuthOptions options) =>
		options.ApiMode = true;

	private Task<ClientAppHost> StartHostAsync() =>
		ClientAppHost.StartAsync(
			factory,
			EnableApiMode,
			services =>
			{
			},
			app =>
			{
				ClientAppEndpoints.Map(app);
				app.MapDmAuthEndpoints();
			},
			TestCancellationToken);

	private Task<ClientAppHost> StartSignedInHostAsync() =>
		SignedInClientApp.StartAsync(
			factory,
			EnableApiMode,
			services =>
			{
			},
			TestCancellationToken);
}
