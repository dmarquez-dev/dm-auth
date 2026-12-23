using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using DMAuth.Application.Common.Settings;
using DMAuth.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

namespace DMAuth.Tests.Integration.Common;

/// <summary>
///		Configures a test host backed by an in-memory database for integration testing.
///		Each factory instance uses an isolated database, so tests within a class fixture
///		do not interfere with one another as long as they use unique user data.
/// </summary>
public class IntegrationTestFactory : WebApplicationFactory<Program>
{
	private readonly string _databaseName = Guid.NewGuid().ToString();

	/// <summary>
	///		A self-signed RSA private key generated once per test session for JWT signing.
	///		Shared across all factory instances so the key does not have to be re-generated
	///		for every test class fixture, and with test hosts built outside this factory's hierarchy.
	/// </summary>
	internal static readonly string TestRsaPrivateKeyPem = CreateTestRsaKey();

	private static string CreateTestRsaKey()
	{
		using var rsa = RSA.Create(2048);
		return rsa.ExportRSAPrivateKeyPem();
	}

	protected override void ConfigureWebHost(IWebHostBuilder builder)
	{
		// Prevent the Key Vault bootstrap in Program.cs from running during tests.
		// UseSetting writes a host setting, which Program.cs's top-level configuration read
		// sees before the builder is built; ConfigureAppConfiguration would apply too late.
		builder.UseSetting("KeyVault:Enabled", "false");

		// Put the test signing key into the host's configuration, so the host never reads
		// Jwt:RsaPrivateKeyPem from the developer's user secrets and startup validation of the
		// JWT settings sees a key. A test of an unset key clears it with UseSetting on a derived host.
		builder.UseSetting("Jwt:RsaPrivateKeyPem", TestRsaPrivateKeyPem);

		// The test host runs in the Development environment, whose appsettings file points
		// Client:BaseUrl at the local SPA dev server. Pin the empty default appsettings.json
		// declares, so the default host redirects to relative /login and /consent paths.
		// A test of a non-default base URL sets its own value with UseSetting on a derived host.
		builder.UseSetting("Client:BaseUrl", string.Empty);

		// Raise every rate limit far above what any test sends, so the many requests a test class
		// makes from the test server's single address, the many logins it makes to one account, and
		// the many password checks one signed-in user makes, are never answered 429. The windows
		// keep their appsettings.json values. A test of a limiter itself sets its own limit with
		// UseSetting on a derived host.
		builder.UseSetting("RateLimiting:Login:PermitLimit", "1000000");
		builder.UseSetting("RateLimiting:LoginAccount:PermitLimit", "1000000");
		builder.UseSetting("RateLimiting:Register:PermitLimit", "1000000");
		builder.UseSetting("RateLimiting:Token:PermitLimit", "1000000");
		builder.UseSetting("RateLimiting:Revoke:PermitLimit", "1000000");
		builder.UseSetting("RateLimiting:PasswordCheck:PermitLimit", "1000000");

		// ConfigureTestServices runs after the app's own ConfigureServices, ensuring
		// our overrides take effect after SQL Server is registered by the app.
		builder.ConfigureTestServices(services =>
		{
			// Replace SQL Server DbContext with in-memory database.
			// EF Core 10 tracks the configured provider through IDbContextOptionsConfiguration<T>.
			// Leaving SQL Server's entry alongside InMemory triggers the "two providers" error,
			// so both it and the typed options must be removed before re-registering with InMemory.
			services.RemoveAll<DbContextOptions<DmAuthDbContext>>();
			services.RemoveAll<IDbContextOptionsConfiguration<DmAuthDbContext>>();

			services.AddDbContext<DmAuthDbContext>(options =>
				options.UseInMemoryDatabase(_databaseName));

			// Allow the session cookie to be sent over HTTP in the test server
			services.Configure<CookieAuthenticationOptions>(
				CookieAuthenticationDefaults.AuthenticationScheme,
				options => options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest);

			// Allow the antiforgery cookie to be issued over HTTP in the test server.
			// DefaultAntiforgery refuses to issue a SecurePolicy.Always cookie on an http:// request.
			services.Configure<AntiforgeryOptions>(options =>
				options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest);

			// Replace the production JwtSettings singleton with a test-specific configuration
			// that has a valid RSA key so TokenService can sign JWTs during token endpoint tests.
			services.RemoveAll<JwtSettings>();
			services.AddSingleton(new JwtSettings
			{
				RsaPrivateKeyPem = TestRsaPrivateKeyPem,
				Issuer = "https://test.dmauth.local",
				Audience = "https://test.dmauth.local",
				AccessTokenExpiryMinutes = 15,
				IdTokenExpiryMinutes = 60
			});
		});

		// Suppress logging noise during test runs
		builder.ConfigureLogging(logging => logging.ClearProviders());
	}

