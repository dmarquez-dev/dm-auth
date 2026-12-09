using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace DMAuth.Tests.Integration.Common;

/// <summary>
///		An <see cref="IntegrationTestFactory"/> for tests that expect host startup to fail
///		validation. When Program.cs's <c>app.Run()</c> fails in start, the entry point disposes the
///		host before Microsoft.AspNetCore.Mvc.Testing's deferred host resolves
///		<c>IHostApplicationLifetime</c> from it, or after; when before, starting the host throws
///		<see cref="ObjectDisposedException"/> in place of the validation exception. This factory
///		records the validation exception on the host side and surfaces it in that case, so
///		<c>CreateClient()</c> throws the startup failure whichever way the race goes.
/// </summary>
public class StartupFailureTestFactory
	: IntegrationTestFactory
{
	/// <summary>
	///		Builds and starts the host as <see cref="Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory{TEntryPoint}"/>
	///		does, rethrowing the recorded startup validation exception when the entry point has
	///		already disposed the host's service provider.
	/// </summary>
	/// <param name="builder">
	///		The deferred host builder for the application's entry point.
	/// </param>
	/// <returns>
	///		The started host.
	/// </returns>
	protected override IHost CreateHost(IHostBuilder builder)
	{
		var recorder = new StartupFailureRecorder();
		builder.ConfigureServices(services =>
			RecordStartupFailures(
				services,
				recorder));

		var host = builder.Build();
		BeforeHostStart(recorder);

		try
		{
			host.Start();
		}
		catch (ObjectDisposedException) when (recorder.Failure is { } failure)
		{
			failure.Throw();
		}

		return host;
	}

	/// <summary>
	///		Runs after the host is built and before it is started. Does nothing by default.
	/// </summary>
	/// <param name="recorder">
	///		The recorder of the host being started.
	/// </param>
	protected virtual void BeforeHostStart(StartupFailureRecorder recorder)
	{
	}

	private static void RecordStartupFailures(
		IServiceCollection services,
		StartupFailureRecorder recorder)
	{
		var innerDescriptor = services.LastOrDefault(descriptor =>
			descriptor.ServiceType == typeof(IStartupValidator))
			?? throw new InvalidOperationException(
				"No IStartupValidator is registered, so there is no startup validation to record.");

		services.RemoveAll<IStartupValidator>();

		// A factory registration, not an instance one, so the container disposes the recorder
		// when the host's service provider is disposed.
		services.AddSingleton(serviceProvider =>
			recorder);
		services.AddTransient<IStartupValidator>(serviceProvider =>
			new StartupFailureRecordingValidator(
				CreateInnerValidator(
					serviceProvider,
					innerDescriptor),
				serviceProvider.GetRequiredService<StartupFailureRecorder>()));
	}

	private static IStartupValidator CreateInnerValidator(
		IServiceProvider serviceProvider,
		ServiceDescriptor innerDescriptor) =>
		(IStartupValidator)(innerDescriptor.ImplementationInstance
			?? innerDescriptor.ImplementationFactory?.Invoke(serviceProvider)
			?? ActivatorUtilities.CreateInstance(
				serviceProvider,
				innerDescriptor.ImplementationType!));
}
