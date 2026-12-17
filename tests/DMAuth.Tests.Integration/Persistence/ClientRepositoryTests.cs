using DMAuth.Application.Common.Interfaces;
using DMAuth.Domain.Entities.Client;
using DMAuth.Infrastructure.Persistence.Repositories;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace DMAuth.Tests.Integration.Persistence;

/// <summary>
///		Persistence tests for <see cref="ClientRepository"/>: clients are read untracked by their
///		identifiers, and removing a client on a relational provider deletes every consent,
///		authorization code and refresh token that references it.
/// </summary>
public class ClientRepositoryTests
{
	/// <summary>
	///		Verifies on SQLite that reading clients by identifiers returns exactly the requested
	///		clients that exist, untracked, and skips an identifier with no client.
	/// </summary>
	[Fact]
	public async Task FindByIdsAsync_OnSqlite_ReturnsOnlyTheRequestedClients()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (_, firstClient) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var (_, secondClient) = await database.SeedUserAndClientAsync(CancellationToken.None);
		await database.SeedUserAndClientAsync(CancellationToken.None);

		await using var context = database.CreateContext();
		var repository = new ClientRepository(context);

		// Act
		var clients = await repository.FindByIdsAsync(
			[firstClient.Id, secondClient.Id, Guid.NewGuid()],
			CancellationToken.None);

		// Assert
		clients
			.Select(client =>
				client.Id)
			.Should()
			.BeEquivalentTo([firstClient.Id, secondClient.Id]);
		context.ChangeTracker.Entries<Client>().Should().BeEmpty();
	}

	/// <summary>
	///		Verifies that reading clients by an empty collection of identifiers returns an empty
	///		list without querying, on a context that would throw if it were queried.
	/// </summary>
	[Fact]
	public async Task FindByIdsAsync_WithNoIds_ReturnsEmptyList()
	{
		// Arrange
		await using var database = PersistenceTestDatabase.CreateInMemory();

		// The context is disposed before the call, so any query the call issued would throw.
		var context = database.CreateContext();
		await context.DisposeAsync();
		var repository = new ClientRepository(context);

		// Act
		var clients = await repository.FindByIdsAsync([], CancellationToken.None);

		// Assert
		clients.Should().NotBeNull();
		clients.Should().BeEmpty();
	}

	/// <summary>
	///		Verifies on SQLite that removing a client deletes it and every consent, authorization
	///		code and refresh token referencing it, and leaves the users, the other client, and
	///		that client's consent and token in place.
	/// </summary>
	[Fact]
	public async Task Remove_OnSqlite_DeletesClientWithEveryConsentCodeAndTokenReferencingIt()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (userA, clientX) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var (userB, clientY) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var suffix = Guid.NewGuid().ToString("N");
		await database.SeedConsentAsync(
			userA.Id,
			clientX.Id,
			"openid",
			CancellationToken.None);
		await database.SeedConsentAsync(
			userB.Id,
			clientX.Id,
			"openid",
			CancellationToken.None);
		var consentAY = await database.SeedConsentAsync(
			userA.Id,
			clientY.Id,
			"openid",
			CancellationToken.None);
		await database.SeedRefreshTokenAsync(
			$"a-x-{suffix}",
			userA.Id,
			clientX.Id,
			Guid.NewGuid(),
			CancellationToken.None);
		await database.SeedRefreshTokenAsync(
			$"b-x-{suffix}",
			userB.Id,
			clientX.Id,
			Guid.NewGuid(),
			CancellationToken.None);
		var tokenAY = await database.SeedRefreshTokenAsync(
			$"a-y-{suffix}",
			userA.Id,
			clientY.Id,
			Guid.NewGuid(),
			CancellationToken.None);
		await database.SeedAuthorizationCodeAsync(
			userA.Id,
			clientX.Id,
			CancellationToken.None);
		await database.SeedAuthorizationCodeAsync(
			userB.Id,
			clientX.Id,
			CancellationToken.None);

		await using var removingContext = database.CreateContext();
		var repository = new ClientRepository(removingContext);
		var clientToRemove = await repository.FindByIdAsync(clientX.Id, CancellationToken.None);

		// Act
		repository.Remove(clientToRemove!);
		await ((IUnitOfWork)removingContext).SaveChangesAsync(CancellationToken.None);

		// Assert
		await using var readingContext = database.CreateContext();
		var clientIds = await readingContext.Clients
			.AsNoTracking()
			.Select(client =>
				client.Id)
			.ToListAsync(CancellationToken.None);
		var userIds = await readingContext.Users
			.AsNoTracking()
			.Select(user =>
				user.Id)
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
		var codeClientIds = await readingContext.AuthorizationCodes
			.AsNoTracking()
			.Select(authCode =>
				authCode.ClientId)
			.ToListAsync(CancellationToken.None);
		clientIds.Should().BeEquivalentTo([clientY.Id]);
		userIds.Should().BeEquivalentTo([userA.Id, userB.Id]);
		consentIds.Should().BeEquivalentTo([consentAY.Id]);
		tokenIds.Should().BeEquivalentTo([tokenAY.Id]);
		codeClientIds.Should().NotContain(clientX.Id);
	}
}
