using DMAuth.AspNetCore.Internal;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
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
	///		as the challenge scheme, or the cookie scheme as both when
	///		<see cref="DmAuthOptions.ApiMode"/> is set, with <see cref="IDmAuthSignOut"/> to end the
	///		session.
	///		The session is refreshed when its access token expires, once for every request carrying the
	///		same refresh token. A refresh DM Auth refuses ends the session. When DM Auth is unavailable
	///		the request is unauthenticated, the session cookie is kept, and a challenge in that request
	///		answers <c>503 Service Unavailable</c> with a ProblemDetails body.
	///		The options are validated inside this call, so a bad configuration fails the app's
	///		startup at the registration line.
	///		It registers no authorization policy, no fallback policy, no CORS policy and no endpoint.
	/// </summary>
	/// <param name="services">
	///		The service collection to register on.
	/// </param>
	/// <param name="configure">
	///		The delegate that sets the DM Auth authority, client id and client secret, and any optional
	///		setting. It is invoked once, inside this call.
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
	///		or <see cref="DmAuthOptions.ClientSecret"/> is missing, when the authority is not an
	///		absolute https URI, when <see cref="DmAuthOptions.SessionCookieName"/> or
	///		<see cref="DmAuthOptions.SignInFailureRedirectUri"/> is set to a value it does not accept,
	///		or when an entry of <see cref="DmAuthOptions.AllowedReturnOrigins"/> is not a bare http or
	///		https origin, which an entry with a trailing slash and an empty entry are not.
	///		The message names the setting and never carries a setting's value.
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
		services.AddSingleton<DmAuthSharedRefresh>();
		services.AddSingleton(provider =>
			new DmAuthCookieEvents(
				provider.GetRequiredService<DmAuthSharedRefresh>(),
				provider.GetRequiredService<TimeProvider>(),
				dmAuthOptions.ApiMode));
		services.AddSingleton<IDmAuthSignOut, DmAuthSignOut>();
		services.AddSingleton(new DmAuthAllowedReturnOrigins(dmAuthOptions.AllowedReturnOrigins));

		var cookieSecurePolicy = dmAuthOptions.RequireSecureCookies
			? CookieSecurePolicy.Always
			: CookieSecurePolicy.SameAsRequest;

		services
			.AddAuthentication(authentication =>
			{
				authentication.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
				authentication.DefaultChallengeScheme = dmAuthOptions.ApiMode
					? CookieAuthenticationDefaults.AuthenticationScheme
					: OpenIdConnectDefaults.AuthenticationScheme;
			})
			.AddCookie(cookie =>
			{
				cookie.Cookie.Name = string.IsNullOrEmpty(dmAuthOptions.SessionCookieName)
					? DmAuthDefaults.SessionCookieName
					: dmAuthOptions.SessionCookieName;
				ConfigureLaxHttpOnlyCookie(
					cookie.Cookie,
					cookieSecurePolicy);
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

				ConfigureLaxHttpOnlyCookie(
					openIdConnect.CorrelationCookie,
					cookieSecurePolicy);
				ConfigureLaxHttpOnlyCookie(
					openIdConnect.NonceCookie,
					cookieSecurePolicy);

				// A request whose refresh was unavailable must not be redirected to DM Auth, so its
				// challenge goes to the cookie scheme, whose events answer it 503.
				openIdConnect.ForwardDefaultSelector = httpContext =>
					httpContext.Features.Get<DmAuthUnavailableSession>() is null
						? null
						: CookieAuthenticationDefaults.AuthenticationScheme;
			});

		// Discovery, JWKS and the code exchange go through the named client, like refresh and
		// revocation. Set here, before the handler's post-configuration, so its configuration
		// manager reads discovery through the same client.
		services
			.AddOptions<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme)
			.Configure<IHttpClientFactory>((openIdConnect, httpClientFactory) =>
				openIdConnect.Backchannel = httpClientFactory.CreateClient(DmAuthDefaults.HttpClientName));

		if (!string.IsNullOrEmpty(dmAuthOptions.SignInFailureRedirectUri))
		{
			AddSignInFailureRedirect(
				services,
				dmAuthOptions.SignInFailureRedirectUri);
		}

		return services;
	}

	// Sets the one event and no EventsType, so the app can still add its own events.
	private static void AddSignInFailureRedirect(
		IServiceCollection services,
		string redirectUri)
	{
		services.AddSingleton(provider =>
			new DmAuthSignInFailureRedirect(
				redirectUri,
				provider.GetRequiredService<ILogger<DmAuthSignInFailureRedirect>>()));

		services
			.AddOptions<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme)
			.Configure<DmAuthSignInFailureRedirect>((openIdConnect, failureRedirect) =>
				openIdConnect.Events.OnRemoteFailure = failureRedirect.HandleAsync);
	}

	private static void ConfigureLaxHttpOnlyCookie(
		CookieBuilder cookie,
		CookieSecurePolicy securePolicy)
	{
		cookie.HttpOnly = true;
		cookie.SameSite = SameSiteMode.Lax;
		cookie.SecurePolicy = securePolicy;
	}
}
