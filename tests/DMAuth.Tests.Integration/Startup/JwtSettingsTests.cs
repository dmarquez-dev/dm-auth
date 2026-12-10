using DMAuth.Application.Common.Settings;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;

namespace DMAuth.Tests.Integration.Startup;

/// <summary>
///		Integration tests for the startup validation of the <c>Jwt</c> configuration section bound
///		into <see cref="JwtSettings"/>.
/// </summary>
public class JwtSettingsTests
{
	[Fact]
	public void Startup_WithRsaPrivateKeyPemUnset_ThrowsOptionsValidationException()
	{
		// Arrange
		// StartupFailureTestFactory surfaces the validation failure even when the entry point
		// disposes the host before the test host starts it.
		using var baseFactory = new StartupFailureTestFactory();
		using var factory = baseFactory.WithWebHostBuilder(builder =>
			builder.UseSetting("Jwt:RsaPrivateKeyPem", string.Empty));

		// Act
		var act = () =>
			factory.CreateClient();

		// Assert
		act.Should()
			.Throw<OptionsValidationException>()
			.Which.Failures.Should().Contain("Jwt:RsaPrivateKeyPem must be set.");
	}

	[Fact]
	public void Startup_WithIssuerUnset_ThrowsOptionsValidationException()
	{
		// Arrange
		using var baseFactory = new StartupFailureTestFactory();
		using var factory = baseFactory.WithWebHostBuilder(builder =>
			builder.UseSetting("Jwt:Issuer", string.Empty));

		// Act
		var act = () =>
			factory.CreateClient();

		// Assert
		act.Should()
			.Throw<OptionsValidationException>()
			.Which.Failures.Should().Contain("Jwt:Issuer must be set.");
	}

	[Fact]
	public void Startup_WithAudienceUnset_ThrowsOptionsValidationException()
	{
		// Arrange
		using var baseFactory = new StartupFailureTestFactory();
		using var factory = baseFactory.WithWebHostBuilder(builder =>
			builder.UseSetting("Jwt:Audience", string.Empty));

		// Act
		var act = () =>
			factory.CreateClient();

		// Assert
		act.Should()
			.Throw<OptionsValidationException>()
			.Which.Failures.Should().Contain("Jwt:Audience must be set.");
	}

	[Fact]
	public void Startup_WithAccessTokenExpiryMinutesOfZero_ThrowsOptionsValidationException()
	{
		// Arrange
		using var baseFactory = new StartupFailureTestFactory();
		using var factory = baseFactory.WithWebHostBuilder(builder =>
			builder.UseSetting("Jwt:AccessTokenExpiryMinutes", "0"));

		// Act
		var act = () =>
			factory.CreateClient();

		// Assert
		act.Should()
			.Throw<OptionsValidationException>()
			.Which.Failures.Should().Contain("Jwt:AccessTokenExpiryMinutes must be at least 1.");
	}

	[Fact]
	public void Startup_WithIdTokenExpiryMinutesOfZero_ThrowsOptionsValidationException()
	{
		// Arrange
		using var baseFactory = new StartupFailureTestFactory();
		using var factory = baseFactory.WithWebHostBuilder(builder =>
			builder.UseSetting("Jwt:IdTokenExpiryMinutes", "0"));

		// Act
		var act = () =>
			factory.CreateClient();

		// Assert
		act.Should()
			.Throw<OptionsValidationException>()
			.Which.Failures.Should().Contain("Jwt:IdTokenExpiryMinutes must be at least 1.");
	}
}
