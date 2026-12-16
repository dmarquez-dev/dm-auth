using DMAuth.Domain.Entities.Consent;
using DMAuth.Infrastructure.Persistence.Repositories;
using FluentAssertions;

namespace DMAuth.Tests.Integration.Persistence;

/// <summary>
///		Persistence tests for <see cref="ConsentRepository"/>: the consents of one user are read
///		untracked, and no other user's consent is among them.
/// </summary>
public class ConsentRepositoryTests
{
	/// <summary>
	///		Verifies on SQLite that the consents read for one user are exactly that user's
	///		consents, and no other user's.
	/// </summary>
	[Fact]
	public async Task FindByUserIdAsync_OnSqlite_ReturnsEveryConsentOfThatUserOnly()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (userA, clientX) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var (userB, clientY) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var consentAX = await database.SeedConsentAsync(
			userA.Id,
			clientX.Id,
			"openid",
			CancellationToken.None);
		var consentAY = await database.SeedConsentAsync(
			userA.Id,
			clientY.Id,
			"openid offline_access",
			CancellationToken.None);
		await database.SeedConsentAsync(
			userB.Id,
			clientX.Id,
			"openid",
			CancellationToken.None);

		await using var context = database.CreateContext();
		var repository = new ConsentRepository(context);

		// Act
		var consents = await repository.FindByUserIdAsync(userA.Id, CancellationToken.None);

		// Assert
		consents
			.Select(consent =>
				consent.Id)
			.Should()
			.BeEquivalentTo([consentAX.Id, consentAY.Id]);
	}

	/// <summary>
	///		Verifies on SQLite that the consents read for a user are not tracked by the context
	///		that read them.
	/// </summary>
	[Fact]
	public async Task FindByUserIdAsync_OnSqlite_ReturnsUntrackedConsents()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (user, client) = await database.SeedUserAndClientAsync(CancellationToken.None);
		await database.SeedConsentAsync(
			user.Id,
			client.Id,
			"openid",
			CancellationToken.None);

		await using var context = database.CreateContext();
		var repository = new ConsentRepository(context);

		// Act
		var consents = await repository.FindByUserIdAsync(user.Id, CancellationToken.None);

		// Assert
		consents.Should().ContainSingle();
		context.ChangeTracker.Entries<Consent>().Should().BeEmpty();
	}
}