	/// <summary>
	///		Creates a JWT access token signed with the test RSA key but with an expiry one hour
	///		in the past. Use this to verify that protected endpoints correctly reject expired tokens.
	///		The token is signed through a provider factory that does not cache, because
	///		Microsoft.IdentityModel's default factory caches signing providers process-wide by the
	///		key's JWK thumbprint, and a cached provider over this method's RSA, disposed below, would
	///		be handed to any later signing with the same key through that default factory.
	///		The token service never signs through it: it signs with the credentials of
	///		<see cref="DMAuth.Infrastructure.Security.RsaSigningKey"/>, which carry a non-caching
	///		factory of their own.
	/// </summary>
	public string CreateExpiredAccessToken(Guid userId, string scope = "openid")
	{
		var rsa = RSA.Create();
		rsa.ImportFromPem(TestRsaPrivateKeyPem);

		var credentials = new SigningCredentials(
			new RsaSecurityKey(rsa),
			SecurityAlgorithms.RsaSha256)
		{
			CryptoProviderFactory = new CryptoProviderFactory { CacheSignatureProviders = false }
		};

		var token = new JwtSecurityToken(
			issuer: "https://test.dmauth.local",
			audience: "https://test.dmauth.local",
			claims:
			[
				new Claim(JwtRegisteredClaimNames.Sub, userId.ToString()),
				new Claim("scope", scope),
			],
			notBefore: DateTime.UtcNow.AddHours(-2),
			expires: DateTime.UtcNow.AddHours(-1),
			signingCredentials: credentials);

		var tokenString = new JwtSecurityTokenHandler().WriteToken(token);
		rsa.Dispose();
		return tokenString;
	}

	/// <summary>
	///		Registers a new user and logs in, returning an <see cref="HttpClient"/>
	///		whose cookie container holds the active session.
	///		Throws when either request is answered with a non-success status, so a test
	///		never runs without the session it asked for.
	/// </summary>
	public async Task<HttpClient> CreateAuthenticatedClientAsync(
		string email,
		string username,
		string password = "Secure1!",
		string displayName = "Test User",
		CancellationToken cancellationToken = default)
	{
		var client = CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false
		});

		var registerResponse = await client.PostAsJsonAsync(
			"/api/users/register",
			new { email, username, password, displayName },
			cancellationToken);
		registerResponse.EnsureSuccessStatusCode();

		var loginResponse = await client.PostAsJsonAsync(
			"/api/users/login",
			new { email, password },
			cancellationToken);
		loginResponse.EnsureSuccessStatusCode();

		return client;
	}

	/// <summary>
	///		Requests a consent antiforgery token with the session held by
	///		<paramref name="httpClient"/>, which also stores the antiforgery cookie in its
	///		cookie container, and returns the form field that carries the token.
	/// </summary>
	/// <param name="httpClient">
	///		An authenticated client whose session the token is bound to.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		The form field name and the token value, ready to append to a consent form.
	/// </returns>
	public static async Task<KeyValuePair<string, string>> GetConsentAntiforgeryFieldAsync(
		HttpClient httpClient,
		CancellationToken cancellationToken = default)
	{
		var response = await httpClient.GetAsync(
			"/connect/consent/antiforgery",
			cancellationToken);

		response.StatusCode.Should().Be(HttpStatusCode.OK);

		var body = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);

		return new KeyValuePair<string, string>(
			body.GetProperty("fieldName").GetString()!,
			body.GetProperty("token").GetString()!);
	}
}
