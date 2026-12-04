using DMAuth.Tests.Integration.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace DMAuth.Tests.Integration.RateLimiting;

/// <summary>
///		Builds the rate-limiting test hosts: each is derived from an <see cref="IntegrationTestFactory"/>
///		the test owns, overrides only the configuration keys the test names, and runs the
///		<see cref="RemoteAddressStartupFilter"/> so a test can choose each request's client address.
/// </summary>
public static class RateLimitingTestHost
{
	/// <summary>
	///		Derives a host from <paramref name="baseFactory"/> with the given configuration overrides.
	/// </summary>
	/// <param name="baseFactory">
	///		The factory the test owns and disposes, whose settings the derived host starts from.
	/// </param>
	/// <param name="settings">
	///		The configuration keys and values the derived host overrides.
	/// </param>
	/// <returns>
	///		The derived factory, which the test disposes.
	/// </returns>
	public static WebApplicationFactory<Program> Create(
		IntegrationTestFactory baseFactory,
		IReadOnlyDictionary<string, string> settings) =>
		baseFactory.WithWebHostBuilder(builder =>
		{
			foreach (var setting in settings)
			{
				builder.UseSetting(
					setting.Key,
					setting.Value);
			}

			builder.ConfigureTestServices(services =>
				services.AddTransient<IStartupFilter, RemoteAddressStartupFilter>());
		});
}
