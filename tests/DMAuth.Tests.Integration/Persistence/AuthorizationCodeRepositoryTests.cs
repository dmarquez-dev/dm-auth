using DMAuth.Application.Common.Interfaces;
using DMAuth.Infrastructure.Persistence.Repositories;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace DMAuth.Tests.Integration.Persistence;

/// <summary>
///		Persistence tests for <see cref="AuthorizationCodeRepository"/>: a staged revocation of a
///		user's unused authorization codes revokes, when the unit of work saves, exactly the codes
///		of that user that are unused at that moment.
/// </summary>
public class AuthorizationCodeRepositoryTests
{
	[Fact]
	public async Task RevokeUnusedByUserAsync_OnSqlite_RevokesUnusedCodesOfUser()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);

		// Act and Assert
		await AssertRevokesUnusedCodesOfUserAsync(database);
	}

	[Fact]
	public async Task RevokeUnusedByUserAsync_OnInMemory_RevokesUnusedCodesOfUser()
	{
		// Arrange
		await using var database = PersistenceTestDatabase.CreateInMemory();

		// Act and Assert
		await AssertRevokesUnusedCodesOfUserAsync(database);
	}

	[Fact]
	public async Task RevokeUnusedByUserAsync_OnSqlite_LeavesUsedCodeUnrevoked()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (user, client) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var usedCode = await database.SeedAuthorizationCodeAsync(
			user.Id,
			client.Id,
			CancellationToken.None);
		await MarkUsedAsync(
			database,
			usedCode.Id,
			CancellationToken.None);
		var usedAtBefore = (await database.ReadCodesOfUserAsync(user.Id, CancellationToken.None))
			.Single(authCode =>
				authCode.Id == usedCode.Id)
			.UsedAt;

		await using var revokingContext = database.CreateContext();
		await new AuthorizationCodeRepository(revokingContext)
			.RevokeUnusedByUserAsync(user.Id, CancellationToken.None);

		// Act
		await ((IUnitOfWork)revokingContext).SaveChangesAsync(CancellationToken.None);

		// Assert
		usedAtBefore.Should().NotBeNull();
		var codes = await database.ReadCodesOfUserAsync(user.Id, CancellationToken.None);
		codes.Should().ContainSingle(authCode =>
			authCode.Id == usedCode.Id
			&& authCode.RevokedAt == null
			&& authCode.UsedAt == usedAtBefore);
	}

	[Fact]
	public async Task RevokeUnusedByUserAsync_OnSqlite_LeavesOtherUsersCodesUnrevoked()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (user, client) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var (otherUser, otherClient) = await database.SeedUserAndClientAsync(CancellationToken.None);
		await database.SeedAuthorizationCodeAsync(
			user.Id,
			client.Id,
			CancellationToken.None);
		await database.SeedAuthorizationCodeAsync(
			otherUser.Id,
			otherClient.Id,
			CancellationToken.None);

		await using var revokingContext = database.CreateContext();
		await new AuthorizationCodeRepository(revokingContext)
			.RevokeUnusedByUserAsync(user.Id, CancellationToken.None);

		// Act
		await ((IUnitOfWork)revokingContext).SaveChangesAsync(CancellationToken.None);

		// Assert
		var codes = await database.ReadCodesOfUserAsync(user.Id, CancellationToken.None);
		codes.Should().ContainSingle(authCode =>
			authCode.RevokedAt != null);
		var otherCodes = await database.ReadCodesOfUserAsync(otherUser.Id, CancellationToken.None);
		otherCodes.Should().ContainSingle(authCode =>
			authCode.RevokedAt == null);
	}

	[Fact]
	public async Task RevokeUnusedByUserAsync_WhenCodeIssuedAfterStagingOnSqlite_RevokesIt()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (user, client) = await database.SeedUserAndClientAsync(CancellationToken.None);

		await using var revokingContext = database.CreateContext();
		await new AuthorizationCodeRepository(revokingContext)
			.RevokeUnusedByUserAsync(user.Id, CancellationToken.None);

		var lateCode = await database.SeedAuthorizationCodeAsync(
			user.Id,
			client.Id,
			CancellationToken.None);

		// Act
		await ((IUnitOfWork)revokingContext).SaveChangesAsync(CancellationToken.None);

		// Assert
		var codes = await database.ReadCodesOfUserAsync(user.Id, CancellationToken.None);
		codes.Should().ContainSingle(authCode =>
			authCode.Id == lateCode.Id
			&& authCode.RevokedAt != null);
	}

	/// <summary>
	///		Seeds two unused codes for one user, stages their revocation, saves through the unit
	///		of work, and asserts both are revoked and still unused.
	/// </summary>
	private static async Task AssertRevokesUnusedCodesOfUserAsync(PersistenceTestDatabase database)
	{
		var (user, client) = await database.SeedUserAndClientAsync(CancellationToken.None);
		await database.SeedAuthorizationCodeAsync(
			user.Id,
			client.Id,
			CancellationToken.None);
		await database.SeedAuthorizationCodeAsync(
			user.Id,
			client.Id,
			CancellationToken.None);

		await using var revokingContext = database.CreateContext();
		await new AuthorizationCodeRepository(revokingContext)
			.RevokeUnusedByUserAsync(user.Id, CancellationToken.None);

		await ((IUnitOfWork)revokingContext).SaveChangesAsync(CancellationToken.None);

		var codes = await database.ReadCodesOfUserAsync(user.Id, CancellationToken.None);
		codes.Should().HaveCount(2);
		codes.Should().OnlyContain(authCode =>
			authCode.RevokedAt != null
			&& authCode.UsedAt == null);
	}

	/// <summary>
	///		Marks the authorization code used in its own context and commits it.
	/// </summary>
	private static async Task MarkUsedAsync(
		PersistenceTestDatabase database,
		Guid authorizationCodeId,
		CancellationToken cancellationToken)
	{
		await using var usingContext = database.CreateContext();
		var authorizationCode = await usingContext.AuthorizationCodes
			.FirstAsync(
				authCode =>
					authCode.Id == authorizationCodeId,
				cancellationToken);

		authorizationCode.MarkAsUsed();

		await ((IUnitOfWork)usingContext).SaveChangesAsync(cancellationToken);
	}
}
