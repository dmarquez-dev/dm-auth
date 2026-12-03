using DMAuth.Domain.Entities.RefreshToken;

namespace DMAuth.Domain.Interfaces;

/// <summary>
///		Provides access to refresh token persistence.
/// </summary>
public interface IRefreshTokenRepository
	: IRepository<RefreshToken>
{
	/// <summary>
	///		Returns the refresh token with the given hash, or null if not found.
	/// </summary>
	public Task<RefreshToken?> FindByTokenHashAsync(
		string tokenHash,
		CancellationToken cancellationToken);

	/// <summary>
	///		Stages the revocation of every non-revoked token in the given family.
	///		Nothing is read or written by this call; the revocation is applied when the unit of
	///		work saves, as one set-based update of every row whose FamilyId matches and whose
	///		RevokedAt is null at that moment, so a token another request inserted into the family
	///		before the save is revoked too. The update performs no concurrency token check and
	///		never causes a concurrency conflict.
	/// </summary>
	/// <param name="familyId">
	///		The identifier of the token family to revoke.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	public Task RevokeByTokenFamilyAsync(
		Guid familyId,
		CancellationToken cancellationToken);

	/// <summary>
	///		Stages the revocation of every non-revoked token belonging to the given user.
	///		Nothing is read or written by this call; the revocation is applied when the unit of
	///		work saves, as one set-based update of every row whose UserId matches and whose
	///		RevokedAt is null at that moment, in the same transaction as the rest of that save.
	///		The update performs no concurrency token check and never causes a concurrency conflict.
	/// </summary>
	/// <param name="userId">
	///		The identifier of the user whose refresh tokens are revoked.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	public Task RevokeByUserAsync(
		Guid userId,
		CancellationToken cancellationToken);
}
