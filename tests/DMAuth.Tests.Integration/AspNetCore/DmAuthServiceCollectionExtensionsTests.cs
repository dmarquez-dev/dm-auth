using DMAuth.AspNetCore;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace DMAuth.Tests.Integration.AspNetCore;

/// <summary>
///		Tests of what <see cref="DmAuthServiceCollectionExtensions.AddDmAuth"/> validates and
///		registers, read from a service provider built after the call.
/// </summary>
public class DmAuthServiceCollectionExtensionsTests
{
	private const string ValidAuthority = "https://dmauth.example";
	private const string ValidClientId = "dmauth_client_under_test";
	private const string ValidClientSecret = "client-secret-that-must-never-be-logged";

	[Fact]
	public void AddDmAuth_WithValidOptions_ConfiguresOpenIdConnectOptions()
	{
		// Arrange
		using var provider = BuildProvider();

		// Act
		var options = provider
			.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
			.Get(OpenIdConnectDefaults.AuthenticationScheme);

		// Assert
		options.Authority.Should().Be(ValidAuthority);
		options.ClientId.Should().Be(ValidClientId);
		options.ClientSecret.Should().Be(ValidClientSecret);
		options.SignInScheme.Should().Be(CookieAuthenticationDefaults.AuthenticationScheme);
		options.ResponseType.Should().Be("code");
		options.ResponseMode.Should().Be("query");
		options.UsePkce.Should().BeTrue();
		options.SaveTokens.Should().BeTrue();
		options.MapInboundClaims.Should().BeFalse();
		options.GetClaimsFromUserInfoEndpoint.Should().BeFalse();
		options.TokenValidationParameters.NameClaimType.Should().Be("name");
		options.Scope.Should().BeEquivalentTo("openid", "profile", "email", "offline_access");
	}

	[Fact]
	public async Task AddDmAuth_WithValidOptions_SetsCookieDefaultAndOpenIdConnectChallengeSchemes()
	{
		// Arrange
		using var provider = BuildProvider();
		var schemeProvider = provider.GetRequiredService<IAuthenticationSchemeProvider>();

		// Act
		var authenticateScheme = await schemeProvider.GetDefaultAuthenticateSchemeAsync();
		var challengeScheme = await schemeProvider.GetDefaultChallengeSchemeAsync();

		// Assert
		authenticateScheme!.Name.Should().Be(CookieAuthenticationDefaults.AuthenticationScheme);
		challengeScheme!.Name.Should().Be(OpenIdConnectDefaults.AuthenticationScheme);
	}

	[Fact]
	public void AddDmAuth_WithValidOptions_ConfiguresLaxHttpOnlyCookies()
	{
		// Arrange
		using var provider = BuildProvider();

		// Act
		var cookieOptions = provider
			.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
			.Get(CookieAuthenticationDefaults.AuthenticationScheme);
		var openIdConnectOptions = provider
			.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
			.Get(OpenIdConnectDefaults.AuthenticationScheme);

		// Assert
		cookieOptions.Cookie.Name.Should().Be(DmAuthDefaults.SessionCookieName);
		cookieOptions.Cookie.Name.Should().Be("DMAuth.AspNetCore.Session");
		cookieOptions.Cookie.HttpOnly.Should().BeTrue();
		cookieOptions.Cookie.SameSite.Should().Be(SameSiteMode.Lax);
		cookieOptions.Cookie.SecurePolicy.Should().Be(CookieSecurePolicy.SameAsRequest);

		foreach (var cookie in new[] { openIdConnectOptions.CorrelationCookie, openIdConnectOptions.NonceCookie })
		{
			cookie.HttpOnly.Should().BeTrue();
			cookie.SameSite.Should().Be(SameSiteMode.Lax);
			cookie.SecurePolicy.Should().Be(CookieSecurePolicy.SameAsRequest);
		}
	}

	[Fact]
	public void AddDmAuth_WithValidOptions_UsesTenSecondBackchannelTimeout()
	{
		// Arrange
		using var provider = BuildProvider();

		// Act
		var options = provider
			.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
			.Get(OpenIdConnectDefaults.AuthenticationScheme);

		// Assert
		options.Backchannel.Timeout.Should().Be(TimeSpan.FromSeconds(10));
	}

