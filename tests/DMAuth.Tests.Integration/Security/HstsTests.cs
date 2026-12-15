using System.Net;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DMAuth.Tests.Integration.Security;

/// <summary>
///		Integration tests for the Strict-Transport-Security header the API sends on HTTPS responses.
///		Each test derives a host from <see cref="IntegrationTestFactory"/> in a named environment and
///		requests the discovery document over HTTPS on a host name that HSTS does not exclude, because
///		the HSTS middleware never sends the header to localhost, 127.0.0.1 or [::1].
/// </summary>
public class HstsTests(IntegrationTestFactory factory)
	: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	/// <summary>
	///		An HTTPS base address on a host name that is not one HSTS excludes by default.
	/// </summary>
	private static readonly Uri _httpsBaseAddress = new("https://test.dmauth.local");

	[Fact]
	public async Task Discovery_OverHttpsOutsideDevelopment_SendsStrictTransportSecurity()
	{
		// Arrange
		// The factory's host otherwise runs in Development, so the derived host names Production.
		// Only the Development appsettings file sets the JWT issuer and audience that startup
		// validation requires, so the derived host supplies the values the factory signs with.
		using var productionFactory = factory.WithWebHostBuilder(builder =>
			builder
				.UseEnvironment("Production")
				.UseSetting("Jwt:Issuer", _httpsBaseAddress.OriginalString)
				.UseSetting("Jwt:Audience", _httpsBaseAddress.OriginalString));
		var client = productionFactory.CreateClient(new WebApplicationFactoryClientOptions
		{
			BaseAddress = _httpsBaseAddress,
			AllowAutoRedirect = false
		});

		// Act
		var response = await client.GetAsync(
			"/.well-known/openid-configuration",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		response.Headers
			.TryGetValues("Strict-Transport-Security", out var headerValues)
			.Should()
			.BeTrue("an HTTPS response outside Development must carry HSTS");
		headerValues.Should()
			.ContainSingle()
			.Which.Should()
			.Be("max-age=63072000; includeSubDomains");
	}

	[Fact]
	public async Task Discovery_OverHttpsInDevelopment_SendsNoStrictTransportSecurity()
	{
		// Arrange
		using var developmentFactory = factory.WithWebHostBuilder(builder =>
			builder.UseEnvironment("Development"));
		var client = developmentFactory.CreateClient(new WebApplicationFactoryClientOptions
		{
			BaseAddress = _httpsBaseAddress,
			AllowAutoRedirect = false
		});

		// Act
		var response = await client.GetAsync(
			"/.well-known/openid-configuration",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		response.Headers
			.Contains("Strict-Transport-Security")
			.Should()
			.BeFalse("a Development response must not pin the browser to HTTPS");
	}
}
