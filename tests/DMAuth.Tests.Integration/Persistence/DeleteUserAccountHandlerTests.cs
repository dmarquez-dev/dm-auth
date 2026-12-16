using System.Data.Common;
using DMAuth.Application.Common.Interfaces;
using DMAuth.Application.Features.Users.DeleteAccount;
using DMAuth.Domain.ValueObjects;
using DMAuth.Infrastructure.Persistence;
using DMAuth.Infrastructure.Persistence.Repositories;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NSubstitute;
using NSubstitute.Extensions;

namespace DMAuth.Tests.Integration.Persistence;

/// <summary>
///		Persistence tests for <see cref="DeleteUserAccountHandler"/> on SQLite, a relational
///		provider: the handler's one save deletes the user, the clients it owns and every row that
///		depends on them, and a save that fails part-way deletes nothing.
///		The cascade and rollback asserted here hold only on a relational provider; the EF Core
///		in-memory provider neither cascades to untracked rows nor rolls back.
/// </summary>
public class DeleteUserAccountHandlerTests
{
	private const string DeleteFromClients = "DELETE FROM \"Clients\"";
	private const string DeleteFromUsers = "DELETE FROM \"Users\"";

	private readonly IPasswordHasher _passwordHasher;
	private readonly DbCommandInterceptor _commandInterceptor;

	/// <summary>
	///		Creates the password hasher substitute and the partial command interceptor substitute,
	///		which passes every command through until a test configures it.
	/// </summary>
	public DeleteUserAccountHandlerTests()
	{
		_passwordHasher = Substitute.For<IPasswordHasher>();
		_commandInterceptor = Substitute.ForPartsOf<DbCommandInterceptor>();
	}

	/// <summary>
	///		Verifies on SQLite that the handler, given the correct password, deletes user A, the
	///		client X it owns and every consent, refresh token and authorization code of A or of X,
	///		and leaves user B, B's client Y, and B's consent and token for Y.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Handle_OnSqliteWithCorrectPassword_DeletesUserClientsAndEveryDependentRow()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var seeded = await SeedAsync(database);
		_passwordHasher.Verify(Arg.Any<string>(), Arg.Any<HashedPassword>())
			.Returns(true);

		await using var handlerContext = database.CreateContext();
		var handler = CreateHandler(handlerContext);
		var command = new DeleteUserAccountCommand(
			seeded.UserA,
			"Secure1!");

		// Act
		var result = await handler.Handle(command, CancellationToken.None);

