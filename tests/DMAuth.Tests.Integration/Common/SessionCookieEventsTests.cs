using System.Security.Claims;
using DMAuth.Web.Common.Authentication;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace DMAuth.Tests.Integration.Common;

/// <summary>
///		Integration tests for <see cref="SessionCookieEvents"/>, driven through the cookie scheme of a
///		host built by <see cref="IntegrationTestFactory"/>. No endpoint of the API forbids through the
///		cookie scheme, so these tests run on a request context whose services come from a scope of
///		that host: the forbid goes through the scheme's handler, and principal validation calls the
///		events the host resolves.
///		The rejection of a session whose user no longer exists is tested end to end in
///		<c>DeleteUserAccountTests</c>, and the 401 login challenge by the unauthenticated logout and
///		delete tests.
/// </summary>
/// <param name="factory">
///		The test server fixture shared by the tests of this class.
/// </param>
public class SessionCookieEventsTests(
	IntegrationTestFactory factory)
		: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	/// <summary>
	///		Verifies that a forbid on the cookie scheme answers 403 without redirecting to an
	///		access-denied page, so the response carries no Location header.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task RedirectToAccessDenied_WhenCookieSchemeForbids_Returns403WithoutLocation()
	{
		// Arrange
		await using var scope = factory.Services.CreateAsyncScope();
		var httpContext = CreateHttpContext(scope.ServiceProvider);

		// Act
		await httpContext.ForbidAsync(CookieAuthenticationDefaults.AuthenticationScheme);

		// Assert
		httpContext.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
		httpContext.Response.Headers.ContainsKey(HeaderNames.Location).Should().BeFalse();
	}

	/// <summary>
	///		Verifies that a session principal without a user id claim is rejected and signed out
	///		without looking up a user, so the response expires the session cookie.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task ValidatePrincipal_WithoutUserIdClaim_RejectsPrincipalAndExpiresSessionCookie()
	{
		// Arrange
		await using var scope = factory.Services.CreateAsyncScope();
		var httpContext = CreateHttpContext(scope.ServiceProvider);
		var scheme = await scope.ServiceProvider
			.GetRequiredService<IAuthenticationSchemeProvider>()
			.GetSchemeAsync(CookieAuthenticationDefaults.AuthenticationScheme);
		var options = scope.ServiceProvider
			.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
			.Get(CookieAuthenticationDefaults.AuthenticationScheme);
		var principal = new ClaimsPrincipal(new ClaimsIdentity(
			[new Claim(ClaimTypes.Name, "no-user-id")],
			CookieAuthenticationDefaults.AuthenticationScheme));
		var context = new CookieValidatePrincipalContext(
			httpContext,
			scheme!,
			options,
			new AuthenticationTicket(
				principal,
				CookieAuthenticationDefaults.AuthenticationScheme));
		var sessionCookieEvents = scope.ServiceProvider.GetRequiredService<SessionCookieEvents>();

		// Act
		await sessionCookieEvents.ValidatePrincipal(context);

		// Assert
		context.Principal.Should().BeNull();
		var setCookieValues = httpContext.Response.Headers.SetCookie
			.OfType<string>()
			.ToList();
		SetCookieHeaderValue.ParseList(setCookieValues)
			.Should().ContainSingle(cookie =>
				cookie.Name.Value == options.Cookie.Name
					&& cookie.Expires.HasValue
					&& cookie.Expires.Value < DateTimeOffset.UtcNow);
	}

	private static DefaultHttpContext CreateHttpContext(IServiceProvider requestServices)
	{
		var httpContext = new DefaultHttpContext
		{
			RequestServices = requestServices
		};
		httpContext.Request.Scheme = "https";
		httpContext.Request.Host = new HostString("localhost");
		httpContext.Request.Path = "/api/users/me";

		return httpContext;
	}
}