	[Fact]
	public void AddDmAuth_WithValidOptions_RegistersNoFallbackPolicyOrCors()
	{
		// Arrange
		var services = new ServiceCollection();

		// Act
		services.AddDmAuth(ConfigureValid);
		using var provider = services.BuildServiceProvider();

		// Assert
		provider.GetRequiredService<IOptions<AuthorizationOptions>>().Value.FallbackPolicy.Should().BeNull();
		services.Should().NotContain(descriptor =>
			descriptor.ServiceType == typeof(ICorsService));
	}

	[Theory]
	[InlineData(nameof(DmAuthOptions.Authority), null)]
	[InlineData(nameof(DmAuthOptions.Authority), "")]
	[InlineData(nameof(DmAuthOptions.Authority), "   ")]
	[InlineData(nameof(DmAuthOptions.ClientId), null)]
	[InlineData(nameof(DmAuthOptions.ClientId), "")]
	[InlineData(nameof(DmAuthOptions.ClientId), "   ")]
	[InlineData(nameof(DmAuthOptions.ClientSecret), null)]
	[InlineData(nameof(DmAuthOptions.ClientSecret), "")]
	[InlineData(nameof(DmAuthOptions.ClientSecret), "   ")]
	public void AddDmAuth_WithMissingSetting_ThrowsInvalidOperationExceptionNamingSetting(
		string settingName,
		string? value)
	{
		// Arrange
		var services = new ServiceCollection();

		// Act
		var addDmAuth = () =>
			services.AddDmAuth(options =>
			{
				ConfigureValid(options);

				switch (settingName)
				{
					case nameof(DmAuthOptions.Authority):
						options.Authority = value;
						break;
					case nameof(DmAuthOptions.ClientId):
						options.ClientId = value;
						break;
					default:
						options.ClientSecret = value;
						break;
				}
			});

		// Assert
		addDmAuth.Should().Throw<InvalidOperationException>()
			.Which.Message.Should().Contain(settingName);
	}

	[Theory]
	[InlineData("http://dmauth.example")]
	[InlineData("/relative/path")]
	[InlineData("file:///relative/path")]
	[InlineData("not a uri")]
	public void AddDmAuth_WithNonHttpsAuthority_ThrowsInvalidOperationExceptionNamingAuthority(string authority)
	{
		// Arrange
		var services = new ServiceCollection();

		// Act
		var addDmAuth = () =>
			services.AddDmAuth(options =>
			{
				ConfigureValid(options);
				options.Authority = authority;
			});

		// Assert
		var message = addDmAuth.Should().Throw<InvalidOperationException>().Which.Message;
		message.Should().Contain(nameof(DmAuthOptions.Authority));
		message.Should().NotContain(ValidClientSecret);
	}

	[Fact]
	public void AddDmAuth_WithEmptySessionCookieName_UsesDefaultCookieName()
	{
		// Arrange
		using var provider = BuildProvider(options =>
			options.SessionCookieName = "");

		// Act
		var cookieOptions = provider
			.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
			.Get(CookieAuthenticationDefaults.AuthenticationScheme);

		// Assert
		cookieOptions.Cookie.Name.Should().Be("DMAuth.AspNetCore.Session");
	}

	[Fact]
	public void AddDmAuth_WithRequireSecureCookies_SetsAlwaysSecurePolicyOnSessionCookie()
	{
		// Arrange
		using var provider = BuildProvider(options =>
			options.RequireSecureCookies = true);

		// Act
		var cookieOptions = provider
			.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
			.Get(CookieAuthenticationDefaults.AuthenticationScheme);

		// Assert
		cookieOptions.Cookie.SecurePolicy.Should().Be(CookieSecurePolicy.Always);
	}

	[Theory]
	[InlineData(" ")]
	[InlineData("my cookie")]
	[InlineData("a;b")]
	[InlineData("a=b")]
	public void AddDmAuth_WithInvalidSessionCookieName_ThrowsInvalidOperationExceptionNamingSetting(string sessionCookieName)
	{
		// Arrange
		var services = new ServiceCollection();

		// Act
		var addDmAuth = () =>
			services.AddDmAuth(options =>
			{
				ConfigureValid(options);
				options.SessionCookieName = sessionCookieName;
			});

		// Assert
		addDmAuth.Should().Throw<InvalidOperationException>()
			.Which.Message.Should().Contain("SessionCookieName");
	}

