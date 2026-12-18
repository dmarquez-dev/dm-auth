using DMAuth.Application.Common.Interfaces;
using DMAuth.Domain.Entities.User;
using DMAuth.Infrastructure.Persistence.Repositories;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace DMAuth.Tests.Integration.Persistence;

/// <summary>
///		Persistence tests for <see cref="UserRepository"/>: on a relational provider, removing a
///		user together with the clients it owns in one save deletes every row that depends on
///		them, and removing a user that still owns a client fails and deletes nothing; checking
///		whether a user exists answers for an existing and a missing identifier and tracks no user.
/// </summary>
public class UserRepositoryTests
{
	/// <summary>
	///		Verifies on SQLite that removing a user and the client it owns in one save deletes
	///		both and every consent, refresh token and authorization code of that user or of that
	///		client, and leaves the other user, the other client, and their consent and token.
	/// </summary>
	[Fact]
	public async Task Remove_OnSqliteWithOwnedClientsInSameSave_DeletesUserClientsAndEveryDependentRow()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (userA, clientX) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var (userB, clientY) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var suffix = Guid.NewGuid().ToString("N");
		await database.SeedConsentAsync(
			userB.Id,
			clientX.Id,
			"openid",
			CancellationToken.None);
		await database.SeedConsentAsync(
			userA.Id,
			clientY.Id,
			"openid",
			CancellationToken.None);
		var consentBY = await database.SeedConsentAsync(
			userB.Id,
			clientY.Id,
			"openid",
			CancellationToken.None);
		await database.SeedRefreshTokenAsync(
			$"b-x-{suffix}",
			userB.Id,
			clientX.Id,
			Guid.NewGuid(),
			CancellationToken.None);
		await database.SeedRefreshTokenAsync(
			$"a-y-{suffix}",
			userA.Id,
			clientY.Id,
			Guid.NewGuid(),
			CancellationToken.None);
		var tokenBY = await database.SeedRefreshTokenAsync(
			$"b-y-{suffix}",
			userB.Id,
			clientY.Id,
			Guid.NewGuid(),
			CancellationToken.None);
		await database.SeedAuthorizationCodeAsync(
			userB.Id,
			clientX.Id,
			CancellationToken.None);
		await database.SeedAuthorizationCodeAsync(
			userA.Id,
			clientY.Id,
			CancellationToken.None);

		await using var removingContext = database.CreateContext();
		var clientRepository = new ClientRepository(removingContext);
		var userRepository = new UserRepository(removingContext);
		var clientToRemove = await clientRepository.FindByIdAsync(clientX.Id, CancellationToken.None);
		var userToRemove = await userRepository.FindByIdAsync(userA.Id, CancellationToken.None);

		// Act
		clientRepository.Remove(clientToRemove!);
		userRepository.Remove(userToRemove!);
		await ((IUnitOfWork)removingContext).SaveChangesAsync(CancellationToken.None);

		// Assert
		await using var readingContext = database.CreateContext();
		var userIds = await readingContext.Users
			.AsNoTracking()
			.Select(user =>
				user.Id)
			.ToListAsync(CancellationToken.None);
		var clientIds = await readingContext.Clients
			.AsNoTracking()
			.Select(client =>
				client.Id)
			.ToListAsync(CancellationToken.None);
		var consentIds = await readingContext.Consents
			.AsNoTracking()
			.Select(consent =>
				consent.Id)
			.ToListAsync(CancellationToken.None);
		var tokenIds = await readingContext.RefreshTokens
			.AsNoTracking()
			.Select(token =>
				token.Id)
			.ToListAsync(CancellationToken.None);
		var codesOfAOrX = await readingContext.AuthorizationCodes
			.AsNoTracking()
			.Where(authCode =>
				authCode.UserId == userA.Id
				|| authCode.ClientId == clientX.Id)
			.Select(authCode =>
				authCode.Id)
			.ToListAsync(CancellationToken.None);
		userIds.Should().BeEquivalentTo([userB.Id]);
		clientIds.Should().BeEquivalentTo([clientY.Id]);
		consentIds.Should().BeEquivalentTo([consentBY.Id]);
		tokenIds.Should().BeEquivalentTo([tokenBY.Id]);
		codesOfAOrX.Should().BeEmpty();
	}

	/// <summary>
	///		Verifies on SQLite, with foreign keys enforced, that removing a user who still owns a
	///		client makes the save throw and leaves both the user and the client in place.
	/// </summary>
	[Fact]
	public async Task Remove_OnSqliteWhenUserStillOwnsClient_ThrowsDbUpdateExceptionAndRemovesNothing()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (userA, clientX) = await database.SeedUserAndClientAsync(CancellationToken.None);

		await using var removingContext = database.CreateContext();
		var userRepository = new UserRepository(removingContext);
		var userToRemove = await userRepository.FindByIdAsync(userA.Id, CancellationToken.None);

		// Act
		userRepository.Remove(userToRemove!);
		var save = () =>
			((IUnitOfWork)removingContext).SaveChangesAsync(CancellationToken.None);

		// Assert
		await save.Should().ThrowAsync<DbUpdateException>();
		await using var readingContext = database.CreateContext();
		var userStillExists = await readingContext.Users
			.AsNoTracking()
			.AnyAsync(
				user =>
					user.Id == userA.Id,
				CancellationToken.None);
		var clientStillExists = await readingContext.Clients
			.AsNoTracking()
			.AnyAsync(
				client =>
					client.Id == clientX.Id,
				CancellationToken.None);
		userStillExists.Should().BeTrue();
		clientStillExists.Should().BeTrue();
	}

	/// <summary>
	///		Verifies on SQLite that checking an existing user's identifier returns true and leaves
	///		no user tracked by the context, so a later read of that user in the same context
	///		loads the stored row rather than an instance the check materialised.
	/// </summary>
	[Fact]
	public async Task ExistsByIdAsync_OnSqliteWithExistingUser_ReturnsTrueAndTracksNoUser()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (user, _) = await database.SeedUserAndClientAsync(CancellationToken.None);

		await using var checkingContext = database.CreateContext();
		var userRepository = new UserRepository(checkingContext);

		// Act
		var exists = await userRepository.ExistsByIdAsync(user.Id, CancellationToken.None);

		// Assert
		exists.Should().BeTrue();
		checkingContext.ChangeTracker.Entries<User>().Should().BeEmpty();
	}

	/// <summary>
	///		Verifies on SQLite that checking an identifier no user has returns false while another
	///		user exists.
	/// </summary>
	[Fact]
	public async Task ExistsByIdAsync_OnSqliteWithMissingUser_ReturnsFalse()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		await database.SeedUserAndClientAsync(CancellationToken.None);

		await using var checkingContext = database.CreateContext();
		var userRepository = new UserRepository(checkingContext);

		// Act
		var exists = await userRepository.ExistsByIdAsync(Guid.NewGuid(), CancellationToken.None);

		// Assert
		exists.Should().BeFalse();
	}
}
