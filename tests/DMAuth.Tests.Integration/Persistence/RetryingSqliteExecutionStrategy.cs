using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore.Storage;

namespace DMAuth.Tests.Integration.Persistence;

/// <summary>
///		An execution strategy that retries on failure, standing in on SQLite for the retrying
///		strategy production registers through <c>EnableRetryOnFailure</c>.
///		Like it, it refuses a transaction the caller opens outside
///		<c>Database.CreateExecutionStrategy()</c>.
/// </summary>
/// <param name="dependencies">
///		The dependencies EF Core supplies to an execution strategy.
/// </param>
public sealed class RetryingSqliteExecutionStrategy(
	ExecutionStrategyDependencies dependencies)
		: ExecutionStrategy(
			dependencies,
			maxRetryCount: 3,
			maxRetryDelay: TimeSpan.FromMilliseconds(10))
{
	/// <summary>
	///		The SQLite result code reported when the database file is locked by another writer.
	/// </summary>
	private const int SqliteBusy = 5;

	/// <inheritdoc />
	protected override bool ShouldRetryOn(Exception exception) =>
		exception is SqliteException { SqliteErrorCode: SqliteBusy };
}
