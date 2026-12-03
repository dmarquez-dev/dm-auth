// frozen: 20261203-1803-token-single-use, Gate 2
// Source home (owned by T4, consumers import it): src/DMAuth.Application/Common/Interfaces/IUnitOfWork.cs
// Implemented by (T4): src/DMAuth.Infrastructure/Persistence/DmAuthDbContext.cs
// Consumers: T5 (ExchangeTokenHandler, RotateTokenHandler, RevokeTokenHandler); the existing
// ChangeUserPasswordHandler keeps calling SaveChangesAsync unchanged.
namespace DMAuth.Application.Common.Interfaces;

/// <summary>
///		Represents a unit of work that atomically commits all tracked changes to the store.
///		Revocations staged through <c>IRefreshTokenRepository</c> are applied by the same commit.
/// </summary>
public interface IUnitOfWork
{
	/// <summary>
	///		Commits all pending changes to the underlying store, applying every revocation staged
	///		through <c>IRefreshTokenRepository</c> first, all in one transaction on a relational
	///		provider, run through the provider's execution strategy.
	///		Throws on a concurrency conflict exactly as before; a caller that can lose a race on a
	///		single-use transition calls <see cref="TrySaveChangesAsync"/> instead.
	/// </summary>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	public Task SaveChangesAsync(CancellationToken cancellationToken);

	/// <summary>
	///		Commits all pending changes exactly as <see cref="SaveChangesAsync"/> does, and returns
	///		<see langword="false"/> instead of throwing when a concurrency token check failed,
	///		meaning another request changed a single-use row (an authorization code's UsedAt or a
	///		refresh token's RevokedAt) after this unit of work read it.
	///		On <see langword="false"/>, on a relational provider nothing this unit of work staged was
	///		committed, and in every case the unit of work has discarded all its pending changes and
	///		staged revocations, so the caller may stage new work and save again.
	///		Any failure other than a concurrency conflict propagates unchanged.
	/// </summary>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	/// <returns>
	///		<see langword="true"/> when every change was committed; <see langword="false"/> when a
	///		concurrency conflict prevented the commit.
	/// </returns>
	public Task<bool> TrySaveChangesAsync(CancellationToken cancellationToken);
}
