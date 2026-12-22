using System.Net;
using DMAuth.AspNetCore;
using DMAuth.Tests.Integration.Common;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace DMAuth.Tests.Integration.AspNetCore.Common;

/// <summary>
///		Starts a <see cref="ClientAppHost"/> that maps <see cref="ClientAppEndpoints"/> and the
///		package's own endpoints, and signs its user in through DM Auth.
/// </summary>
public static class SignedInClientApp
{
	/// <summary>
	///		Starts the host and signs in through <see cref="DmAuthDefaults.LoginPath"/>, which
	///		challenges DM Auth whatever the package's settings are.
	/// </summary>
	/// <param name="dmAuth">
	///		The DM Auth host; the caller's class fixture owns it.
	/// </param>
	/// <param name="configureOptions">
	///		Sets the package's settings beyond the authority, client id and client secret.
	/// </param>
	/// <param name="configureServices">
	///		Runs after the package's registration.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		The started host, whose browser holds the session cookie.
	/// </returns>
	public static async Task<ClientAppHost> StartAsync(
		IntegrationTestFactory dmAuth,
		Action<DmAuthOptions> configureOptions,
		Action<IServiceCollection> configureServices,
		CancellationToken cancellationToken)
	{
		var host = await ClientAppHost.StartAsync(
			dmAuth,
			configureOptions,
			configureServices,
			app =>
			{
				ClientAppEndpoints.Map(app);
				app.MapDmAuthEndpoints();
			},
			cancellationToken);

		try
		{
			using var callback = await host.SignInAsync(
				DmAuthDefaults.LoginPath,
				cancellationToken);

			callback.StatusCode.Should().Be(HttpStatusCode.Found);

			return host;
		}
		catch
		{
			await host.DisposeAsync();
			throw;
		}
	}
}
