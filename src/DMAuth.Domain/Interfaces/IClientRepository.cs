using DMAuth.Domain.Entities.Client;

namespace DMAuth.Domain.Interfaces;

/// <summary>
///		Provides access to OAuth 2.0 client registration persistence.
/// </summary>
public interface IClientRepository
	: IRepository<Client>
{
	/// <summary>
	///		Returns the client with the given OAuth 2.0 client identifier, or null if not found.
	/// </summary>
	public Task<Client?> FindByClientIdAsync(
		string clientId,
		CancellationToken cancellationToken);

	/// <summary>
	///		Returns all clients registered by the given owner.
	/// </summary>
	public Task<List<Client>> FindByOwnerIdAsync(
		Guid ownerId,
		CancellationToken cancellationToken);

	/// <summary>
	///		Returns true if a client with the given OAuth 2.0 client identifier already exists.
	/// </summary>
	public Task<bool> ExistsByClientIdAsync(
		string clientId,
		CancellationToken cancellationToken);

	/// <summary>
	///		Returns the clients whose Id is in the given identifiers, at most one per distinct
	///		identifier, in no specified order, whatever their IsActive; never null.
	///		An identifier with no client is skipped silently, and an empty collection of
	///		identifiers returns an empty list without querying.
	///		The returned entities are not tracked and are read-only.
	/// </summary>
	/// <param name="ids">
	///		The entity identifiers of the clients to return.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		The clients found, untracked and in no specified order.
	/// </returns>
	public Task<List<Client>> FindByIdsAsync(
		IReadOnlyCollection<Guid> ids,
		CancellationToken cancellationToken);
}
