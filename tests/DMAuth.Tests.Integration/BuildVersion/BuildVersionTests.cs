using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace DMAuth.Tests.Integration.BuildVersion;

/// <summary>
///		Integration tests for GET /api/version.
/// </summary>
/// <param name="factory">
///		The test server fixture shared by the tests of this class.
/// </param>
public class BuildVersionTests(
	IntegrationTestFactory factory)
		: IntegrationTestBase, IClassFixture<IntegrationTestFactory>
{
	/// <summary>
	///		Verifies that a caller with no session reads the version of a build given no version,
	///		as a JSON body whose only property is the version.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task GetVersion_WhenAnonymous_Returns200WithDevVersion()
	{
		// Arrange
		var anonymousClient = factory.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false
		});

		// Act
		var response = await anonymousClient.GetAsync(
			"/api/version",
			TestCancellationToken);

		// Assert
		response.StatusCode.Should().Be(HttpStatusCode.OK);
		var body = await response.Content.ReadFromJsonAsync<JsonElement>(TestCancellationToken);
		body.ValueKind.Should().Be(JsonValueKind.Object);
		body.EnumerateObject()
			.Select(property =>
				property.Name)
			.Should()
			.Equal("version");
		body.GetProperty("version").GetString().Should().Be("1.0.0-dev");
	}
}
