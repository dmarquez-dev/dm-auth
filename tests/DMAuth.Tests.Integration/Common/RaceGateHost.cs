using System.Net.Http.Json;
using DMAuth.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace DMAuth.Tests.Integration.Common;

/// <summary>
///		Derives a test host whose authorization code and refresh token repositories are wrapped by
///		the race gate wrappers, and creates authenticated clients against it.
/// </summary>
public static class RaceGateHost
{
	/// <summary>
	///		Derives a host from <paramref name="factory"/> in which every
	///		<see cref="IAuthorizationCodeRepository"/> and <see cref="IRefreshTokenRepository"/> the
	///		application resolves is the real registration wrapped by the gate.
	/// </summary>
	/// <param name="factory">
	///		The shared test host fixture.
	/// </param>
	/// <param name="raceGate">
	///		The gate the wrappers hold racing requests at.
	/// </param>
	/// <returns>
	///		The derived host; the caller disposes it.
	/// </returns>
	public static WebApplicationFactory<Program> Create(
		WebApplicationFactory<Program> factory,
		RaceGate raceGate) =>
		factory.WithWebHostBuilder(builder =>
			builder.ConfigureTestServices(services =>
			{
				services.AddHttpContextAccessor();

				Wrap<IAuthorizationCodeRepository>(
					services,
					(inner, provider) =>
						new RaceGateAuthorizationCodeRepository(
							inner,
							raceGate,
							provider.GetRequiredService<IHttpContextAccessor>()));

				Wrap<IRefreshTokenRepository>(
					services,
					(inner, provider) =>
						new RaceGateRefreshTokenRepository(
							inner,
							raceGate,
							provider.GetRequiredService<IHttpContextAccessor>()));
			}));

	/// <summary>
	///		Registers a new user on <paramref name="host"/> and logs in, returning a client whose
	///		cookie container holds the session. Throws when either request is answered with a
	///		non-success status.
	/// </summary>
	/// <param name="host">
	///		The host to register and log in on.
	/// </param>
	/// <param name="userName">
	///		The unique username; the email is derived from it.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		The authenticated client.
	/// </returns>
	public static async Task<HttpClient> CreateAuthenticatedClientAsync(
		WebApplicationFactory<Program> host,
		string userName,
		CancellationToken cancellationToken)
	{
		const string password = "Secure1!";
		var email = $"{userName}@example.com";

		var client = host.CreateClient(new WebApplicationFactoryClientOptions
		{
			AllowAutoRedirect = false
		});

		var registerResponse = await client.PostAsJsonAsync(
			"/api/users/register",
			new { email, username = userName, password, displayName = "Test User" },
			cancellationToken);
		registerResponse.EnsureSuccessStatusCode();

		var loginResponse = await client.PostAsJsonAsync(
			"/api/users/login",
			new { email, password },
			cancellationToken);
		loginResponse.EnsureSuccessStatusCode();

		return client;
	}

	private static void Wrap<TService>(
		IServiceCollection services,
		Func<TService, IServiceProvider, TService> createWrapper)
			where TService : class
	{
		var realDescriptor = services.Last(descriptor =>
			descriptor.ServiceType == typeof(TService));

		services.RemoveAll<TService>();
		services.Add(ServiceDescriptor.Describe(
			typeof(TService),
			provider =>
				createWrapper(CreateReal<TService>(realDescriptor, provider), provider),
			realDescriptor.Lifetime));
	}

	private static TService CreateReal<TService>(
		ServiceDescriptor realDescriptor,
		IServiceProvider provider)
			where TService : class
	{
		if (realDescriptor.ImplementationInstance is TService instance)
		{
			return instance;
		}

		if (realDescriptor.ImplementationFactory is not null)
		{
			return (TService)realDescriptor.ImplementationFactory(provider);
		}

		return (TService)ActivatorUtilities.CreateInstance(
			provider,
			realDescriptor.ImplementationType!);
	}
}
