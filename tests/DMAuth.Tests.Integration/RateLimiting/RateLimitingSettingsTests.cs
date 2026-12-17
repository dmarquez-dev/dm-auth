using DMAuth.Infrastructure.Persistence;
using DMAuth.Tests.Integration.Common;
using DMAuth.Web.Common.Settings;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace DMAuth.Tests.Integration.RateLimiting;

/// <summary>
///		Integration tests for binding and validating the <c>RateLimiting</c> configuration section
///		into <see cref="RateLimitingSettings"/>.
/// </summary>
public class RateLimitingSettingsTests
{
	[Fact]
	public void Startup_WithNoRateLimitingOverride_BindsTheAppSettingsDefaults()
	{
		// Arrange
		// Built from WebApplicationFactory directly, not IntegrationTestFactory, whose permit-limit
		// overrides would mask the appsettings files. Only Key Vault, the signing key and the
		// database are replaced; no RateLimiting key is set by the test.
		var databaseName = Guid.NewGuid().ToString();
		using var baseFactory = new WebApplicationFactory<Program>();
		using var factory = baseFactory.WithWebHostBuilder(builder =>
		{
			builder.UseSetting("KeyVault:Enabled", "false");
			builder.UseSetting("Jwt:RsaPrivateKeyPem", IntegrationTestFactory.TestRsaPrivateKeyPem);
			builder.ConfigureTestServices(services =>
			{
				services.RemoveAll<DbContextOptions<DmAuthDbContext>>();
				services.RemoveAll<IDbContextOptionsConfiguration<DmAuthDbContext>>();
				services.AddDbContext<DmAuthDbContext>(options =>
					options.UseInMemoryDatabase(databaseName));
			});
		});

		// Act
		var settings = factory.Services
			.GetRequiredService<IOptions<RateLimitingSettings>>()
			.Value;

		// Assert
		settings.Login.PermitLimit.Should().Be(10);
		settings.Login.WindowSeconds.Should().Be(60);
		settings.Register.PermitLimit.Should().Be(10);
		settings.Register.WindowSeconds.Should().Be(60);
		settings.Token.PermitLimit.Should().Be(30);
		settings.Token.WindowSeconds.Should().Be(60);
		settings.Revoke.PermitLimit.Should().Be(30);
		settings.Revoke.WindowSeconds.Should().Be(60);
		settings.LoginAccount.PermitLimit.Should().Be(10);
		settings.LoginAccount.WindowSeconds.Should().Be(900);
		settings.PasswordCheck.PermitLimit.Should().Be(10);
		settings.PasswordCheck.WindowSeconds.Should().Be(900);
	}

	[Theory]
	[InlineData("RateLimiting:Login:PermitLimit")]
	[InlineData("RateLimiting:Login:WindowSeconds")]
	[InlineData("RateLimiting:LoginAccount:PermitLimit")]
	[InlineData("RateLimiting:LoginAccount:WindowSeconds")]
	[InlineData("RateLimiting:Register:PermitLimit")]
	[InlineData("RateLimiting:Register:WindowSeconds")]
	[InlineData("RateLimiting:Token:PermitLimit")]
	[InlineData("RateLimiting:Token:WindowSeconds")]
	[InlineData("RateLimiting:Revoke:PermitLimit")]
	[InlineData("RateLimiting:Revoke:WindowSeconds")]
	[InlineData("RateLimiting:PasswordCheck:PermitLimit")]
	[InlineData("RateLimiting:PasswordCheck:WindowSeconds")]
	public void Startup_WithRateLimitingValueOfZero_ThrowsOptionsValidationException(string key)
	{
		// Arrange
		// StartupFailureTestFactory surfaces the validation failure even when the entry point
		// disposes the host before the test host starts it.
		using var baseFactory = new StartupFailureTestFactory();
		using var factory = baseFactory.WithWebHostBuilder(builder =>
			builder.UseSetting(key, "0"));

		// Act
		var act = () =>
			factory.CreateClient();

		// Assert
		act.Should()
			.Throw<OptionsValidationException>();
	}

	[Fact]
	public void Startup_WithIntegrationTestFactory_BindsEveryPermitLimitToOneMillion()
	{
		// Arrange
		using var factory = new IntegrationTestFactory();

		// Act
		var settings = factory.Services
			.GetRequiredService<IOptions<RateLimitingSettings>>()
			.Value;

		// Assert
		settings.Login.PermitLimit.Should().Be(1000000);
		settings.LoginAccount.PermitLimit.Should().Be(1000000);
		settings.Register.PermitLimit.Should().Be(1000000);
		settings.Token.PermitLimit.Should().Be(1000000);
		settings.Revoke.PermitLimit.Should().Be(1000000);
		settings.PasswordCheck.PermitLimit.Should().Be(1000000);
	}
}
