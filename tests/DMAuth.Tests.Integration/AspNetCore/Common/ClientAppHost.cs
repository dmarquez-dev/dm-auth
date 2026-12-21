using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using DMAuth.Application.Features.Clients.Register;
using DMAuth.Application.Features.Users.GetProfile;
using DMAuth.AspNetCore;
using DMAuth.Tests.Integration.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DMAuth.Tests.Integration.AspNetCore.Common;

/// <summary>
///		A client app that uses the package, hosted on an in-memory test server beside the DM Auth
///		host, with a test browser that carries cookies between the two.
///		Every request the package makes to DM Auth reaches the DM Auth host in-process, through the
///		package's named client only.
/// </summary>
public sealed class ClientAppHost
	: IAsyncDisposable
{
	/// <summary>
	///		The client app's origin.
	/// </summary>
	public const string AppOrigin = "https://app.test";

	/// <summary>
	///		The client app's origin over plain http, which the test browser also sends to the
	///		client-app host.
	/// </summary>
	public const string PlainHttpAppOrigin = "http://app.test";

	/// <summary>
	///		DM Auth's origin: the issuer <see cref="IntegrationTestFactory"/> gives DM Auth's JWT
	///		settings, from which DM Auth's discovery document builds every endpoint URL.
	/// </summary>
	public const string DmAuthOrigin = "https://test.dmauth.local";

	private const string Password = "Secure1!";
	private const string RedirectUri = AppOrigin + "/signin-oidc";
	private const int MaxSignInSteps = 6;

	private static readonly string[] _allowedScopes = ["openid", "profile", "email", "offline_access"];

	private readonly WebApplication _app;
	private readonly BrowserHandler _browserHandler;
	private readonly CapturingLoggerProvider _logs;

	private ClientAppHost(
		WebApplication app,
		BrowserHandler browserHandler,
		DmAuthTestAccount account,
		FrozenTimeProvider clock,
		DmAuthBackchannel backchannel,
		CapturingLoggerProvider logs)
	{
		_app = app;
		_browserHandler = browserHandler;
		_logs = logs;
		Account = account;
		Clock = clock;
		Backchannel = backchannel;
		Browser = new HttpClient(browserHandler);
	}

	/// <summary>
	///		Gets the user and confidential client registered at DM Auth for this host.
	/// </summary>
	public DmAuthTestAccount Account { get; }

	/// <summary>
	///		Gets the test browser: it follows no redirect, keeps one cookie container for both hosts,
	///		and sends a request for <see cref="AppOrigin"/> to the client-app host and a request for
	///		<see cref="DmAuthOrigin"/> to the DM Auth host. It has no base address.
	/// </summary>
	public HttpClient Browser { get; }

	/// <summary>
	///		Gets the client-app host's clock, frozen at the real time <see cref="StartAsync"/> read.
	///		Only a test moves it.
	/// </summary>
	public FrozenTimeProvider Clock { get; }

	/// <summary>
	///		Gets the record of the requests the package sent to DM Auth.
	/// </summary>
	public DmAuthBackchannel Backchannel { get; }

	/// <summary>
	///		Gets the exchanges the test browser has made so far.
	/// </summary>
	public IReadOnlyList<BrowserExchange> BrowserExchanges =>
		_browserHandler.Exchanges;

	/// <summary>
	///		Gets the entries the client-app host has logged so far.
	/// </summary>
	public IReadOnlyList<CapturedLogEntry> LogEntries =>
		_logs.Entries;

	/// <summary>
	///		Registers a <see cref="DmAuthTestAccount"/> at <paramref name="dmAuth"/>, then builds and
	///		starts a client-app host that registers the package for that account.
	/// </summary>
	/// <param name="dmAuth">
	///		The DM Auth host; the caller's class fixture owns it.
	/// </param>
	/// <param name="configureServices">
	///		Runs after the package's registration, so it can add policies or replace services.
	/// </param>
	/// <param name="mapEndpoints">
	///		Maps the app's endpoints, after authentication and authorization.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		The started host.
	/// </returns>
	public static Task<ClientAppHost> StartAsync(
		IntegrationTestFactory dmAuth,
		Action<IServiceCollection> configureServices,
		Action<WebApplication> mapEndpoints,
		CancellationToken cancellationToken) =>
		StartAsync(
			dmAuth,
			options =>
			{
			},
			configureServices,
			mapEndpoints,
			cancellationToken);

	/// <summary>
	///		Registers a <see cref="DmAuthTestAccount"/> at <paramref name="dmAuth"/>, then builds and
	///		starts a client-app host that registers the package for that account with the settings
	///		<paramref name="configureOptions"/> adds.
	/// </summary>
	/// <param name="dmAuth">
	///		The DM Auth host; the caller's class fixture owns it.
	/// </param>
	/// <param name="configureOptions">
	///		Sets the package's settings beyond the authority, client id and client secret, which are
	///		already set when it runs.
	/// </param>
	/// <param name="configureServices">
	///		Runs after the package's registration, so it can add policies or replace services.
	/// </param>
	/// <param name="mapEndpoints">
	///		Maps the app's endpoints, after authentication and authorization.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		The started host.
	/// </returns>
	public static async Task<ClientAppHost> StartAsync(
		IntegrationTestFactory dmAuth,
		Action<DmAuthOptions> configureOptions,
		Action<IServiceCollection> configureServices,
		Action<WebApplication> mapEndpoints,
		CancellationToken cancellationToken)
	{
		var account = await RegisterAccountAsync(
			dmAuth,
			cancellationToken);

		var clock = new FrozenTimeProvider(TimeProvider.System.GetUtcNow());
		var backchannel = new DmAuthBackchannel();
		var logs = new CapturingLoggerProvider();

		var builder = WebApplication.CreateBuilder(new WebApplicationOptions
		{
			EnvironmentName = Environments.Development,
		});

		// Read no appsettings file from the test output directory, which holds DM Auth's.
		builder.Configuration.Sources.Clear();
		builder.WebHost.UseTestServer();
		builder.Logging.ClearProviders();
		builder.Logging.AddProvider(logs);

		builder.Services.AddDmAuth(options =>
		{
			options.Authority = DmAuthOrigin;
			options.ClientId = account.OAuthClientId;
			options.ClientSecret = account.ClientSecret;
			configureOptions(options);
		});

		builder.Services
			.AddHttpClient(DmAuthDefaults.HttpClientName)
			.ConfigurePrimaryHttpMessageHandler(() =>
				dmAuth.Server.CreateHandler())
			.AddHttpMessageHandler(() =>
				new BackchannelRecordingHandler(backchannel));

		// The package registers no authorization services (C1 O3); the app adds them, as any app
		// running UseAuthorization does.
		builder.Services.AddAuthorization();

		builder.Services.RemoveAll<TimeProvider>();
		builder.Services.AddSingleton<TimeProvider>(clock);

		// Keep the data protection keys in memory, so the host writes no key file.
		builder.Services
			.AddDataProtection()
			.UseEphemeralDataProtectionProvider();

		configureServices(builder.Services);

		var app = builder.Build();

		app.UseAuthentication();
		app.UseAuthorization();
		mapEndpoints(app);

		await app.StartAsync(cancellationToken);

		var browserHandler = new BrowserHandler(
			app.GetTestServer().CreateHandler(),
			dmAuth.Server.CreateHandler());

		return new ClientAppHost(
			app,
			browserHandler,
			account,
			clock,
			backchannel,
			logs);
	}

	/// <summary>
	///		Sends <c>GET {AppOrigin}{appPathAndQuery}</c> through <see cref="Browser"/>, which must
	///		answer with a challenge to DM Auth's authorize endpoint, and completes sign-in at DM Auth
	///		as a browser would: logging in, granting consent, and following the code back to the app.
	/// </summary>
	/// <param name="appPathAndQuery">
	///		The app path, with its query, whose request starts the sign-in.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		The client-app host's response to the <c>/signin-oidc</c> request, unfollowed.
	/// </returns>
	/// <exception cref="InvalidOperationException">
	///		Thrown when a response is not one sign-in expects; the message carries its status and body.
	/// </exception>
	public async Task<HttpResponseMessage> SignInAsync(
		string appPathAndQuery,
		CancellationToken cancellationToken)
	{
		using var challenge = await Browser.GetAsync(
			new Uri(AppOrigin + appPathAndQuery),
			cancellationToken);

		var authorizeUri = await GetRedirectAsync(
			challenge,
			cancellationToken);

		if (!authorizeUri.AbsoluteUri.StartsWith($"{DmAuthOrigin}/connect/authorize", StringComparison.Ordinal))
		{
			throw await UnexpectedAsync(
				challenge,
				cancellationToken);
		}

		var response = await Browser.GetAsync(
			authorizeUri,
			cancellationToken);

		for (var step = 0; step < MaxSignInSteps; step++)
		{
			var location = await GetRedirectAsync(
				response,
				cancellationToken);

			if (location.AbsoluteUri.StartsWith(RedirectUri + "?", StringComparison.Ordinal))
			{
				response.Dispose();

				return await Browser.GetAsync(
					location,
					cancellationToken);
			}

			if (location.GetLeftPart(UriPartial.Path) == $"{DmAuthOrigin}/login")
			{
				response.Dispose();
				await LogInAsync(cancellationToken);

				response = await Browser.GetAsync(
					authorizeUri,
					cancellationToken);
				continue;
			}

			if (location.GetLeftPart(UriPartial.Path) == $"{DmAuthOrigin}/consent")
			{
				response.Dispose();

				response = await GrantConsentAsync(
					location,
					cancellationToken);
				continue;
			}

			throw await UnexpectedAsync(
				response,
				cancellationToken);
		}

		throw new InvalidOperationException(
			$"Sign-in did not reach {RedirectUri} within {MaxSignInSteps} redirects.");
	}

	/// <summary>
	///		Gets whether <see cref="Browser"/>'s cookie container holds the session cookie for the app.
	/// </summary>
	/// <returns>
	///		<see langword="true"/> when the next app request would carry the session cookie.
	/// </returns>
	public bool BrowserHasSessionCookie() =>
		_browserHandler.HasCookie(
			new Uri(AppOrigin + "/"),
			DmAuthDefaults.SessionCookieName);

	/// <summary>
	///		Gets the <c>Cookie</c> header <see cref="Browser"/> would send to the app now, so a test
	///		can later send a request with the cookies as they were.
	/// </summary>
	/// <returns>
	///		The header's value.
	/// </returns>
	public string GetAppCookieHeader() =>
		_browserHandler.GetCookieHeader(new Uri(AppOrigin + "/"));

	/// <summary>
	///		Stops and disposes the client-app host and <see cref="Browser"/>. The DM Auth host is
	///		left to the class fixture that owns it.
	/// </summary>
	/// <returns>
	///		A task that completes when the host has stopped.
	/// </returns>
	public async ValueTask DisposeAsync()
	{
		Browser.Dispose();
		await _app.StopAsync();
		await _app.DisposeAsync();
	}

	private static async Task<DmAuthTestAccount> RegisterAccountAsync(
		IntegrationTestFactory dmAuth,
		CancellationToken cancellationToken)
	{
		var suffix = Guid.NewGuid().ToString("N")[..12];
		var email = $"pkg-{suffix}@example.com";
		var userName = $"pkg-{suffix}";
		var displayName = $"Package User {suffix}";

		using var httpClient = dmAuth.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false,
			BaseAddress = new Uri(DmAuthOrigin),
		});

		await EnsureSuccessAsync(
			await httpClient.PostAsJsonAsync(
				"/api/users/register",
				new { email, username = userName, password = Password, displayName },
				cancellationToken),
			cancellationToken);

		await EnsureSuccessAsync(
			await httpClient.PostAsJsonAsync(
				"/api/users/login",
				new { email, password = Password },
				cancellationToken),
			cancellationToken);

		var profileResponse = await httpClient.GetAsync(
			"/api/users/me",
			cancellationToken);
		await EnsureSuccessAsync(
			profileResponse,
			cancellationToken);
		var profile = await profileResponse.Content.ReadFromJsonAsync<GetUserProfileResponse>(cancellationToken);

		var clientResponse = await httpClient.PostAsJsonAsync(
			"/api/clients",
			new
			{
				clientName = $"Package Client {suffix}",
				clientType = "Confidential",
				redirectUris = new[] { RedirectUri },
				allowedScopes = _allowedScopes,
			},
			cancellationToken);
		await EnsureSuccessAsync(
			clientResponse,
			cancellationToken);
		var client = await clientResponse.Content.ReadFromJsonAsync<RegisterClientResponse>(cancellationToken);

		return new DmAuthTestAccount(
			profile!.UserId,
			email,
			Password,
			displayName,
			client!.OAuthClientId,
			client.ClientSecret
				?? throw new InvalidOperationException("DM Auth registered the confidential client without a secret."));
	}

	private async Task LogInAsync(CancellationToken cancellationToken)
	{
		using var response = await Browser.PostAsJsonAsync(
			new Uri($"{DmAuthOrigin}/api/users/login"),
			new { email = Account.Email, password = Account.Password },
			cancellationToken);

		await EnsureSuccessAsync(
			response,
			cancellationToken);
	}

	private async Task<HttpResponseMessage> GrantConsentAsync(
		Uri consentUri,
		CancellationToken cancellationToken)
	{
		var query = QueryHelpers.ParseQuery(consentUri.Query);

		using var antiforgeryResponse = await Browser.GetAsync(
			new Uri($"{DmAuthOrigin}/connect/consent/antiforgery"),
			cancellationToken);
		await EnsureSuccessAsync(
			antiforgeryResponse,
			cancellationToken);
		var antiforgery = await antiforgeryResponse.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);

		var fields = new List<KeyValuePair<string, string>>
		{
			new("client_id", query["client_id"].ToString()),
			new("redirect_uri", query["redirect_uri"].ToString()),
			new("state", query["state"].ToString()),
			new("code_challenge", query["code_challenge"].ToString()),
			new("code_challenge_method", query["code_challenge_method"].ToString()),
			new(
				antiforgery.GetProperty("fieldName").GetString()!,
				antiforgery.GetProperty("token").GetString()!),
		};

		if (query.TryGetValue("nonce", out var nonce))
		{
			fields.Add(new("nonce", nonce.ToString()));
		}

		foreach (var scope in query["scope"].ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries))
		{
			fields.Add(new("scope", scope));
		}

		return await Browser.PostAsync(
			new Uri($"{DmAuthOrigin}/connect/consent"),
			new FormUrlEncodedContent(fields),
			cancellationToken);
	}

	private static async Task<Uri> GetRedirectAsync(
		HttpResponseMessage response,
		CancellationToken cancellationToken)
	{
		if (response.StatusCode != HttpStatusCode.Found
			|| response.Headers.Location is null)
		{
			throw await UnexpectedAsync(
				response,
				cancellationToken);
		}

		var requestOrigin = new Uri(response.RequestMessage!.RequestUri!.GetLeftPart(UriPartial.Authority));

		return new Uri(
			requestOrigin,
			response.Headers.Location);
	}

	private static async Task EnsureSuccessAsync(
		HttpResponseMessage response,
		CancellationToken cancellationToken)
	{
		if (!response.IsSuccessStatusCode)
		{
			throw await UnexpectedAsync(
				response,
				cancellationToken);
		}
	}

	private static async Task<InvalidOperationException> UnexpectedAsync(
		HttpResponseMessage response,
		CancellationToken cancellationToken)
	{
		var body = await response.Content.ReadAsStringAsync(cancellationToken);

		return new InvalidOperationException(
			$"{response.RequestMessage?.Method} {response.RequestMessage?.RequestUri} was answered "
				+ $"{(int)response.StatusCode} with Location '{response.Headers.Location}' and body: {body}");
	}
}
