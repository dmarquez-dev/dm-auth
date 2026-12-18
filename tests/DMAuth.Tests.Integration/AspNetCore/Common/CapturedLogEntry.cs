using Microsoft.Extensions.Logging;

namespace DMAuth.Tests.Integration.AspNetCore.Common;

/// <summary>
///		One log entry the client-app host wrote.
/// </summary>
/// <param name="Category">
///		The logger's category name.
/// </param>
/// <param name="Level">
///		The entry's level.
/// </param>
/// <param name="Message">
///		The formatted message.
/// </param>
/// <param name="Exception">
///		The full text of the logged exception, or <see langword="null"/> when none was logged.
/// </param>
public sealed record CapturedLogEntry(
	string Category,
	LogLevel Level,
	string Message,
	string? Exception);
