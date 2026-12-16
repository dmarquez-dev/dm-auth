using DMAuth.Domain.Entities.AuthorizationCode;
using DMAuth.Domain.Interfaces;
using Microsoft.AspNetCore.Http;

namespace DMAuth.Tests.Integration.Common;

/// <summary>
///		Wraps the real <see cref="IAuthorizationCodeRepository"/>, delegating every call, and holds
///		a racing request at the <see cref="RaceGate"/> after it has read its authorization code.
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
public sealed class RaceGateAuthorizationCodeRepository(
	IAuthorizationCodeRepository inner,
	RaceGate raceGate,
	IHttpContextAccessor httpContextAccessor)
		: IAuthorizationCodeRepository
{
	/// <inheritdoc />
	public async Task<AuthorizationCode?> FindByCodeHashAsync(
		string codeHash,
		CancellationToken cancellationToken)
	{
		var authorizationCode = await inner.FindByCodeHashAsync(codeHash, cancellationToken);

		await raceGate.HoldAsync(httpContextAccessor.HttpContext, cancellationToken);

		return authorizationCode;
	}

	/// <inheritdoc />
	/// <remarks>
	///		Delegates without holding at the race gate: staging reads nothing, so there is no
	///		read for a racing request to be held after.
	/// </remarks>
	public Task RevokeUnusedByUserAsync(
		Guid userId,
		CancellationToken cancellationToken) =>
		inner.RevokeUnusedByUserAsync(userId, cancellationToken);

	/// <inheritdoc />
	public Task<AuthorizationCode?> FindByIdAsync(
		Guid id,
		CancellationToken cancellationToken) =>
		inner.FindByIdAsync(id, cancellationToken);

	/// <inheritdoc />
	public void Add(AuthorizationCode entity) =>
		inner.Add(entity);

	/// <inheritdoc />
	public void Update(AuthorizationCode entity) =>
		inner.Update(entity);

	/// <inheritdoc />
	/// <remarks>
	///		Delegates without holding at the race gate: staging reads nothing, so there is no
	///		read for a racing request to be held after.
	/// </remarks>
	public Task RevokeUnusedByUserAndClientAsync(
		Guid userId,
		Guid clientId,
		CancellationToken cancellationToken) =>
		inner.RevokeUnusedByUserAndClientAsync(userId, clientId, cancellationToken);

	/// <inheritdoc />
	public void Remove(AuthorizationCode entity) =>
		inner.Remove(entity);
}
