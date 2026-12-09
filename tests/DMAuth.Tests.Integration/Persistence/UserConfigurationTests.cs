using DMAuth.Infrastructure.Persistence.Configurations;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace DMAuth.Tests.Integration.Persistence;

/// <summary>
///		Persistence tests for <see cref="UserConfiguration"/>: a stored email loads exactly as stored,
///		even when it no longer satisfies the rule a new email is created under.
/// </summary>
public class UserConfigurationTests
{
	/// <summary>
	///		A stored email outside printable ASCII, which the current email rule rejects.
	/// </summary>
	private const string StoredEmailOutsidePrintableAscii = "us\u00E9r@example.com";

	[Fact]
	public async Task FirstAsync_WithStoredEmailOutsidePrintableAscii_MaterializesUserWithStoredEmail()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (seededUser, _) = await database.SeedUserAndClientAsync(CancellationToken.None);

		await using (var writingContext = database.CreateContext())
		{
			await writingContext.Database.ExecuteSqlAsync(
				$"UPDATE Users SET Email = {StoredEmailOutsidePrintableAscii} WHERE Username = {seededUser.Username}",
				CancellationToken.None);
		}

		await using var readingContext = database.CreateContext();

		// Act
		var load = () =>
			readingContext.Users
				.AsNoTracking()
				.FirstAsync(
					storedUser =>
						storedUser.Id == seededUser.Id,
					CancellationToken.None);

		// Assert
		var loadedUser = (await load.Should().NotThrowAsync()).Subject;
		loadedUser.Email.Value.Should().Be(StoredEmailOutsidePrintableAscii);
	}
}