		// Assert
		result.IsSuccess.Should().BeTrue();
		var stored = await ReadStoredIdsAsync(database);
		stored.UserIds.Should().BeEquivalentTo([seeded.UserB]);
		stored.ClientIds.Should().BeEquivalentTo([seeded.ClientY]);
		stored.ConsentIds.Should().BeEquivalentTo([seeded.ConsentBY]);
		stored.TokenIds.Should().BeEquivalentTo([seeded.TokenBY]);
		stored.CodeIds.Should().BeEmpty();
	}

	/// <summary>
	///		Verifies on SQLite that when the user's delete command fails after the owned client's
	///		delete command has completed in the same save, the handler throws and the user, the
	///		clients and every seeded consent, refresh token and authorization code are still there.
	/// </summary>
	/// <returns>
	///		A task that completes when the test has run.
	/// </returns>
	[Fact]
	public async Task Handle_OnSqliteWhenUserDeleteFails_LeavesUserClientsAndDependentRowsInPlace()
	{
		// Arrange
		await using var database = await PersistenceTestDatabase.CreateSqliteAsync(CancellationToken.None);
		var seeded = await SeedAsync(database);
		_passwordHasher.Verify(Arg.Any<string>(), Arg.Any<HashedPassword>())
			.Returns(true);

		var completedCommandTexts = new List<string>();
		List<string>? commandTextsCompletedBeforeThrow = null;
		_commandInterceptor.Configure()
			.ReaderExecutingAsync(
				Arg.Any<DbCommand>(),
				Arg.Any<CommandEventData>(),
				Arg.Any<InterceptionResult<DbDataReader>>(),
				Arg.Any<CancellationToken>())
			.Returns(callInfo =>
			{
				var commandText = callInfo.Arg<DbCommand>().CommandText;

				if (commandTextsCompletedBeforeThrow is null
					&& commandText.Contains(DeleteFromUsers, StringComparison.Ordinal))
				{
					commandTextsCompletedBeforeThrow = [.. completedCommandTexts];

					throw new InvalidOperationException("Simulated failure of the user delete command.");
				}

				return new ValueTask<InterceptionResult<DbDataReader>>(
					callInfo.Arg<InterceptionResult<DbDataReader>>());
			});
		_commandInterceptor.Configure()
			.ReaderExecutedAsync(
				Arg.Any<DbCommand>(),
				Arg.Any<CommandExecutedEventData>(),
				Arg.Any<DbDataReader>(),
				Arg.Any<CancellationToken>())
			.Returns(callInfo =>
			{
				completedCommandTexts.Add(callInfo.Arg<DbCommand>().CommandText);

				return new ValueTask<DbDataReader>(callInfo.Arg<DbDataReader>());
			});

		await using var handlerContext = database.CreateContext(_commandInterceptor);
		var handler = CreateHandler(handlerContext);
		var command = new DeleteUserAccountCommand(
			seeded.UserA,
			"Secure1!");

		// Act
		var handle = () =>
			handler.Handle(command, CancellationToken.None);

		// Assert
		(await handle.Should().ThrowAsync<DbUpdateException>())
			.WithInnerException<InvalidOperationException>()
			.WithMessage("Simulated failure of the user delete command.");
		commandTextsCompletedBeforeThrow.Should().NotBeNull(
			"the user's delete command must have been reached and failed");
		commandTextsCompletedBeforeThrow.Should().Contain(
			commandText =>
				commandText.Contains(DeleteFromClients, StringComparison.Ordinal),
			"a client delete command must have completed in the same save before the user's delete failed");
		var stored = await ReadStoredIdsAsync(database);
		stored.UserIds.Should().BeEquivalentTo([seeded.UserA, seeded.UserB]);
		stored.ClientIds.Should().BeEquivalentTo([seeded.ClientX, seeded.ClientY]);
		stored.ConsentIds.Should().BeEquivalentTo(seeded.ConsentIds);
		stored.TokenIds.Should().BeEquivalentTo(seeded.TokenIds);
		stored.CodeIds.Should().BeEquivalentTo(seeded.CodeIds);
	}

	private DeleteUserAccountHandler CreateHandler(DmAuthDbContext context) =>
		new(
			new UserRepository(context),
			new ClientRepository(context),
			_passwordHasher,
			context);

	private static async Task<(
		Guid UserA,
		Guid UserB,
		Guid ClientX,
		Guid ClientY,
		Guid ConsentBY,
		Guid TokenBY,
		List<Guid> ConsentIds,
		List<Guid> TokenIds,
		List<Guid> CodeIds)> SeedAsync(PersistenceTestDatabase database)
	{
		var (userA, clientX) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var (userB, clientY) = await database.SeedUserAndClientAsync(CancellationToken.None);
		var suffix = Guid.NewGuid().ToString("N");
		var consentBX = await database.SeedConsentAsync(
			userB.Id,
			clientX.Id,
			"openid",
			CancellationToken.None);
		var consentAY = await database.SeedConsentAsync(
			userA.Id,
			clientY.Id,
			"openid",
			CancellationToken.None);
		var consentBY = await database.SeedConsentAsync(
			userB.Id,
			clientY.Id,
			"openid",
			CancellationToken.None);
		var tokenBX = await database.SeedRefreshTokenAsync(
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
		var tokenBY = await database.SeedRefreshTokenAsync(
			$"b-y-{suffix}",
			userB.Id,
			clientY.Id,
			Guid.NewGuid(),
			CancellationToken.None);
		var codeBX = await database.SeedAuthorizationCodeAsync(
			userB.Id,
			clientX.Id,
			CancellationToken.None);
		var codeAY = await database.SeedAuthorizationCodeAsync(
			userA.Id,
			clientY.Id,
			CancellationToken.None);

		return (
			userA.Id,
			userB.Id,
			clientX.Id,
			clientY.Id,
			consentBY.Id,
			tokenBY.Id,
			[consentBX.Id, consentAY.Id, consentBY.Id],
			[tokenBX.Id, tokenAY.Id, tokenBY.Id],
			[codeBX.Id, codeAY.Id]);
	}

	private static async Task<(
		List<Guid> UserIds,
		List<Guid> ClientIds,
		List<Guid> ConsentIds,
		List<Guid> TokenIds,
		List<Guid> CodeIds)> ReadStoredIdsAsync(PersistenceTestDatabase database)
	{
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
		var codeIds = await readingContext.AuthorizationCodes
			.AsNoTracking()
			.Select(authCode =>
				authCode.Id)
			.ToListAsync(CancellationToken.None);

		return (
			userIds,
			clientIds,
			consentIds,
			tokenIds,
			codeIds);
	}
}
