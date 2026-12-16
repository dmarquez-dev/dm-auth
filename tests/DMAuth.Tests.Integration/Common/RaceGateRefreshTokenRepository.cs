using DMAuth.Domain.Entities.RefreshToken;
using DMAuth.Domain.Interfaces;
using Microsoft.AspNetCore.Http;

namespace DMAuth.Tests.Integration.Common;

/// <summary>
///		Wraps the real <see cref="IRefreshTokenRepository"/>, delegating every call, and holds a
///		racing request at the <see cref="RaceGate"/> after it has read its refresh token, or after
///		it has revoked (or staged the revocation of) a user's refresh tokens.
/// </summary>
/// <param name="inner">
///		The real repository every call is delegated to.
/// </param>
/// <param name="raceGate">
///		The gate that holds racing requests.
/// </param>
/// <param name="httpContextAccessor">
///		The accessor that names the request reaching the hold point.
/// </param>
public sealed class RaceGateRefreshTokenRepository(
	IRefreshTokenRepository inner,
	RaceGate raceGate,
	IHttpContextAccessor httpContextAccessor)
		: IRefreshTokenRepository
{
	/// <inheritdoc />
	public async Task<RefreshToken?> FindByTokenHashAsync(
		string tokenHash,
		CancellationToken cancellationToken)
	{
		var refreshToken = await inner.FindByTokenHashAsync(tokenHash, cancellationToken);

		await raceGate.HoldAsync(httpContextAccessor.HttpContext, cancellationToken);

		return refreshToken;
	}

	/// <inheritdoc />
	public Task RevokeByTokenFamilyAsync(
		Guid familyId,
		CancellationToken cancellationToken) =>
		inner.RevokeByTokenFamilyAsync(familyId, cancellationToken);

	/// <inheritdoc />
	public async Task RevokeByUserAsync(
		Guid userId,
		CancellationToken cancellationToken)
	{
		await inner.RevokeByUserAsync(userId, cancellationToken);

		await raceGate.HoldAsync(httpContextAccessor.HttpContext, cancellationToken);
	}

	/// <inheritdoc />
	public Task<RefreshToken?> FindByIdAsync(
		Guid id,
		CancellationToken cancellationToken) =>
		inner.FindByIdAsync(id, cancellationToken);

	/// <inheritdoc />
	public void Add(RefreshToken entity) =>
		inner.Add(entity);

	/// <inheritdoc />
	public void Update(RefreshToken entity) =>
		inner.Update(entity);

	/// <inheritdoc />
	/// <remarks>
	///		Delegates without holding at the race gate.
	/// </remarks>
	public Task RevokeByUserAndClientAsync(
		Guid userId,
		Guid clientId,
		CancellationToken cancellationToken) =>
		inner.RevokeByUserAndClientAsync(userId, clientId, cancellationToken);

	/// <inheritdoc />
	public void Remove(RefreshToken entity) =>
		inner.Remove(entity);
}
