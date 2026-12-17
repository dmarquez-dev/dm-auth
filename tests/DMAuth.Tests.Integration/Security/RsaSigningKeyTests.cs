using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using DMAuth.Application.Common.Settings;
using DMAuth.Infrastructure;
using DMAuth.Infrastructure.Security;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DMAuth.Tests.Integration.Security;

/// <summary>
///		Integration tests for <see cref="RsaSigningKey"/>: its disposal with the container that
///		<see cref="DependencyInjection.AddInfrastructure"/> registers it in, and its signing through
///		a provider factory of its own rather than Microsoft.IdentityModel's process-wide cache.
/// </summary>
public class RsaSigningKeyTests
{
	private const string TestIssuer = "https://test.dmauth.local";

	[Fact]
	public void AddInfrastructure_WhenServiceProviderIsDisposed_DisposesTheSigningRsa()
	{
		// Arrange
		var configuration = new ConfigurationBuilder()
			.AddInMemoryCollection(new Dictionary<string, string?>
			{
				["KeyVault:Enabled"] = "false",
				["Jwt:RsaPrivateKeyPem"] = IntegrationTestFactory.TestRsaPrivateKeyPem,
				["Jwt:Issuer"] = TestIssuer,
				["Jwt:Audience"] = TestIssuer,
				["Jwt:AccessTokenExpiryMinutes"] = "15",
				["Jwt:IdTokenExpiryMinutes"] = "60"
			})
			.Build();
		var services = new ServiceCollection()
			.AddLogging();
		services.AddInfrastructure(configuration);
		var serviceProvider = services.BuildServiceProvider();
		var signingKey = serviceProvider.GetRequiredService<RsaSigningKey>();

		// Act
		serviceProvider.Dispose();

		// Assert
		var act = () =>
			signingKey.Rsa.ExportParameters(includePrivateParameters: false);
		act.Should().Throw<ObjectDisposedException>();
	}

	[Fact]
	public void SigningCredentials_AfterAnotherHolderOfTheSameKeyIsDisposed_StillSignTokens()
	{
		// Arrange
		// A key of this test's own, so no signature provider another test cached shares its thumbprint.
		string privateKeyPem;
		using (var rsa = RSA.Create(2048))
		{
			privateKeyPem = rsa.ExportRSAPrivateKeyPem();
		}

		var settings = new JwtSettings
		{
			RsaPrivateKeyPem = privateKeyPem,
			Issuer = TestIssuer,
			Audience = TestIssuer
		};
		var tokenHandler = new JwtSecurityTokenHandler();
		var firstSigningKey = new RsaSigningKey(settings);
		using var secondSigningKey = new RsaSigningKey(settings);

		tokenHandler.WriteToken(CreateToken(firstSigningKey));
		firstSigningKey.Dispose();

		// Act
		var act = () =>
			tokenHandler.WriteToken(CreateToken(secondSigningKey));

		// Assert
		act.Should().NotThrow()
			.Which.Should().NotBeNullOrEmpty();
	}

	private static JwtSecurityToken CreateToken(RsaSigningKey signingKey) =>
		new(
			issuer: TestIssuer,
			audience: TestIssuer,
			claims: [],
			notBefore: DateTime.UtcNow,
			expires: DateTime.UtcNow.AddMinutes(5),
			signingCredentials: signingKey.SigningCredentials);
}
