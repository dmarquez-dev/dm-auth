using Microsoft.Extensions.Logging;

namespace DMAuth.Tests.Integration.AspNetCore.Common;

/// <summary>
///		A logger that hands every entry to its <see cref="CapturingLoggerProvider"/>.
/// </summary>
/// <param name="categoryName">
///		The logger's category name.
/// </param>
/// <param name="provider">
///		The provider that keeps the entries.
/// </param>
public sealed class CapturingLogger(
	string categoryName,
	CapturingLoggerProvider provider)
		: ILogger
{
	/// <inheritdoc />
	public IDisposable? BeginScope<TState>(TState state)
		where TState : notnull =>
		null;

	/// <inheritdoc />
	public bool IsEnabled(LogLevel logLevel) =>
		logLevel != LogLevel.None;

	/// <inheritdoc />
	public void Log<TState>(
		LogLevel logLevel,
		EventId eventId,
		TState state,
		Exception? exception,
		Func<TState, Exception?, string> formatter)
	{
		provider.Add(new CapturedLogEntry(
			categoryName,
			logLevel,
			formatter(state, exception),
			exception?.ToString()));
	}
}
