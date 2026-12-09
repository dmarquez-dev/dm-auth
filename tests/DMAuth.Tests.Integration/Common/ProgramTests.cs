using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Options;

namespace DMAuth.Tests.Integration.Common;

/// <summary>
///		Integration tests for the startup configuration in Program.cs.
///		These tests build the host through <see cref="WebApplicationFactory{TEntryPoint}"/>
///		directly, not <see cref="IntegrationTestFactory"/>, so the Key Vault switch is never
///		turned off by the test host.
/// </summary>
public class ProgramTests
	: IDisposable
{
	/// <summary>
	///		An empty directory used as a content root that holds no appsettings files.
	/// </summary>
	private readonly DirectoryInfo _emptyContentRoot = Directory.CreateTempSubdirectory();

	[Fact]
	public void Startup_WithEmptyKeyVaultConnectionStringAndSwitchUnset_ThrowsInvalidOperationException()
	{
		// Arrange
		// Development turns the Key Vault switch off in its appsettings file, so the host runs as
		// Production, where no configuration source sets the switch and Program.cs's default applies.
		using var baseFactory = new WebApplicationFactory<Program>();
		using var factory = baseFactory.WithWebHostBuilder(builder =>
			builder
				.UseEnvironment("Production")
				.UseSetting("ConnectionStrings:KeyVault", string.Empty));

		// Act
		var act = () =>
			factory.CreateClient();

		// Assert
		act.Should()
			.Throw<InvalidOperationException>()
			.WithMessage("*Key Vault connection string cannot be empty.*");
	}

	[Fact]
	public void Startup_WithNoAppSettingsFiles_ThrowsInvalidOperationException()
	{
		// Arrange
		// With no appsettings files the Key Vault switch and connection string are both absent,
		// so startup depends on the default Program.cs applies to the switch.
		using var baseFactory = new WebApplicationFactory<Program>();
		using var factory = baseFactory.WithWebHostBuilder(builder =>
			builder.UseContentRoot(_emptyContentRoot.FullName));

		// Act
		var act = () =>
			factory.CreateClient();

		// Assert
		act.Should()
			.Throw<InvalidOperationException>()
			.WithMessage("*Key Vault connection string cannot be empty.*");
	}

	[Fact]
	public void Startup_WithMalformedClientBaseUrl_ThrowsOptionsValidationException()
	{
		// Arrange
		// StartupFailureTestFactory, an IntegrationTestFactory, turns the Key Vault switch off, so the
		// only startup failure left to observe is the Client:BaseUrl validation. It also surfaces that
		// failure when the entry point disposes the host before the test host starts it.
		using var baseFactory = new StartupFailureTestFactory();
		using var factory = baseFactory.WithWebHostBuilder(builder =>
			builder.UseSetting("Client:BaseUrl", "not a url"));

		// Act
		var act = () =>
			factory.CreateClient();

		// Assert
		act.Should()
			.Throw<OptionsValidationException>();
	}

	/// <summary>
	///		Deletes the empty content root created for this test instance.
	/// </summary>
	public void Dispose()
	{
		_emptyContentRoot.Delete(recursive: true);
	}
}
