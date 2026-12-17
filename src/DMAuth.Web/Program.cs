using System.Security.Cryptography;
using System.Text.Json.Serialization;
using Azure.Identity;
using DMAuth.Application;
using DMAuth.Application.Common.Settings;
using DMAuth.Infrastructure;
using DMAuth.Web.Common.Authentication;
using DMAuth.Web.Common.CurrentUser;
using DMAuth.Web.Common.Middleware;
using DMAuth.Web.Common.RateLimiting;
using DMAuth.Web.Common.Settings;
using DMAuth.Web.Common.SigningKey;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using Serilog;
using Serilog.Events;
using Serilog.Sinks.ApplicationInsights;

var builder = WebApplication.CreateBuilder(args);

// Bootstrap Azure Key Vault configuration before any service registration reads from IConfiguration.
// DefaultAzureCredential uses az login in dev and Managed Identity in production automatically.
// KeyVault:Enabled is on unless a configuration source turns it off (the integration test host does).
var keyVaultEnabled = builder.Configuration.GetValue("KeyVault:Enabled", true);
if (keyVaultEnabled)
{
	var vaultUri = builder.Configuration.GetConnectionString("KeyVault");
	if (string.IsNullOrEmpty(vaultUri))
	{
		throw new InvalidOperationException("Key Vault connection string cannot be empty.");
	}

	builder.Configuration.AddAzureKeyVault(
		new Uri(vaultUri),
		new DefaultAzureCredential());
}

// Configure Serilog
builder.Host.UseSerilog((context, loggerConfig) =>
{
	loggerConfig.ReadFrom.Configuration(context.Configuration);

	var aiConnectionString = context.Configuration.GetConnectionString("ApplicationInsights");
	if (!string.IsNullOrEmpty(aiConnectionString))
		loggerConfig.WriteTo.ApplicationInsights(
			aiConnectionString,
			TelemetryConverter.Traces,
			restrictedToMinimumLevel: LogEventLevel.Warning);
});

// Add layer services
builder.Services.AddApplication();
builder.Services.AddApplicationInsightsTelemetry(options =>
	options.ConnectionString = builder.Configuration.GetConnectionString("ApplicationInsights"));
builder.Services.AddInfrastructure(builder.Configuration);

// Configure authentication: cookies for the dashboard session, JWT Bearer for OAuth endpoints
builder.Services
	.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
	.AddJwtBearer()
	.AddCookie(options =>
	{
		options.Cookie.HttpOnly = true;
		options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
		options.Cookie.SameSite = SameSiteMode.None;
		options.Cookie.Name = "dm_auth_session";
		options.SlidingExpiration = true;
		options.ExpireTimeSpan = TimeSpan.FromHours(24);

		// SessionCookieEvents rejects and signs out a session whose user no longer exists, and
		// returns 401/403 instead of redirecting, because this is an API, not a web app.
		options.EventsType = typeof(SessionCookieEvents);
	});

// The cookie handler resolves its events per request. They are scoped because the handler they
// dispatch to reads the user through the request's scoped database context.
builder.Services.AddScoped<SessionCookieEvents>();

// Protect the consent form POSTs with a synchronizer token. The cookie travels on the
// cross-site native form POSTs from the SPA, exactly like the session cookie above.
builder.Services.AddAntiforgery(options =>
{
	options.FormFieldName = "__RequestVerificationToken";
	options.Cookie.Name = "dm_auth_antiforgery";
	options.Cookie.HttpOnly = true;
	options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
	options.Cookie.SameSite = SameSiteMode.None;
});

// Bind the SPA settings once and fail startup on a malformed Client:BaseUrl.
builder.Services
	.AddOptions<ClientSettings>()
	.Bind(builder.Configuration.GetSection(ClientSettings.SectionName))
	.Validate(
		settings =>
			settings.HasValidBaseUrl(),
		"Client:BaseUrl must be empty or an absolute http or https URL.")
	.ValidateOnStart();
builder.Services.AddSingleton(provider =>
	provider.GetRequiredService<IOptions<ClientSettings>>().Value);

// Bind the rate limits once and fail startup when any permit limit or window is below 1.
builder.Services
	.AddOptions<RateLimitingSettings>()
	.Bind(builder.Configuration.GetSection(RateLimitingSettings.SectionName))
	.Validate(
		settings =>
			new[]
			{
				settings.Login,
				settings.LoginAccount,
				settings.Register,
				settings.Token,
				settings.Revoke,
				settings.PasswordCheck,
			}
				.All(policySettings =>
					policySettings.PermitLimit >= 1
						&& policySettings.WindowSeconds >= 1),
		"RateLimiting: every PermitLimit and WindowSeconds must be at least 1.")
	.ValidateOnStart();

