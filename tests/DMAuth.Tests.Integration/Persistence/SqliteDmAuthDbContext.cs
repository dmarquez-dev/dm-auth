using DMAuth.Domain.Entities.AuthorizationCode;
using DMAuth.Domain.Entities.Client;
using DMAuth.Domain.Entities.Consent;
using DMAuth.Domain.Entities.RefreshToken;
using DMAuth.Domain.Entities.User;
using DMAuth.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DMAuth.Tests.Integration.Persistence;

/// <summary>
///		A <see cref="DmAuthDbContext"/> whose model SQLite can create.
///		It overrides only the two <c>nvarchar(max)</c> column types of the client and the five
///		<c>NEWSEQUENTIALID()</c> key defaults, which are SQL Server syntax; every other mapping,
///		including the concurrency tokens and the unique index on the token hash, is the production one.
/// </summary>
/// <param name="options">
///		The options that configure the SQLite connection and execution strategy.
/// </param>
public sealed class SqliteDmAuthDbContext(
	DbContextOptions<DmAuthDbContext> options)
		: DmAuthDbContext(options)
{
	/// <inheritdoc />
	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		base.OnModelCreating(modelBuilder);

		modelBuilder.Entity<Client>()
			.Property<List<string>>("_redirectUris")
			.HasColumnType("TEXT");

		modelBuilder.Entity<Client>()
			.Property<List<string>>("_allowedScopes")
			.HasColumnType("TEXT");

		modelBuilder.Entity<User>()
			.Property(user =>
				user.Id)
			.HasDefaultValueSql(null);

		modelBuilder.Entity<Client>()
			.Property(client =>
				client.Id)
			.HasDefaultValueSql(null);

		modelBuilder.Entity<Consent>()
			.Property(consent =>
				consent.Id)
			.HasDefaultValueSql(null);

		modelBuilder.Entity<RefreshToken>()
			.Property(token =>
				token.Id)
			.HasDefaultValueSql(null);

		modelBuilder.Entity<AuthorizationCode>()
			.Property(authCode =>
				authCode.Id)
			.HasDefaultValueSql(null);
	}
}
