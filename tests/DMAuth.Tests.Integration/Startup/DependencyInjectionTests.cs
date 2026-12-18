using DMAuth.Application.Common.Interfaces;
using DMAuth.Infrastructure;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DMAuth.Tests.Integration.Startup;

/// <summary>
///		Integration tests for the Data Protection key ring registered by
///		<see cref="DependencyInjection.AddInfrastructure"/>. The Key Vault switch-on path is tested on
///		a plain <see cref="ServiceCollection"/>, because every test host turns the switch off; the
///		switch-off path is tested on both a plain collection and an <see cref="IntegrationTestFactory"/> host.
///		Also covers the lifetime <see cref="DependencyInjection.AddInfrastructure"/> gives the token service.
/// </summary>
public class DependencyInjectionTests
{
	private const string DataProtectionKeyId = "https://example.vault.azure.net/keys/dataprotection";

	private const string MissingKeyIdMessage =
		"KeyVault:DataProtectionKeyId must be the absolute https URI of a Key Vault key when KeyVault:Enabled is true.";

	[Fact]
	public void AddInfrastructure_WithKeyVaultEnabledAndHttpsKeyId_ConfiguresAzureKeyVaultXmlEncryptor()
	{
		// Arrange
		var configuration = CreateConfiguration(new Dictionary<string, string?>
		{
			["KeyVault:Enabled"] = "true",
			["KeyVault:DataProtectionKeyId"] = DataProtectionKeyId
		});
		var services = new ServiceCollection()
			.AddLogging();

		// Act
		services.AddInfrastructure(configuration);
		using var serviceProvider = services.BuildServiceProvider();
		var keyManagementOptions = serviceProvider
			.GetRequiredService<IOptions<KeyManagementOptions>>()
			.Value;

		// Assert
		keyManagementOptions.XmlEncryptor.Should().NotBeNull();
		keyManagementOptions.XmlEncryptor!.GetType().FullName.Should()
			.Be("Azure.Extensions.AspNetCore.DataProtection.Keys.AzureKeyVaultXmlEncryptor");
	}

	[Fact]
	public void AddInfrastructure_WithKeyVaultEnabledAndHttpsKeyId_SetsApplicationDiscriminatorToDMAuth()
	{
		// Arrange
		var configuration = CreateConfiguration(new Dictionary<string, string?>
		{
			["KeyVault:Enabled"] = "true",
			["KeyVault:DataProtectionKeyId"] = DataProtectionKeyId
		});
		var services = new ServiceCollection()
			.AddLogging();

		// Act
		services.AddInfrastructure(configuration);
		using var serviceProvider = services.BuildServiceProvider();
		var dataProtectionOptions = serviceProvider
			.GetRequiredService<IOptions<DataProtectionOptions>>()
			.Value;

		// Assert
		dataProtectionOptions.ApplicationDiscriminator.Should().Be("DMAuth");
	}

	[Fact]
	public void AddInfrastructure_WithKeyVaultEnabledAndNoKeyId_ThrowsInvalidOperationException()
	{
		// Arrange
		var configuration = CreateConfiguration(new Dictionary<string, string?>
		{
			["KeyVault:Enabled"] = "true"
		});
		var services = new ServiceCollection()
			.AddLogging();

		// Act
		var act = () =>
			services.AddInfrastructure(configuration);

		// Assert
		act.Should()
			.Throw<InvalidOperationException>()
			.Which.Message.Should().Be(MissingKeyIdMessage);
	}

	[Theory]
	[InlineData("")]
	[InlineData("not a uri")]
	[InlineData("/keys/dataprotection")]
	[InlineData("http://example.vault.azure.net/keys/dataprotection")]
	public void AddInfrastructure_WithKeyVaultEnabledAndMalformedKeyId_ThrowsInvalidOperationException(string dataProtectionKeyId)
	{
		// Arrange
		var configuration = CreateConfiguration(new Dictionary<string, string?>
		{
			["KeyVault:Enabled"] = "true",
			["KeyVault:DataProtectionKeyId"] = dataProtectionKeyId
		});
		var services = new ServiceCollection()
			.AddLogging();

		// Act
		var act = () =>
			services.AddInfrastructure(configuration);

		// Assert
		act.Should()
			.Throw<InvalidOperationException>()
			.Which.Message.Should().Be(MissingKeyIdMessage);
	}

