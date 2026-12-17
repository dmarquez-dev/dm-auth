using DMAuth.Domain.Entities;

namespace DMAuth.Domain.Interfaces;

/// <summary>
///		Defines common persistence operations shared by all aggregate root repositories.
/// </summary>
/// <typeparam name="T">
///		The aggregate root entity type.
/// </typeparam>
public interface IRepository<T>
	where T : Entity
{
	/// <summary>
	///		Returns the entity with the given identifier, or null if not found.
	/// </summary>
	public Task<T?> FindByIdAsync(
		Guid id,
		CancellationToken cancellationToken);

	/// <summary>
	///		Queues a new entity for insertion on the next unit of work commit.
	/// </summary>
	public void Add(T entity);

	/// <summary>
	///		Marks an existing entity as modified on the next unit of work commit.
	/// </summary>
	public void Update(T entity);

	/// <summary>
	///		Marks the entity for deletion on the next unit of work commit; this call reads and
	///		writes nothing itself. It never throws for an untracked entity, which is attached and
	///		marked deleted.
	///		On a relational provider the commit deletes the row and the database applies the
	///		configured delete behaviours: Cascade removes the Consent, AuthorizationCode and
	///		RefreshToken rows referencing a removed User or Client, and Restrict makes the commit
	///		throw DbUpdateException when a removed User still owns a Client that the same commit
	///		does not also remove. Removal of untracked dependents is guaranteed only on a
	///		relational provider.
	///		A commit that throws commits nothing, because it runs in one transaction.
	/// </summary>
	/// <param name="entity">
	///		The entity to delete.
	/// </param>
	public void Remove(T entity);
}
