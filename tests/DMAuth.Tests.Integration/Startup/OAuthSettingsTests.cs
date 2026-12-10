using DMAuth.Application.Common.Settings;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;

namespace DMAuth.Tests.Integration.Startup;

/// <summary>
///		Integration tests for the startup validation of the <c>OAuth</c> configuration section bound
///		into <see cref="OAuthSettings"/>.
/// </summary>
public class OAuthSettingsTests
{
	[Fact]
	public void Startup_WithClientIdPrefixUnset_ThrowsOptionsValidationException()
	{
		// Arrange
		// StartupFailureTestFactory surfaces the validation failure even when the entry point
		// disposes the host before the test host starts it.
		using var baseFactory = new StartupFailureTestFactory();
		using var factory = baseFactory.WithWebHostBuilder(builder =>
			builder.UseSetting("OAuth:ClientIdPrefix", string.Empty));

		// Act
		var act = () =>
			factory.CreateClient();

		// Assert
		act.Should()
			.Throw<OptionsValidationException>()
			.Which.Failures.Should().Contain("OAuth:ClientIdPrefix must be set.");
	}
}
