using DMAuth.Application.Common.Interfaces;
using DMAuth.Infrastructure.Persistence.Repositories;
using FluentAssertions;

namespace DMAuth.Tests.Integration.Persistence;

/// <summary>
///		Persistence tests for <see cref="RefreshTokenRepository"/>: a staged user-wide or
///		family-wide revocation revokes a token another context inserted after it was staged.
/// </summary>
public class RefreshTokenRepositoryTests
{
	[Fact]
	public async Task RevokeByUserAsync_WhenRotationCommitsBeforeSaveOnSqlite_LeavesNoLiveTokenOfUser()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (user, client) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var familyId = Guid.NewGuid();
		await database.SeedRefreshTokenAsync(
			"user-race-original",
			user.Id,
			client.Id,
			familyId,
			CancellationToken.None);

		await using var revokingContext = database.CreateContext();
		await new RefreshTokenRepository(revokingContext)
			.RevokeByUserAsync(user.Id, CancellationToken.None);

		await RotateAsync(
			database,
			"user-race-original",
			"user-race-replacement",
			CancellationToken.None);

		// Act
		var save = () =>
			((IUnitOfWork)revokingContext).SaveChangesAsync(CancellationToken.None);

		// Assert
		await save.Should().NotThrowAsync();
		var tokens = await database.ReadTokensOfUserAsync(user.Id, CancellationToken.None);
		tokens.Should().HaveCount(2);
		tokens.Should().OnlyContain(token =>
			token.RevokedAt != null);
	}

	[Fact]
	public async Task RevokeByUserAsync_WhenRotationCommitsBeforeSaveOnInMemory_LeavesNoLiveTokenOfUser()
	{
		// Arrange
		await using var database = PersistenceTestDatabase.CreateInMemory();
		var (user, client) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var familyId = Guid.NewGuid();
		await database.SeedRefreshTokenAsync(
			"user-race-original",
			user.Id,
			client.Id,
			familyId,
			CancellationToken.None);

		await using var revokingContext = database.CreateContext();
		await new RefreshTokenRepository(revokingContext)
			.RevokeByUserAsync(user.Id, CancellationToken.None);

		await RotateAsync(
			database,
			"user-race-original",
			"user-race-replacement",
			CancellationToken.None);

		// Act
		var save = () =>
			((IUnitOfWork)revokingContext).SaveChangesAsync(CancellationToken.None);

		// Assert
		await save.Should().NotThrowAsync();
		var tokens = await database.ReadTokensOfUserAsync(user.Id, CancellationToken.None);
		tokens.Should().HaveCount(2);
		tokens.Should().OnlyContain(token =>
			token.RevokedAt != null);
	}

	[Fact]
	public async Task RevokeByTokenFamilyAsync_WhenRotationCommitsBeforeSaveOnSqlite_LeavesNoLiveTokenInFamily()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (user, client) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var familyId = Guid.NewGuid();
		var otherFamilyId = Guid.NewGuid();
		await database.SeedRefreshTokenAsync(
			"family-race-original",
			user.Id,
			client.Id,
			familyId,
			CancellationToken.None);
		await database.SeedRefreshTokenAsync(
			"family-race-other-family",
			user.Id,
			client.Id,
			otherFamilyId,
			CancellationToken.None);

		await using var revokingContext = database.CreateContext();
		await new RefreshTokenRepository(revokingContext)
			.RevokeByTokenFamilyAsync(familyId, CancellationToken.None);

		await RotateAsync(
			database,
			"family-race-original",
			"family-race-replacement",
			CancellationToken.None);

		// Act
		var save = () =>
			((IUnitOfWork)revokingContext).SaveChangesAsync(CancellationToken.None);

		// Assert
		await save.Should().NotThrowAsync();
		var tokens = await database.ReadTokensOfUserAsync(user.Id, CancellationToken.None);
		tokens
			.Where(token =>
				token.FamilyId == familyId)
			.Should()
			.HaveCount(2)
			.And.OnlyContain(token =>
				token.RevokedAt != null);
		tokens.Should().ContainSingle(token =>
			token.TokenHash == "family-race-other-family"
			&& token.RevokedAt == null);
	}

	[Fact]
	public async Task RevokeByTokenFamilyAsync_WhenRotationCommitsBeforeSaveOnInMemory_LeavesNoLiveTokenInFamily()
	{
		// Arrange
		await using var database = PersistenceTestDatabase.CreateInMemory();
		var (user, client) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var familyId = Guid.NewGuid();
		var otherFamilyId = Guid.NewGuid();
		await database.SeedRefreshTokenAsync(
			"family-race-original",
			user.Id,
			client.Id,
			familyId,
			CancellationToken.None);
		await database.SeedRefreshTokenAsync(
			"family-race-other-family",
			user.Id,
			client.Id,
			otherFamilyId,
			CancellationToken.None);

		await using var revokingContext = database.CreateContext();
		await new RefreshTokenRepository(revokingContext)
			.RevokeByTokenFamilyAsync(familyId, CancellationToken.None);

		await RotateAsync(
			database,
			"family-race-original",
			"family-race-replacement",
			CancellationToken.None);

		// Act
		var save = () =>
			((IUnitOfWork)revokingContext).SaveChangesAsync(CancellationToken.None);

		// Assert
		await save.Should().NotThrowAsync();
		var tokens = await database.ReadTokensOfUserAsync(user.Id, CancellationToken.None);
		tokens
			.Where(token =>
				token.FamilyId == familyId)
			.Should()
			.HaveCount(2)
			.And.OnlyContain(token =>
				token.RevokedAt != null);
		tokens.Should().ContainSingle(token =>
			token.TokenHash == "family-race-other-family"
			&& token.RevokedAt == null);
	}

	/// <summary>
	///		Rotates a refresh token in its own context and commits it: the original is marked
	///		replaced, and a live replacement joins its family.
	/// </summary>
	private static async Task RotateAsync(
		PersistenceTestDatabase database,
		string originalTokenHash,
		string replacementTokenHash,
		CancellationToken cancellationToken)
	{
		await using var rotatingContext = database.CreateContext();
		var repository = new RefreshTokenRepository(rotatingContext);
		var original = await repository.FindByTokenHashAsync(originalTokenHash, cancellationToken);

		original!.Rotate(replacementTokenHash);
		repository.Add(PersistenceTestDatabase.CreateRefreshToken(
			replacementTokenHash,
			original.UserId,
			original.ClientId,
			original.FamilyId));

		await ((IUnitOfWork)rotatingContext).SaveChangesAsync(cancellationToken);
	}
}
