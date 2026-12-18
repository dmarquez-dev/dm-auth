using Microsoft.Extensions.Logging;

namespace DMAuth.Tests.Integration.AspNetCore.Common;

/// <summary>
///		A logger provider that keeps every entry the client-app host writes, so a test can read
///		them back.
/// </summary>
public sealed class CapturingLoggerProvider
	: ILoggerProvider
{
	private readonly Lock _lock = new();
	private readonly List<CapturedLogEntry> _entries = [];

	/// <summary>
	///		Gets a snapshot of the entries written so far.
	/// </summary>
	public IReadOnlyList<CapturedLogEntry> Entries
	{
		get
		{
			lock (_lock)
			{
				return [.. _entries];
			}
		}
	}

	/// <inheritdoc />
	public ILogger CreateLogger(string categoryName) =>
		new CapturingLogger(
			categoryName,
			this);

	/// <inheritdoc />
	public void Dispose()
	{
	}

	/// <summary>
	///		Keeps one entry.
	/// </summary>
	/// <param name="entry">
	///		The entry to keep.
	/// </param>
	internal void Add(CapturedLogEntry entry)
	{
		lock (_lock)
		{
			_entries.Add(entry);
		}
	}
}
