// frozen: 20261216-1651-user-self-service, Gate 2
//
// Repository and test-seam operations T1 adds and T2, T3 and T4 call.
// Declarations only. Each member below is ADDED to the existing type named in its header;
// no existing member of these types changes its signature or behaviour.
//
// Source homes (consumers call these through the source tree, never a copy):
//   IRepository<T>                 src/DMAuth.Domain/Interfaces/IRepository.cs                 (T1)
//   Repository<T>                  src/DMAuth.Infrastructure/Persistence/Repositories/Repository.cs (T1)
//   IConsentRepository             src/DMAuth.Domain/Interfaces/IConsentRepository.cs          (T1)
//   IClientRepository              src/DMAuth.Domain/Interfaces/IClientRepository.cs           (T1)
//   IRefreshTokenRepository        src/DMAuth.Domain/Interfaces/IRefreshTokenRepository.cs     (T1)
//   IAuthorizationCodeRepository   src/DMAuth.Domain/Interfaces/IAuthorizationCodeRepository.cs (T1)
//   PersistenceTestDatabase        tests/DMAuth.Tests.Integration/Persistence/PersistenceTestDatabase.cs (T1)
//
// Provider vocabulary: "relational" means SQL Server in production and SQLite in the
// persistence tests; "in-memory" means the EF Core in-memory provider that
// IntegrationTestFactory uses (IntegrationTestFactory.cs:86-87).

using DMAuth.Domain.Entities;
using DMAuth.Domain.Entities.Client;
using DMAuth.Domain.Entities.Consent;
using DMAuth.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace DMAuth.Domain.Interfaces
{
public partial interface IRepository<T>
	where T : Entity
{
	/// Marks the entity for deletion on the next unit-of-work commit; reads and writes nothing
	/// itself. Never throws for an entity that is untracked (it is attached and marked deleted).
	/// On a relational provider the commit deletes the row and the database applies the
	/// configured delete behaviours: Cascade removes Consent, AuthorizationCode and RefreshToken
	/// rows referencing a removed User or Client; Restrict makes the commit throw
	/// DbUpdateException when a removed User still owns a Client that the same commit does not
	/// also remove. Removal of untracked dependents is guaranteed only on a relational provider.
	/// A commit that throws commits nothing (one transaction, DmAuthDbContext.CommitInTransactionAsync).
	public void Remove(T entity);
}

public partial interface IConsentRepository
{
	/// Returns every consent whose UserId is userId, in no specified order; an empty list when
	/// there are none; never null. Deliberately unordered: SQLite, the relational provider of the
	/// persistence tests, cannot translate an ORDER BY on a DateTimeOffset column such as
	/// GrantedAt (Microsoft Learn, "SQLite EF Core Database Provider Limitations", Query
	/// limitations); listConsents is unordered too and the SPA orders what it shows.
	/// The returned entities are NOT tracked (read-only): a caller must not modify or Remove them.
	/// To delete a consent, load it with FindByIdAsync (tracked) instead.
	public Task<List<Consent>> FindByUserIdAsync(
		Guid userId,
		CancellationToken cancellationToken);
}

public partial interface IClientRepository
{
	/// Returns the clients whose Id is in ids, at most one per distinct id, in no specified
	/// order; ids with no client are skipped silently; an empty ids collection returns an empty
	/// list without querying. Whatever their IsActive. Never null.
	/// The returned entities are NOT tracked (read-only).
	public Task<List<Client>> FindByIdsAsync(
		IReadOnlyCollection<Guid> ids,
		CancellationToken cancellationToken);
}

public partial interface IRefreshTokenRepository
{
	/// Stages, exactly as RevokeByUserAsync does (IRefreshTokenRepository.cs:36-51 at 4902a3a),
	/// the revocation of every non-revoked token whose UserId is userId AND whose ClientId is
	/// clientId. Nothing is read or written by this call; the next unit-of-work save applies it
	/// (set-based in that save's transaction on a relational provider, after staged code
	/// revocations; as tracked Revoke() changes on in-memory). No concurrency check, never a
	/// concurrency conflict. A save that throws, or a TrySaveChangesAsync returning false,
	/// discards it. Tokens of the same user for other clients, and of other users for this
	/// client, are not selected.
	/// Throws OperationCanceledException when cancellationToken is already cancelled.
	public Task RevokeByUserAndClientAsync(
		Guid userId,
		Guid clientId,
		CancellationToken cancellationToken);
}

public partial interface IAuthorizationCodeRepository
{
	/// Stages, exactly as RevokeUnusedByUserAsync does (IAuthorizationCodeRepository.cs:18-45 at
	/// 4902a3a), the revocation of every code whose UserId is userId AND whose ClientId is
	/// clientId AND whose UsedAt and RevokedAt are null at save time. Same staging, ordering,
	/// discard and cancellation rules as that method, including its rule that it must not be
	/// staged beside a tracked, modified, unused code it selects. Codes of the same user for
	/// other clients, and of other users for this client, are not selected.
	public Task RevokeUnusedByUserAndClientAsync(
		Guid userId,
		Guid clientId,
		CancellationToken cancellationToken);
}

}

// ---- Test seam (consumer: T4's persistence tests) -------------------------------------------

namespace DMAuth.Tests.Integration.Persistence
{
public sealed partial class PersistenceTestDatabase
{
	/// Replaces the parameterless CreateContext() (PersistenceTestDatabase.cs:66 at 4902a3a);
	/// every existing call CreateContext() still compiles and behaves as before.
	/// Creates a new context over this database (SQLite or in-memory, as created) with the given
	/// interceptors added to its options in the order given; with none, exactly the base context.
	public DmAuthDbContext CreateContext(params IInterceptor[] interceptors);

	/// Saves a new consent of userId to clientId with the given space-delimited scopes through a
	/// fresh context, and returns it. The user and the client must already exist.
	public Task<Consent> SeedConsentAsync(
		Guid userId,
		Guid clientId,
		string grantedScopes,
		CancellationToken cancellationToken);
}
}