	[Fact]
	public void AddInfrastructure_WithKeyVaultSwitchUnsetAndNoKeyId_ThrowsInvalidOperationException()
	{
		// Arrange
		// Neither KeyVault key is present, so the switch takes its code default, on. A test host
		// cannot exercise this, because appsettings.json declares the switch.
		var configuration = CreateConfiguration(new Dictionary<string, string?>());
		var services = new ServiceCollection()
			.AddLogging();

		// Act
		var act = () =>
			services.AddInfrastructure(configuration);

		// Assert
		act.Should()
			.Throw<InvalidOperationException>()
			.Which.Message.Should().Be(MissingKeyIdMessage);
	}

	[Fact]
	public void AddInfrastructure_WithKeyVaultDisabledAndNoKeyId_ConfiguresNoXmlEncryptor()
	{
		// Arrange
		var configuration = CreateConfiguration(new Dictionary<string, string?>
		{
			["KeyVault:Enabled"] = "false"
		});
		var services = new ServiceCollection()
			.AddLogging();

		// Act
		var act = () =>
			services.AddInfrastructure(configuration);

		// Assert
		act.Should().NotThrow();
		using var serviceProvider = services.BuildServiceProvider();
		serviceProvider
			.GetRequiredService<IOptions<KeyManagementOptions>>()
			.Value
			.XmlEncryptor.Should().BeNull();
	}

	[Fact]
	public void Startup_WithIntegrationTestFactory_SetsApplicationDiscriminatorToDMAuth()
	{
		// Arrange
		using var factory = new IntegrationTestFactory();

		// Act
		var dataProtectionOptions = factory.Services
			.GetRequiredService<IOptions<DataProtectionOptions>>()
			.Value;

		// Assert
		dataProtectionOptions.ApplicationDiscriminator.Should().Be("DMAuth");
	}

	[Fact]
	public void Startup_WithIntegrationTestFactory_ConfiguresNoXmlEncryptor()
	{
		// Arrange
		using var factory = new IntegrationTestFactory();

		// Act
		var keyManagementOptions = factory.Services
			.GetRequiredService<IOptions<KeyManagementOptions>>()
			.Value;

		// Assert
		keyManagementOptions.XmlEncryptor.Should().BeNull();
	}

	[Fact]
	public void AddInfrastructure_ResolvingTokenServiceFromTwoScopes_ReturnsTheSameInstance()
	{
		// Arrange
		var configuration = CreateConfiguration(new Dictionary<string, string?>
		{
			["KeyVault:Enabled"] = "false",
			["Jwt:RsaPrivateKeyPem"] = IntegrationTestFactory.TestRsaPrivateKeyPem,
			["Jwt:Issuer"] = "https://test.dmauth.local",
			["Jwt:Audience"] = "https://test.dmauth.local",
			["Jwt:AccessTokenExpiryMinutes"] = "15",
			["Jwt:IdTokenExpiryMinutes"] = "60"
		});
		var services = new ServiceCollection()
			.AddLogging();
		services.AddInfrastructure(configuration);
		using var serviceProvider = services.BuildServiceProvider();
		using var firstScope = serviceProvider.CreateScope();
		using var secondScope = serviceProvider.CreateScope();

		// Act
		var firstTokenService = firstScope.ServiceProvider.GetRequiredService<ITokenService>();
		var secondTokenService = secondScope.ServiceProvider.GetRequiredService<ITokenService>();

		// Assert
		secondTokenService.Should().BeSameAs(firstTokenService);
	}

	private static IConfiguration CreateConfiguration(Dictionary<string, string?> settings) =>
		new ConfigurationBuilder()
			.AddInMemoryCollection(settings)
			.Build();
}