// Limit the anonymous credential endpoints per client IP, and limit change-password and delete,
// the signed-in endpoints that check the current password, per account with one PasswordCheck
// policy they share. Each endpoint opts into its policy with [EnableRateLimiting]; there is no
// global limiter. UseRateLimiter runs after authentication and authorization below, because the
// PasswordCheck policy partitions by the authenticated user's id, and so an unauthenticated
// request to an [Authorize] endpoint is answered 401 without being counted.
builder.Services.AddRateLimiter(options =>
	options.RejectWithRetryAfter());
builder.Services
	.AddOptions<RateLimiterOptions>()
	.Configure<IOptions<RateLimitingSettings>>((options, rateLimitingOptions) =>
	{
		var rateLimitingSettings = rateLimitingOptions.Value;

		options
			.AddIpFixedWindowPolicy(
				RateLimitingPolicyNames.Login,
				rateLimitingSettings.Login)
			.AddIpFixedWindowPolicy(
				RateLimitingPolicyNames.Register,
				rateLimitingSettings.Register)
			.AddIpFixedWindowPolicy(
				RateLimitingPolicyNames.Token,
				rateLimitingSettings.Token)
			.AddIpFixedWindowPolicy(
				RateLimitingPolicyNames.Revoke,
				rateLimitingSettings.Revoke)
			.AddUserFixedWindowPolicy(
				RateLimitingPolicyNames.PasswordCheck,
				rateLimitingSettings.PasswordCheck);
	});

// Limit login attempts per account as well as per client IP. The filter owns the per-account
// limiter, so it is a singleton: its counters live for the process lifetime, and the container
// disposes it at shutdown. LoginAsync opts in with [ServiceFilter].
builder.Services.AddSingleton<LoginAccountRateLimitFilter>();

// Add controllers
builder.Services.AddControllers()
	.AddJsonOptions(options =>
		options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Register Web-layer services
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
builder.Services.AddSingleton<ISigningKeyProvider, SigningKeyProvider>();

// Configure JWT Bearer using ISigningKeyProvider so the RSA key is imported only once.
// Reconstructs a public-only RsaSecurityKey from the Base64Url-encoded parameters
// that SigningKeyProvider already computed at startup.
builder.Services
	.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
	.Configure<ISigningKeyProvider, JwtSettings>((options, signingKeyProvider, jwtSettings) =>
	{
		// Preserve JWT claim names as-is (e.g. "sub" stays "sub", not ClaimTypes.NameIdentifier).
		options.MapInboundClaims = false;

		var rsaParams = new RSAParameters
		{
			Modulus  = Base64UrlEncoder.DecodeBytes(signingKeyProvider.Modulus),
			Exponent = Base64UrlEncoder.DecodeBytes(signingKeyProvider.Exponent),
		};
		var publicKey = new RsaSecurityKey(RSA.Create(rsaParams))
		{
			KeyId = signingKeyProvider.KeyId,
		};

		options.TokenValidationParameters = new TokenValidationParameters
		{
			ValidIssuer      = jwtSettings.Issuer,
			ValidAudience    = jwtSettings.Audience,
			IssuerSigningKey = publicKey,
			ValidateLifetime = true,
			ClockSkew        = TimeSpan.Zero,
		};
	});

// Configure CORS for React SPA
builder.Services.AddCors(options =>
	options.AddPolicy(
		"AllowSpa",
		policy =>
		{
			var allowedOrigins = builder.Configuration
				.GetSection("Cors:AllowedOrigins")
				.Get<string[]>() ?? [];

			policy
				.WithOrigins(allowedOrigins)
				.AllowAnyHeader()
				.AllowAnyMethod()
				.AllowCredentials();
		}));

// Configure Swagger/OpenAPI
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
	options.SwaggerDoc(
		"v1",
		new OpenApiInfo
		{
			Title = "DM Auth API",
			Version = "v1",
			Description = "OAuth 2.0 + OpenID Connect Authorization Server"
		});

	options.AddSecurityDefinition(
		"Bearer",
		new OpenApiSecurityScheme
		{
			Name = "Authorization",
			Type = SecuritySchemeType.Http,
			Scheme = "bearer",
			BearerFormat = "JWT",
			In = ParameterLocation.Header,
			Description = "Enter your JWT access token"
		});

	options.AddSecurityRequirement(document =>
		new OpenApiSecurityRequirement
		{
			{
				new OpenApiSecuritySchemeReference(
					"Bearer",
					document),
				new List<string>()
			}
		});
});

// Pin browsers to HTTPS for two years, subdomains included. UseHsts below applies it.
builder.Services.AddHsts(options =>
{
	options.MaxAge = TimeSpan.FromDays(730);
	options.IncludeSubDomains = true;
});

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
	app.UseSwagger();
	app.UseSwaggerUI();
}

// Send Strict-Transport-Security on HTTPS responses in every environment but Development.
if (!app.Environment.IsDevelopment())
{
	app.UseHsts();
}

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseCors("AllowSpa");
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();

app.Run();
