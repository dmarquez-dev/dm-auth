using DMAuth.Domain.Entities.AuthorizationCode;

namespace DMAuth.Domain.Interfaces;

/// <summary>
///		Provides access to OAuth 2.0 authorization code persistence.
/// </summary>
public interface IAuthorizationCodeRepository
	: IRepository<AuthorizationCode>
{
	/// <summary>
	///		Returns the authorization code with the given code hash, or null if not found.
	/// </summary>
	public Task<AuthorizationCode?> FindByCodeHashAsync(
		string codeHash,
		CancellationToken cancellationToken);

	/// <summary>
	///		Stages the revocation of every unused, non-revoked authorization code issued to the
	///		given user. Nothing is read or written by this call; the revocation is applied when
	///		the unit of work saves, to every code whose UserId matches and whose UsedAt and
	///		RevokedAt are null at that moment, so a code issued after this call and before the
	///		save is revoked too. On a relational provider it is one set-based update in the same
	///		transaction as the rest of that save, applied before any staged refresh token
	///		revocation and before the tracked changes. On a non-relational provider the save
	///		loads the selected codes and revokes each as a tracked change, which carries the
	///		RevokedAt concurrency check. A save that fails, or a TrySaveChangesAsync that
	///		returns false, discards the staged revocation.
	///		Do not stage it in a unit of work that also holds a tracked, modified authorization
	///		code of the same user that is still unused and unrevoked: the set-based update runs
	///		first, and the tracked update's concurrency check would then fail on the save's own
	///		write.
	/// </summary>
	/// <param name="userId">
	///		The identifier of the user whose unused authorization codes are revoked.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <exception cref="OperationCanceledException">
	///		Thrown when the cancellation token is already cancelled.
	/// </exception>
	public Task RevokeUnusedByUserAsync(
		Guid userId,
		CancellationToken cancellationToken);

	/// <summary>
	///		Stages, exactly as <see cref="RevokeUnusedByUserAsync"/> does, the revocation of every
	///		authorization code whose UserId is the given user's, whose ClientId is the given
	///		client's, and whose UsedAt and RevokedAt are null at save time. Codes of the same user
	///		for other clients, and of other users for this client, are not selected.
	///		Nothing is read or written by this call. It follows the same staging, ordering,
	///		discard and cancellation rules as <see cref="RevokeUnusedByUserAsync"/>: on a
	///		relational provider it is one set-based update in the save's transaction, applied
	///		before any staged refresh token revocation and before the tracked changes; on a
	///		non-relational provider the save revokes each selected code as a tracked change; a
	///		save that fails, or a TrySaveChangesAsync that returns false, discards it.
	///		Do not stage it in a unit of work that also holds a tracked, modified authorization
	///		code it selects that is still unused and unrevoked: the set-based update runs first,
	///		and the tracked update's concurrency check would then fail on the save's own write.
	/// </summary>
	/// <param name="userId">
	///		The identifier of the user whose unused authorization codes are revoked.
	/// </param>
	/// <param name="clientId">
	///		The entity identifier of the client whose unused authorization codes are revoked.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <exception cref="OperationCanceledException">
	///		Thrown when the cancellation token is already cancelled.
	/// </exception>
	public Task RevokeUnusedByUserAndClientAsync(
		Guid userId,
		Guid clientId,
		CancellationToken cancellationToken);
}