	[Theory]
	[InlineData("//evil.example")]
	[InlineData("/\\evil.example")]
	[InlineData("ftp://files.example/")]
	[InlineData("relative/path")]
	public void AddDmAuth_WithInvalidSignInFailureRedirectUri_ThrowsInvalidOperationExceptionNamingSetting(string signInFailureRedirectUri)
	{
		// Arrange
		var services = new ServiceCollection();

		// Act
		var addDmAuth = () =>
			services.AddDmAuth(options =>
			{
				ConfigureValid(options);
				options.SignInFailureRedirectUri = signInFailureRedirectUri;
			});

		// Assert
		addDmAuth.Should().Throw<InvalidOperationException>()
			.Which.Message.Should().Contain("SignInFailureRedirectUri");
	}

	/// <summary>
	///		Verifies that an entry that is not a bare http or https origin fails registration, even
	///		after a valid one, with a message that names the setting and not the entry's value.
	/// </summary>
	/// <param name="entry">
	///		The invalid entry.
	/// </param>
	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("   ")]
	[InlineData("localhost:5173")]
	[InlineData("//localhost:5173")]
	[InlineData("/relative/path")]
	[InlineData("file:///relative/path")]
	[InlineData("ftp://files.example")]
	[InlineData("http://localhost:5173/")]
	[InlineData("http://localhost:5173/app")]
	[InlineData("http://localhost:5173?a=b")]
	[InlineData("http://localhost:5173#a")]
	[InlineData("http://user@localhost:5173")]
	[InlineData(" http://localhost:5173")]
	public void AddDmAuth_WithInvalidAllowedReturnOrigin_ThrowsInvalidOperationExceptionNamingSettingNotValue(string? entry)
	{
		// Arrange
		var services = new ServiceCollection();

		// Act
		var addDmAuth = () =>
			services.AddDmAuth(options =>
			{
				ConfigureValid(options);
				options.AllowedReturnOrigins = ["https://app.example.com", entry!];
			});

		// Assert
		var message = addDmAuth.Should().Throw<InvalidOperationException>().Which.Message;
		message.Should().Contain("AllowedReturnOrigins");

		if (!string.IsNullOrWhiteSpace(entry))
		{
			message.Should().NotContain(entry);
		}
	}

	/// <summary>
	///		Verifies that bare http and https origins, with and without a port, are accepted.
	/// </summary>
	[Fact]
	public void AddDmAuth_WithValidAllowedReturnOrigins_DoesNotThrow()
	{
		// Arrange
		var services = new ServiceCollection();

		// Act
		var addDmAuth = () =>
			services.AddDmAuth(options =>
			{
				ConfigureValid(options);
				options.AllowedReturnOrigins =
				[
					"http://localhost:5173",
					"https://app.example.com",
					"http://[::1]:5173",
				];
			});

		// Assert
		addDmAuth.Should().NotThrow();
	}

	/// <summary>
	///		Verifies that a list set to null is accepted and counts as empty.
	/// </summary>
	[Fact]
	public void AddDmAuth_WithNullAllowedReturnOrigins_TreatsListAsEmpty()
	{
		// Arrange
		var services = new ServiceCollection();
		var configuredOptions = new List<DmAuthOptions>();

		// Act
		var addDmAuth = () =>
			services.AddDmAuth(options =>
			{
				ConfigureValid(options);
				options.AllowedReturnOrigins = null;
				configuredOptions.Add(options);
			});

		// Assert
		addDmAuth.Should().NotThrow();
		configuredOptions.Should().ContainSingle()
			.Which.AllowedReturnOrigins.Should().BeEmpty();
	}

	private static ServiceProvider BuildProvider() =>
		BuildProvider(options =>
		{
		});

	private static ServiceProvider BuildProvider(Action<DmAuthOptions> configureOptions)
	{
		var services = new ServiceCollection();
		services.AddDmAuth(options =>
		{
			ConfigureValid(options);
			configureOptions(options);
		});

		return services.BuildServiceProvider();
	}

	private static void ConfigureValid(DmAuthOptions options)
	{
		options.Authority = ValidAuthority;
		options.ClientId = ValidClientId;
		options.ClientSecret = ValidClientSecret;
	}
}
