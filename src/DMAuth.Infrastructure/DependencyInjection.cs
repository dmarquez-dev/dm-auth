using Azure.Identity;
using DMAuth.Application.Common.Interfaces;
using DMAuth.Application.Common.Settings;
using DMAuth.Domain.Interfaces;
using DMAuth.Infrastructure.Persistence;
using DMAuth.Infrastructure.Persistence.Repositories;
using DMAuth.Infrastructure.Security;
using DMAuth.Infrastructure.Services;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DMAuth.Infrastructure;

/// <summary>
///		Registers infrastructure-layer services into the dependency injection container.
/// </summary>
public static class DependencyInjection
{
	/// <summary>
	///		Adds infrastructure services including the EF Core database context.
	///		Configures the Data Protection key ring, which is named for the application and,
	///		when Key Vault is enabled, encrypted with a Key Vault key.
	///		Validates the JWT and OAuth settings at startup.
	///		Registers the RSA signing key holder and the token service as singletons, so the
	///		signing key is imported once per process and disposed with the container.
	/// </summary>
	/// <param name="services">
	///		The service collection to register services into.
	/// </param>
	/// <param name="configuration">
	///		The application configuration containing connection strings, Key Vault,
	///		JWT and OAuth settings.
	/// </param>
	/// <returns>
	///		The service collection for chaining.
	/// </returns>
	/// <exception cref="InvalidOperationException">
	///		Thrown when Key Vault is enabled and the Data Protection key identifier is not
	///		the absolute https URI of a Key Vault key.
	/// </exception>
	public static IServiceCollection AddInfrastructure(
		this IServiceCollection services,
		IConfiguration configuration)
	{
		services.AddDbContext<DmAuthDbContext>(options =>
			options.UseSqlServer(
				configuration.GetConnectionString("DmAuth"),
				sqlOptions => sqlOptions.EnableRetryOnFailure(
					maxRetryCount: 5,
					maxRetryDelay: TimeSpan.FromSeconds(30),
					errorNumbersToAdd: [40613])));

		services.AddScoped<IUnitOfWork>(provider =>
			provider.GetRequiredService<DmAuthDbContext>());

		services.AddScoped<IUserRepository, UserRepository>();
		services.AddScoped<IClientRepository, ClientRepository>();
		services.AddScoped<IConsentRepository, ConsentRepository>();
		services.AddScoped<IAuthorizationCodeRepository, AuthorizationCodeRepository>();
		services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();

		var dataProtectionBuilder = services.AddDataProtection()
			.PersistKeysToDbContext<DmAuthDbContext>()
			.SetApplicationName("DMAuth");

		if (configuration.GetValue("KeyVault:Enabled", true))
		{
			dataProtectionBuilder.ProtectKeysWithAzureKeyVault(
				GetDataProtectionKeyId(configuration),
				new DefaultAzureCredential());
		}

		services.AddSingleton<IPasswordHasher, BcryptPasswordHasher>();
		services.AddSingleton<RsaSigningKey>();
		services.AddSingleton<ITokenService, TokenService>();

		services.AddOptions<JwtSettings>()
			.Bind(configuration.GetSection("Jwt"))
			.Validate(
				settings =>
					!string.IsNullOrWhiteSpace(settings.RsaPrivateKeyPem),
				"Jwt:RsaPrivateKeyPem must be set.")
			.Validate(
				settings =>
					!string.IsNullOrWhiteSpace(settings.Issuer),
				"Jwt:Issuer must be set.")
			.Validate(
				settings =>
					!string.IsNullOrWhiteSpace(settings.Audience),
				"Jwt:Audience must be set.")
			.Validate(
				settings =>
					settings.AccessTokenExpiryMinutes >= 1,
				"Jwt:AccessTokenExpiryMinutes must be at least 1.")
			.Validate(
				settings =>
					settings.IdTokenExpiryMinutes >= 1,
				"Jwt:IdTokenExpiryMinutes must be at least 1.")
			.ValidateOnStart();
		services.AddSingleton(provider =>
			provider.GetRequiredService<IOptions<JwtSettings>>().Value);

		services.AddOptions<OAuthSettings>()
			.Bind(configuration.GetSection("OAuth"))
			.Validate(
				settings =>
					!string.IsNullOrWhiteSpace(settings.ClientIdPrefix),
				"OAuth:ClientIdPrefix must be set.")
			.ValidateOnStart();
		services.AddSingleton(provider =>
			provider.GetRequiredService<IOptions<OAuthSettings>>().Value);

		return services;
	}

	/// <summary>
	///		Reads the identifier of the Key Vault key that encrypts the Data Protection key ring.
	/// </summary>
	/// <param name="configuration">
	///		The application configuration containing the key identifier.
	/// </param>
	/// <returns>
	///		The absolute https URI of the Key Vault key.
	/// </returns>
	/// <exception cref="InvalidOperationException">
	///		Thrown when the setting is missing, empty, not an absolute URI, or not an https URI.
	/// </exception>
	private static Uri GetDataProtectionKeyId(IConfiguration configuration)
	{
		var keyId = configuration["KeyVault:DataProtectionKeyId"];

		if (string.IsNullOrEmpty(keyId)
			|| !Uri.TryCreate(keyId, UriKind.Absolute, out var keyUri)
			|| keyUri.Scheme != Uri.UriSchemeHttps)
		{
			throw new InvalidOperationException(
				"KeyVault:DataProtectionKeyId must be the absolute https URI of a Key Vault key when KeyVault:Enabled is true.");
		}

		return keyUri;
	}
}
