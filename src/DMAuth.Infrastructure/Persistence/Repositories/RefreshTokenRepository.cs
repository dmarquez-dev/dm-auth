using System.Linq.Expressions;
using DMAuth.Domain.Entities.RefreshToken;
using DMAuth.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DMAuth.Infrastructure.Persistence.Repositories;

/// <summary>
///		EF Core implementation of <see cref="IRefreshTokenRepository"/>.
/// </summary>
public sealed class RefreshTokenRepository(DmAuthDbContext dbContext)
	: Repository<RefreshToken>(dbContext), IRefreshTokenRepository
{
	/// <inheritdoc />
	public async Task<RefreshToken?> FindByTokenHashAsync(
		string tokenHash,
		CancellationToken cancellationToken) =>
		await DbContext.RefreshTokens.FirstOrDefaultAsync(
			token => token.TokenHash == tokenHash,
			cancellationToken);

	/// <inheritdoc />
	public Task RevokeByTokenFamilyAsync(
		Guid familyId,
		CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();

		Expression<Func<RefreshToken, bool>> liveTokensOfFamily = token =>
			token.FamilyId == familyId
			&& token.RevokedAt == null;

		DbContext.StageRefreshTokenRevocation(
			liveTokensOfFamily,
			async saveCancellationToken =>
			{
				DateTimeOffset? revokedAt = DateTimeOffset.UtcNow;

				await DbContext.RefreshTokens
					.Where(liveTokensOfFamily)
					.ExecuteUpdateAsync(
						setters =>
							setters.SetProperty(
								token =>
									token.RevokedAt,
								revokedAt),
						saveCancellationToken);
			});

		return Task.CompletedTask;
	}

	/// <inheritdoc />
	public Task RevokeByUserAsync(
		Guid userId,
		CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();

		Expression<Func<RefreshToken, bool>> liveTokensOfUser = token =>
			token.UserId == userId
			&& token.RevokedAt == null;

		DbContext.StageRefreshTokenRevocation(
			liveTokensOfUser,
			async saveCancellationToken =>
			{
				DateTimeOffset? revokedAt = DateTimeOffset.UtcNow;

				await DbContext.RefreshTokens
					.Where(liveTokensOfUser)
					.ExecuteUpdateAsync(
						setters =>
							setters.SetProperty(
								token =>
									token.RevokedAt,
								revokedAt),
						saveCancellationToken);
			});

		return Task.CompletedTask;
	}

	/// <inheritdoc />
	public Task RevokeByUserAndClientAsync(
		Guid userId,
		Guid clientId,
		CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();

		Expression<Func<RefreshToken, bool>> liveTokensOfUserForClient = token =>
			token.UserId == userId
			&& token.ClientId == clientId
			&& token.RevokedAt == null;

		DbContext.StageRefreshTokenRevocation(
			liveTokensOfUserForClient,
			async saveCancellationToken =>
			{
				DateTimeOffset? revokedAt = DateTimeOffset.UtcNow;

				await DbContext.RefreshTokens
					.Where(liveTokensOfUserForClient)
					.ExecuteUpdateAsync(
						setters =>
							setters.SetProperty(
								token =>
									token.RevokedAt,
								revokedAt),
						saveCancellationToken);
			});

		return Task.CompletedTask;
	}
}
