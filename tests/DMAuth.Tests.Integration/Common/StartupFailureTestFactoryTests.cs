using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Options;

namespace DMAuth.Tests.Integration.Common;

/// <summary>
///		Integration tests for <see cref="StartupFailureTestFactory"/>.
/// </summary>
public class StartupFailureTestFactoryTests
{
	/// <summary>
	///		Starts the deferred host only after the entry point's failed start has disposed the
	///		host's service provider, and expects the startup validation exception.
	/// </summary>
	[Fact]
	public void CreateClient_WithHostDisposedBeforeStart_ThrowsOptionsValidationException()
	{
		// Arrange
		// The disposal-first factory holds the deferred host's start until the entry point's failed
		// app.Run() has disposed the host's service provider: the interleaving that loses the race.
		using var baseFactory = new StartupFailureDisposalFirstTestFactory();
		using var factory = baseFactory.WithWebHostBuilder(builder =>
			builder.UseSetting("Client:BaseUrl", "not a url"));

		// Act
		var act = () =>
			factory.CreateClient();

		// Assert
		act.Should()
			.Throw<OptionsValidationException>();
	}
}
