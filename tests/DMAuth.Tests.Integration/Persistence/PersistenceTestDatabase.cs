using DMAuth.Domain.Entities.AuthorizationCode;
using DMAuth.Domain.Entities.Client;
using DMAuth.Domain.Entities.Consent;
using DMAuth.Domain.Entities.RefreshToken;
using DMAuth.Domain.Entities.User;
using DMAuth.Domain.Enums;
using DMAuth.Domain.ValueObjects;
using DMAuth.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace DMAuth.Tests.Integration.Persistence;

/// <summary>
///		One isolated database for persistence tests, on either SQLite in memory (a relational
///		provider, run through <see cref="RetryingSqliteExecutionStrategy"/>) or the EF Core
///		in-memory provider, from which any number of independent contexts are created.
/// </summary>
public sealed class PersistenceTestDatabase
	: IAsyncDisposable
{
	private readonly SqliteConnection? _connection;
	private readonly string _inMemoryDatabaseName = Guid.NewGuid().ToString("N");

	private PersistenceTestDatabase(SqliteConnection? connection)
	{
		_connection = connection;
	}

	/// <summary>
	///		Creates an empty SQLite in-memory database with the application's schema.
	/// </summary>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		The database; the caller disposes it.
	/// </returns>
	public static async Task<PersistenceTestDatabase> CreateSqliteAsync(CancellationToken cancellationToken)
	{
		var connection = new SqliteConnection("Data Source=:memory:");
		await connection.OpenAsync(cancellationToken);

		var database = new PersistenceTestDatabase(connection);

		await using var context = database.CreateContext();
		await context.Database.EnsureCreatedAsync(cancellationToken);

		return database;
	}

	/// <summary>
	///		Creates an empty database on the EF Core in-memory provider.
	/// </summary>
	/// <returns>
	///		The database; the caller disposes it.
	/// </returns>
	public static PersistenceTestDatabase CreateInMemory() =>
		new(null);

	/// <summary>
	///		Creates a new context over this database, sharing no tracked state with any other,
	///		with the given interceptors added to its options in the order given; with none, it is
	///		exactly the base context.
	/// </summary>
	/// <param name="interceptors">
	///		The interceptors to add to the context's options, in order.
	/// </param>
	/// <returns>
	///		The context; the caller disposes it.
	/// </returns>
	public DmAuthDbContext CreateContext(params IInterceptor[] interceptors)
	{
		var optionsBuilder = new DbContextOptionsBuilder<DmAuthDbContext>();

		if (interceptors.Length > 0)
		{
			optionsBuilder.AddInterceptors(interceptors);
		}

		if (_connection is null)
		{
			optionsBuilder.UseInMemoryDatabase(_inMemoryDatabaseName);

			return new DmAuthDbContext(optionsBuilder.Options);
		}

		optionsBuilder.UseSqlite(
			_connection,
			sqliteOptions =>
				sqliteOptions.ExecutionStrategy(dependencies =>
					new RetryingSqliteExecutionStrategy(dependencies)));

		return new SqliteDmAuthDbContext(optionsBuilder.Options);
	}

	/// <summary>
	///		Saves a new user and a client that user owns, which refresh tokens and authorization
	///		codes reference.
	/// </summary>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		The saved user and client.
	/// </returns>
	public async Task<(User User, Client Client)> SeedUserAndClientAsync(CancellationToken cancellationToken)
	{
		var suffix = Guid.NewGuid().ToString("N")[..8];
		var user = new User(
			new Email($"persistence-{suffix}@example.com"),
			$"persistence-{suffix}",
			new HashedPassword("$2a$12$hashed"),
			"Persistence User");
		var client = new Client(
			$"dmauth_persistence_{suffix}",
			"Persistence Client",
			ClientType.Public,
			user.Id,
			["https://example.com/callback"],
			["openid", "offline_access"]);

		await using var context = CreateContext();
		context.Users.Add(user);
		context.Clients.Add(client);
		await context.SaveChangesAsync(cancellationToken);

		return (user, client);
	}

	/// <summary>
	///		Saves a live refresh token.
	/// </summary>
	/// <param name="tokenHash">
	///		The token hash, unique across the database.
	/// </param>
	/// <param name="userId">
	///		The identifier of the user the token is issued to.
	/// </param>
	/// <param name="clientId">
	///		The identifier of the client the token is issued for.
	/// </param>
	/// <param name="familyId">
	///		The token family identifier.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		The saved refresh token.
	/// </returns>
	public async Task<RefreshToken> SeedRefreshTokenAsync(
		string tokenHash,
		Guid userId,
		Guid clientId,
		Guid familyId,
		CancellationToken cancellationToken)
	{
		var refreshToken = CreateRefreshToken(
			tokenHash,
			userId,
			clientId,
			familyId);

		await using var context = CreateContext();
		context.RefreshTokens.Add(refreshToken);
		await context.SaveChangesAsync(cancellationToken);

		return refreshToken;
	}

	/// <summary>
	///		Saves an unused authorization code.
	/// </summary>
	/// <param name="userId">
	///		The identifier of the user the code is issued to.
	/// </param>
	/// <param name="clientId">
	///		The identifier of the client the code is issued for.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		The saved authorization code.
	/// </returns>
	public async Task<AuthorizationCode> SeedAuthorizationCodeAsync(
		Guid userId,
		Guid clientId,
		CancellationToken cancellationToken)
	{
		var authorizationCode = new AuthorizationCode(
			$"code-{Guid.NewGuid():N}",
			userId,
			clientId,
			"https://example.com/callback",
			"openid offline_access",
			new CodeChallenge(new string('A', 43)),
			CodeChallengeMethod.S256,
			DateTimeOffset.UtcNow.AddMinutes(5));

		await using var context = CreateContext();
		context.AuthorizationCodes.Add(authorizationCode);
		await context.SaveChangesAsync(cancellationToken);

		return authorizationCode;
	}

	/// <summary>
	///		Saves a new consent of the user to the client, through a fresh context. The user and
	///		the client must already exist.
	/// </summary>
	/// <param name="userId">
	///		The identifier of the user granting the consent.
	/// </param>
	/// <param name="clientId">
	///		The entity identifier of the client receiving the consent.
	/// </param>
	/// <param name="grantedScopes">
	///		The space-delimited scopes granted.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		The saved consent.
	/// </returns>
	public async Task<Consent> SeedConsentAsync(
		Guid userId,
		Guid clientId,
		string grantedScopes,
		CancellationToken cancellationToken)
	{
		var consent = new Consent(
			userId,
			clientId,
			grantedScopes);

		await using var context = CreateContext();
		context.Consents.Add(consent);
		await context.SaveChangesAsync(cancellationToken);

		return consent;
	}

	/// <summary>
	///		Creates a live refresh token without saving it.
	/// </summary>
	/// <param name="tokenHash">
	///		The token hash.
	/// </param>
	/// <param name="userId">
	///		The identifier of the user the token is issued to.
	/// </param>
	/// <param name="clientId">
	///		The identifier of the client the token is issued for.
	/// </param>
	/// <param name="familyId">
	///		The token family identifier.
	/// </param>
	/// <returns>
	///		The unsaved refresh token.
	/// </returns>
	public static RefreshToken CreateRefreshToken(
		string tokenHash,
		Guid userId,
		Guid clientId,
		Guid familyId) =>
		new(
			tokenHash,
			userId,
			clientId,
			DateTimeOffset.UtcNow.AddDays(30),
			"openid offline_access",
			familyId);

	/// <summary>
	///		Reads the revocation timestamp of every refresh token belonging to the user, through a
	///		fresh context that tracks nothing.
	/// </summary>
	/// <param name="userId">
	///		The identifier of the user whose tokens are read.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		The token hash, family and revocation timestamp of each of the user's tokens.
	/// </returns>
	public async Task<List<(string TokenHash, Guid FamilyId, DateTimeOffset? RevokedAt)>> ReadTokensOfUserAsync(
		Guid userId,
		CancellationToken cancellationToken)
	{
		await using var context = CreateContext();

		var tokens = await context.RefreshTokens
			.AsNoTracking()
			.Where(token =>
				token.UserId == userId)
			.Select(token =>
				new { token.TokenHash, token.FamilyId, token.RevokedAt })
			.ToListAsync(cancellationToken);

		return tokens
			.Select(token =>
				(token.TokenHash, token.FamilyId, token.RevokedAt))
			.ToList();
	}

	/// <summary>
	///		Reads the use and revocation timestamps of every authorization code belonging to the
	///		user, through a fresh context that tracks nothing.
	/// </summary>
	/// <param name="userId">
	///		The identifier of the user whose codes are read.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		The identifier, use timestamp and revocation timestamp of each of the user's codes.
	/// </returns>
	public async Task<List<(Guid Id, DateTimeOffset? UsedAt, DateTimeOffset? RevokedAt)>> ReadCodesOfUserAsync(
		Guid userId,
		CancellationToken cancellationToken)
	{
		await using var context = CreateContext();

		var codes = await context.AuthorizationCodes
			.AsNoTracking()
			.Where(authCode =>
				authCode.UserId == userId)
			.Select(authCode =>
				new { authCode.Id, authCode.UsedAt, authCode.RevokedAt })
			.ToListAsync(cancellationToken);

		return codes
			.Select(authCode =>
				(authCode.Id, authCode.UsedAt, authCode.RevokedAt))
			.ToList();
	}

	/// <summary>
	///		Reads the stored password hash of the user, through a fresh context that tracks
	///		nothing.
	/// </summary>
	/// <param name="userId">
	///		The identifier of the user whose password hash is read.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		The stored password hash value.
	/// </returns>
	public async Task<string> ReadPasswordHashAsync(
		Guid userId,
		CancellationToken cancellationToken)
	{
		await using var context = CreateContext();

		var user = await context.Users
			.AsNoTracking()
			.FirstAsync(
				storedUser =>
					storedUser.Id == userId,
				cancellationToken);

		return user.HashedPassword.Value;
	}

	/// <inheritdoc />
	public async ValueTask DisposeAsync()
	{
		if (_connection is not null)
		{
			await _connection.DisposeAsync();
		}
	}
}
