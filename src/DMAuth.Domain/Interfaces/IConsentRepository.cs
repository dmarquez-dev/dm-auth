using DMAuth.Domain.Entities.Consent;

namespace DMAuth.Domain.Interfaces;

/// <summary>
///		Provides access to user consent record persistence.
/// </summary>
public interface IConsentRepository
	: IRepository<Consent>
{
	/// <summary>
	///		Returns the consent record for the given user and client pair, or null if no consent exists.
	/// </summary>
	public Task<Consent?> FindByUserAndClientAsync(
		Guid userId,
		Guid clientId,
		CancellationToken cancellationToken);

	/// <summary>
	///		Returns every consent whose UserId is the given user's, in no specified order; an empty
	///		list when there are none, never null.
	///		The list is deliberately unordered: SQLite, the relational provider of the persistence
	///		tests, cannot translate an ORDER BY on a DateTimeOffset column such as GrantedAt, so
	///		the caller orders what it shows.
	///		The returned entities are not tracked and are read-only: a caller must not modify or
	///		remove them. To delete a consent, load it tracked with FindByIdAsync instead.
	/// </summary>
	/// <param name="userId">
	///		The identifier of the user whose consents are returned.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		The user's consents, untracked and in no specified order.
	/// </returns>
	public Task<List<Consent>> FindByUserIdAsync(
		Guid userId,
		CancellationToken cancellationToken);
}
