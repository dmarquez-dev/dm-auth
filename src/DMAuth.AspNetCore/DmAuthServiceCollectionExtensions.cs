using DMAuth.AspNetCore.Internal;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace DMAuth.AspNetCore;

/// <summary>
///		Registers DM Auth sign-in, session refresh and sign-out on an
///		<see cref="IServiceCollection"/>.
/// </summary>
public static class DmAuthServiceCollectionExtensions
{
	private static readonly TimeSpan _backchannelTimeout = TimeSpan.FromSeconds(10);

	private static readonly string[] _scopes = ["openid", "profile", "email", "offline_access"];

	/// <summary>
	///		Registers cookie authentication as the default scheme and OpenID Connect against DM Auth
	///		as the challenge scheme, with the session refreshed when its access token expires and
	///		<see cref="IDmAuthSignOut"/> to end it.
	///		The options are validated inside this call, so a bad configuration fails the app's
	///		startup at the registration line.
	///		It registers no authorization policy, no fallback policy, no CORS policy and no endpoint.
	/// </summary>
	/// <param name="services">
	///		The service collection to register on.
	/// </param>
	/// <param name="configure">
	///		The delegate that sets the DM Auth authority, client id and client secret. It is invoked
	///		once, inside this call.
	/// </param>
	/// <returns>
	///		The same <paramref name="services"/>, for chaining.
	/// </returns>
	/// <exception cref="ArgumentNullException">
	///		Thrown when <paramref name="services"/> or <paramref name="configure"/> is
	///		<see langword="null"/>.
	/// </exception>
	/// <exception cref="InvalidOperationException">
	///		Thrown when <see cref="DmAuthOptions.Authority"/>, <see cref="DmAuthOptions.ClientId"/>
	///		or <see cref="DmAuthOptions.ClientSecret"/> is missing, or when the authority is not an
	///		absolute https URI. The message names the setting and never carries the secret.
	/// </exception>
	public static IServiceCollection AddDmAuth(
		this IServiceCollection services,
		Action<DmAuthOptions> configure)
	{
		ArgumentNullException.ThrowIfNull(services);
		ArgumentNullException.ThrowIfNull(configure);

		var dmAuthOptions = new DmAuthOptions();
		configure(dmAuthOptions);
		DmAuthOptionsValidator.Validate(dmAuthOptions);

		services.TryAddSingleton(TimeProvider.System);

		services.AddHttpClient(
			DmAuthDefaults.HttpClientName,
			httpClient =>
				httpClient.Timeout = _backchannelTimeout);

		services.AddSingleton<DmAuthTokenClient>();
		services.AddSingleton<DmAuthCookieEvents>();
		services.AddSingleton<IDmAuthSignOut, DmAuthSignOut>();

		services
			.AddAuthentication(authentication =>
			{
				authentication.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
				authentication.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
			})
			.AddCookie(cookie =>
			{
				cookie.Cookie.Name = DmAuthDefaults.SessionCookieName;
				ConfigureLaxHttpOnlyCookie(cookie.Cookie);
				cookie.EventsType = typeof(DmAuthCookieEvents);
			})
			.AddOpenIdConnect(openIdConnect =>
			{
				openIdConnect.Authority = dmAuthOptions.Authority;
				openIdConnect.ClientId = dmAuthOptions.ClientId;
				openIdConnect.ClientSecret = dmAuthOptions.ClientSecret;
				openIdConnect.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
				openIdConnect.ResponseType = OpenIdConnectResponseType.Code;
				openIdConnect.ResponseMode = OpenIdConnectResponseMode.Query;
				openIdConnect.UsePkce = true;
				openIdConnect.SaveTokens = true;
				openIdConnect.MapInboundClaims = false;
				openIdConnect.GetClaimsFromUserInfoEndpoint = false;
				openIdConnect.TokenValidationParameters.NameClaimType = "name";

				openIdConnect.Scope.Clear();

				foreach (var scope in _scopes)
				{
					openIdConnect.Scope.Add(scope);
				}

				ConfigureLaxHttpOnlyCookie(openIdConnect.CorrelationCookie);
				ConfigureLaxHttpOnlyCookie(openIdConnect.NonceCookie);
			});

		// Discovery, JWKS and the code exchange go through the named client, like refresh and
		// revocation. Set here, before the handler's post-configuration, so its configuration
		// manager reads discovery through the same client.
		services
			.AddOptions<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme)
			.Configure<IHttpClientFactory>((openIdConnect, httpClientFactory) =>
				openIdConnect.Backchannel = httpClientFactory.CreateClient(DmAuthDefaults.HttpClientName));

		return services;
	}

	private static void ConfigureLaxHttpOnlyCookie(CookieBuilder cookie)
	{
		cookie.HttpOnly = true;
		cookie.SameSite = SameSiteMode.Lax;
		cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
	}
}
