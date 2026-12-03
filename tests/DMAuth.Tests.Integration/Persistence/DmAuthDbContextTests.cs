using DMAuth.Application.Common.Interfaces;
using DMAuth.Infrastructure.Persistence;
using DMAuth.Infrastructure.Persistence.Repositories;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;

namespace DMAuth.Tests.Integration.Persistence;

/// <summary>
///		Persistence tests for <see cref="DmAuthDbContext"/> as the unit of work: staged
///		revocations commit with the tracked changes in one transaction, and a lost single-use
///		race is reported rather than thrown.
/// </summary>
public class DmAuthDbContextTests
{
	[Fact]
	public async Task SaveChangesAsync_WithStagedRevocationUnderRetryingExecutionStrategy_RevokesTokensOfUser()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (user, client) = await database.SeedUserAndClientAsync(CancellationToken.None);
		await database.SeedRefreshTokenAsync(
			"strategy-first",
			user.Id,
			client.Id,
			Guid.NewGuid(),
			CancellationToken.None);
		await database.SeedRefreshTokenAsync(
			"strategy-second",
			user.Id,
			client.Id,
			Guid.NewGuid(),
			CancellationToken.None);

		await using var context = database.CreateContext();
		await new RefreshTokenRepository(context)
			.RevokeByUserAsync(user.Id, CancellationToken.None);

		// Act
		await ((IUnitOfWork)context).SaveChangesAsync(CancellationToken.None);

