using DMAuth.Application.Common.Interfaces;
using DMAuth.Domain.ValueObjects;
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
	/// <summary>
	///		The password hash <see cref="PersistenceTestDatabase.SeedUserAndClientAsync"/> stores.
	/// </summary>
	private const string SeededPasswordHash = "$2a$12$hashed";

	/// <summary>
	///		The password hash <see cref="StagePasswordChangeAsync"/> changes the user's password to.
	/// </summary>
	private const string ChangedPasswordHash = "$2a$12$changed";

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

	[Fact]
	public async Task SaveChangesAsync_WhenTrackedInsertViolatesUniqueTokenHash_ThrowsAndLeavesPasswordTokensAndCodesUnchanged()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (user, client) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var familyId = Guid.NewGuid();
		await SeedTokensAndCodesAsync(
			database,
			user.Id,
			client.Id,
			familyId,
			"password-atomic",
			CancellationToken.None);

		await using var context = database.CreateContext();
		await StagePasswordChangeAsync(
			context,
			user.Id,
			CancellationToken.None);
		context.RefreshTokens.Add(PersistenceTestDatabase.CreateRefreshToken(
			"password-atomic-first",
			user.Id,
			client.Id,
			familyId));

		// Act
		var save = () =>
			((IUnitOfWork)context).SaveChangesAsync(CancellationToken.None);

		// Assert
		await save.Should().ThrowAsync<DbUpdateException>();
		var passwordHash = await database.ReadPasswordHashAsync(user.Id, CancellationToken.None);
		passwordHash.Should().Be(SeededPasswordHash);
		var tokens = await database.ReadTokensOfUserAsync(user.Id, CancellationToken.None);
		tokens.Should().HaveCount(2);
		tokens.Should().OnlyContain(token =>
			token.RevokedAt == null);
		var codes = await database.ReadCodesOfUserAsync(user.Id, CancellationToken.None);
		codes.Should().HaveCount(2);
		codes.Should().OnlyContain(authCode =>
			authCode.RevokedAt == null);
	}

	[Fact]
	public async Task SaveChangesAsync_WithStagedTokenAndCodeRevocations_PersistsPasswordTokensAndCodesTogether()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (user, client) = await database.SeedUserAndClientAsync(CancellationToken.None);
		await SeedTokensAndCodesAsync(
			database,
			user.Id,
			client.Id,
			Guid.NewGuid(),
			"password-together",
			CancellationToken.None);

		await using var context = database.CreateContext();
		await StagePasswordChangeAsync(
			context,
			user.Id,
			CancellationToken.None);

		// Act
		await ((IUnitOfWork)context).SaveChangesAsync(CancellationToken.None);

		// Assert
		var passwordHash = await database.ReadPasswordHashAsync(user.Id, CancellationToken.None);
		passwordHash.Should().Be(ChangedPasswordHash);
		var tokens = await database.ReadTokensOfUserAsync(user.Id, CancellationToken.None);
		tokens.Should().HaveCount(2);
		tokens.Should().OnlyContain(token =>
			token.RevokedAt != null);
		var codes = await database.ReadCodesOfUserAsync(user.Id, CancellationToken.None);
		codes.Should().HaveCount(2);
		codes.Should().OnlyContain(authCode =>
			authCode.UsedAt == null
			&& authCode.RevokedAt != null);
	}

	[Fact]
	public async Task TrySaveChangesAsync_WhenAuthorizationCodeRevokedConcurrentlyOnSqlite_ReturnsFalseAndCommitsNothing()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (user, client) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var authorizationCode = await database.SeedAuthorizationCodeAsync(
			user.Id,
			client.Id,
			CancellationToken.None);

		await using var exchangingContext = database.CreateContext();
		await UseCodeAndIssueTokenAsync(
			exchangingContext,
			authorizationCode.Id,
			"revoked-race-exchange",
			CancellationToken.None);
		await RevokeUnusedCodesInOwnContextAsync(
			database,
			user.Id,
			CancellationToken.None);

		// Act
		var saved = await ((IUnitOfWork)exchangingContext).TrySaveChangesAsync(CancellationToken.None);

		// Assert
		saved.Should().BeFalse();
		var tokens = await database.ReadTokensOfUserAsync(user.Id, CancellationToken.None);
		tokens.Should().BeEmpty();
	}

	[Fact]
	public async Task TrySaveChangesAsync_WhenAuthorizationCodeRevokedConcurrentlyOnInMemory_ReturnsFalse()
	{
		// Arrange
		await using var database = PersistenceTestDatabase.CreateInMemory();
		var (user, client) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var authorizationCode = await database.SeedAuthorizationCodeAsync(
			user.Id,
			client.Id,
			CancellationToken.None);

		await using var exchangingContext = database.CreateContext();
		await UseCodeAndIssueTokenAsync(
			exchangingContext,
			authorizationCode.Id,
			"revoked-race-exchange",
			CancellationToken.None);
		await RevokeUnusedCodesInOwnContextAsync(
			database,
			user.Id,
			CancellationToken.None);

		// Act
		var saved = await ((IUnitOfWork)exchangingContext).TrySaveChangesAsync(CancellationToken.None);

		// Assert
		saved.Should().BeFalse();
	}

	[Fact]
	public async Task TrySaveChangesAsync_AfterReturningFalse_DiscardsStagedCodeRevocation()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (user, client) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var unusedCode = await database.SeedAuthorizationCodeAsync(
			user.Id,
			client.Id,
			CancellationToken.None);
		var racedCode = await database.SeedAuthorizationCodeAsync(
			user.Id,
			client.Id,
			CancellationToken.None);

		await using var winningContext = database.CreateContext();
		await using var losingContext = database.CreateContext();
		await UseCodeAndIssueTokenAsync(
			winningContext,
			racedCode.Id,
			"discard-winner",
			CancellationToken.None);
		await UseCodeAndIssueTokenAsync(
			losingContext,
			racedCode.Id,
			"discard-loser",
			CancellationToken.None);
		await ((IUnitOfWork)winningContext).TrySaveChangesAsync(CancellationToken.None);

		await new AuthorizationCodeRepository(losingContext)
			.RevokeUnusedByUserAsync(user.Id, CancellationToken.None);
		var saved = await ((IUnitOfWork)losingContext).TrySaveChangesAsync(CancellationToken.None);

		// Act
		await ((IUnitOfWork)losingContext).SaveChangesAsync(CancellationToken.None);

		// Assert
		saved.Should().BeFalse();
		var codes = await database.ReadCodesOfUserAsync(user.Id, CancellationToken.None);
		codes.Should().ContainSingle(authCode =>
			authCode.Id == unusedCode.Id
			&& authCode.RevokedAt == null);
	}

	[Fact]
	public async Task SaveChangesAsync_AfterThrowing_DiscardsStagedRevocations()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var (user, client) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var familyId = Guid.NewGuid();
		await SeedTokensAndCodesAsync(
			database,
			user.Id,
			client.Id,
			familyId,
			"discard-after-throw",
			CancellationToken.None);

		await using var context = database.CreateContext();
		await new RefreshTokenRepository(context)
			.RevokeByUserAsync(user.Id, CancellationToken.None);
		await new AuthorizationCodeRepository(context)
			.RevokeUnusedByUserAsync(user.Id, CancellationToken.None);
		context.RefreshTokens.Add(PersistenceTestDatabase.CreateRefreshToken(
			"discard-after-throw-first",
			user.Id,
			client.Id,
			familyId));
		var failingSave = () =>
			((IUnitOfWork)context).SaveChangesAsync(CancellationToken.None);
		await failingSave.Should().ThrowAsync<DbUpdateException>();
		context.ChangeTracker.Clear();

		// Act
		await ((IUnitOfWork)context).SaveChangesAsync(CancellationToken.None);

		// Assert
		var codes = await database.ReadCodesOfUserAsync(user.Id, CancellationToken.None);
		codes.Should().HaveCount(2);
		codes.Should().OnlyContain(authCode =>
			authCode.RevokedAt == null);
		var tokens = await database.ReadTokensOfUserAsync(user.Id, CancellationToken.None);
		tokens.Should().HaveCount(2);
		tokens.Should().OnlyContain(token =>
			token.RevokedAt == null);
	}

	/// <summary>
	///		Saves two live refresh tokens, named after the given prefix, and two unused
	///		authorization codes for the user.
	/// </summary>
	private static async Task SeedTokensAndCodesAsync(
		PersistenceTestDatabase database,
		Guid userId,
		Guid clientId,
		Guid familyId,
		string tokenHashPrefix,
		CancellationToken cancellationToken)
	{
		await database.SeedRefreshTokenAsync(
			$"{tokenHashPrefix}-first",
			userId,
			clientId,
			familyId,
			cancellationToken);
		await database.SeedRefreshTokenAsync(
			$"{tokenHashPrefix}-second",
			userId,
			clientId,
			familyId,
			cancellationToken);
		await database.SeedAuthorizationCodeAsync(
			userId,
			clientId,
			cancellationToken);
		await database.SeedAuthorizationCodeAsync(
			userId,
			clientId,
			cancellationToken);
	}

	/// <summary>
	///		Stages in the given context what a password change does, without saving: the
	///		revocation of the user's refresh tokens and unused authorization codes, and the
	///		password change itself as a tracked change.
	/// </summary>
	private static async Task StagePasswordChangeAsync(
		DmAuthDbContext context,
		Guid userId,
		CancellationToken cancellationToken)
	{
		await new RefreshTokenRepository(context)
			.RevokeByUserAsync(userId, cancellationToken);
		await new AuthorizationCodeRepository(context)
			.RevokeUnusedByUserAsync(userId, cancellationToken);

		var user = await context.Users
			.FirstAsync(
				storedUser =>
					storedUser.Id == userId,
				cancellationToken);

		user.ChangePassword(new HashedPassword(ChangedPasswordHash));
	}

	/// <summary>
	///		Stages the revocation of the user's unused authorization codes in its own context and
	///		commits it.
	/// </summary>
	private static async Task RevokeUnusedCodesInOwnContextAsync(
		PersistenceTestDatabase database,
		Guid userId,
		CancellationToken cancellationToken)
	{
		await using var revokingContext = database.CreateContext();
		await new AuthorizationCodeRepository(revokingContext)
			.RevokeUnusedByUserAsync(userId, cancellationToken);

		await ((IUnitOfWork)revokingContext).SaveChangesAsync(cancellationToken);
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