		// Assert
		var tokens = await database.ReadTokensOfUserAsync(user.Id, CancellationToken.None);
		tokens.Should().HaveCount(2);
		tokens.Should().OnlyContain(token =>
			token.RevokedAt != null);
	}

	[Fact]
	public async Task SaveChangesAsync_WhenTrackedInsertViolatesUniqueTokenHash_ThrowsAndLeavesTokensOfUserLive()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (user, client) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var familyId = Guid.NewGuid();
		await database.SeedRefreshTokenAsync(
			"atomic-duplicate",
			user.Id,
			client.Id,
			familyId,
			CancellationToken.None);
		await database.SeedRefreshTokenAsync(
			"atomic-other",
			user.Id,
			client.Id,
			familyId,
			CancellationToken.None);

		await using var context = database.CreateContext();
		var repository = new RefreshTokenRepository(context);
		await repository.RevokeByUserAsync(user.Id, CancellationToken.None);
		repository.Add(PersistenceTestDatabase.CreateRefreshToken(
			"atomic-duplicate",
			user.Id,
			client.Id,
			familyId));

		// Act
		var save = () =>
			((IUnitOfWork)context).SaveChangesAsync(CancellationToken.None);

		// Assert
		await save.Should().ThrowAsync<DbUpdateException>();
		var tokens = await database.ReadTokensOfUserAsync(user.Id, CancellationToken.None);
		tokens.Should().HaveCount(2);
		tokens.Should().OnlyContain(token =>
			token.RevokedAt == null);
	}

	[Fact]
	public async Task TrySaveChangesAsync_WithoutConflict_ReturnsTrueAndCommits()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (user, client) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var authorizationCode = await database.SeedAuthorizationCodeAsync(
			user.Id,
			client.Id,
			CancellationToken.None);

		await using var context = database.CreateContext();
		await UseCodeAndIssueTokenAsync(
			context,
			authorizationCode.Id,
			"single-exchange",
			CancellationToken.None);

		// Act
		var saved = await ((IUnitOfWork)context).TrySaveChangesAsync(CancellationToken.None);

		// Assert
		saved.Should().BeTrue();
		var tokens = await database.ReadTokensOfUserAsync(user.Id, CancellationToken.None);
		tokens.Should().ContainSingle(token =>
			token.TokenHash == "single-exchange"
			&& token.RevokedAt == null);
	}

	[Fact]
	public async Task TrySaveChangesAsync_WhenAuthorizationCodeUsedConcurrentlyOnSqlite_ReturnsFalseAndCommitsNothing()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (user, client) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var authorizationCode = await database.SeedAuthorizationCodeAsync(
			user.Id,
			client.Id,
			CancellationToken.None);

		await using var winningContext = database.CreateContext();
		await using var losingContext = database.CreateContext();
		await UseCodeAndIssueTokenAsync(
			winningContext,
			authorizationCode.Id,
			"code-race-winner",
			CancellationToken.None);
		await UseCodeAndIssueTokenAsync(
			losingContext,
			authorizationCode.Id,
			"code-race-loser",
			CancellationToken.None);
		await ((IUnitOfWork)winningContext).TrySaveChangesAsync(CancellationToken.None);

		// Act
		var saved = await ((IUnitOfWork)losingContext).TrySaveChangesAsync(CancellationToken.None);

		// Assert
		saved.Should().BeFalse();
		var tokens = await database.ReadTokensOfUserAsync(user.Id, CancellationToken.None);
		tokens.Should().ContainSingle(token =>
			token.TokenHash == "code-race-winner");
		tokens.Should().NotContain(token =>
			token.TokenHash == "code-race-loser");
	}

	[Fact]
	public async Task TrySaveChangesAsync_WhenAuthorizationCodeUsedConcurrentlyOnInMemory_ReturnsFalse()
	{
		// Arrange
		await using var database = PersistenceTestDatabase.CreateInMemory();
		var (user, client) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var authorizationCode = await database.SeedAuthorizationCodeAsync(
			user.Id,
			client.Id,
			CancellationToken.None);

		await using var winningContext = database.CreateContext();
		await using var losingContext = database.CreateContext();
		await UseCodeAndIssueTokenAsync(
			winningContext,
			authorizationCode.Id,
			"code-race-winner",
			CancellationToken.None);
		await UseCodeAndIssueTokenAsync(
			losingContext,
			authorizationCode.Id,
			"code-race-loser",
			CancellationToken.None);
		await ((IUnitOfWork)winningContext).TrySaveChangesAsync(CancellationToken.None);

		// Act
		var saved = await ((IUnitOfWork)losingContext).TrySaveChangesAsync(CancellationToken.None);

		// Assert
		saved.Should().BeFalse();
	}

	[Fact]
	public async Task TrySaveChangesAsync_AfterReturningFalse_AcceptsStagedFamilyRevocationAndRevokesWinnersToken()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (user, client) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var authorizationCode = await database.SeedAuthorizationCodeAsync(
			user.Id,
			client.Id,
			CancellationToken.None);

		await using var winningContext = database.CreateContext();
		await using var losingContext = database.CreateContext();
		await UseCodeAndIssueTokenAsync(
			winningContext,
			authorizationCode.Id,
			"recovery-winner",
			CancellationToken.None);
		await UseCodeAndIssueTokenAsync(
			losingContext,
			authorizationCode.Id,
			"recovery-loser",
			CancellationToken.None);
		await ((IUnitOfWork)winningContext).TrySaveChangesAsync(CancellationToken.None);
		await ((IUnitOfWork)losingContext).TrySaveChangesAsync(CancellationToken.None);

		await new RefreshTokenRepository(losingContext)
			.RevokeByTokenFamilyAsync(authorizationCode.Id, CancellationToken.None);

		// Act
		var save = () =>
			((IUnitOfWork)losingContext).SaveChangesAsync(CancellationToken.None);

		// Assert
		await save.Should().NotThrowAsync();
		var tokens = await database.ReadTokensOfUserAsync(user.Id, CancellationToken.None);
		tokens.Should().ContainSingle(token =>
			token.TokenHash == "recovery-winner"
			&& token.RevokedAt != null);
		tokens.Should().NotContain(token =>
			token.TokenHash == "recovery-loser");
	}

	/// <summary>
	///		Loads the authorization code in the given context, marks it used, and adds the refresh
	///		token its exchange would issue, in the code's family, without saving.
	/// </summary>
	private static async Task UseCodeAndIssueTokenAsync(
		DmAuthDbContext context,
		Guid authorizationCodeId,
		string tokenHash,
		CancellationToken cancellationToken)
	{
		var authorizationCode = await context.AuthorizationCodes
			.FirstAsync(
				code =>
					code.Id == authorizationCodeId,
				cancellationToken);

		authorizationCode.MarkAsUsed();
		context.RefreshTokens.Add(PersistenceTestDatabase.CreateRefreshToken(
			tokenHash,
			authorizationCode.UserId,
			authorizationCode.ClientId,
			authorizationCode.Id));
	}
}
