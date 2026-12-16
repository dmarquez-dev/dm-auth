using System.Linq.Expressions;
using DMAuth.Domain.Entities.AuthorizationCode;
using DMAuth.Domain.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace DMAuth.Infrastructure.Persistence.Repositories;

/// <summary>
///		EF Core repository for OAuth 2.0 authorization code persistence.
/// </summary>
public sealed class AuthorizationCodeRepository(
	DmAuthDbContext dbContext)
		: Repository<AuthorizationCode>(dbContext), IAuthorizationCodeRepository
{
	/// <inheritdoc />
	public async Task<AuthorizationCode?> FindByCodeHashAsync(
		string codeHash,
		CancellationToken cancellationToken) =>
		await DbContext.AuthorizationCodes
			.FirstOrDefaultAsync(
				authCode =>
					authCode.CodeHash == codeHash,
				cancellationToken);

	/// <inheritdoc />
	public Task RevokeUnusedByUserAsync(
		Guid userId,
		CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();

		Expression<Func<AuthorizationCode, bool>> unusedCodesOfUser = authCode =>
			authCode.UserId == userId
			&& authCode.UsedAt == null
			&& authCode.RevokedAt == null;

		DbContext.StageAuthorizationCodeRevocation(
			unusedCodesOfUser,
			async saveCancellationToken =>
			{
				DateTimeOffset? revokedAt = DateTimeOffset.UtcNow;

				await DbContext.AuthorizationCodes
					.Where(unusedCodesOfUser)
					.ExecuteUpdateAsync(
						setters =>
							setters.SetProperty(
								authCode =>
									authCode.RevokedAt,
								revokedAt),
						saveCancellationToken);
			});

		return Task.CompletedTask;
	}

	/// <inheritdoc />
	public Task RevokeUnusedByUserAndClientAsync(
		Guid userId,
		Guid clientId,
		CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();

		Expression<Func<AuthorizationCode, bool>> unusedCodesOfUserForClient = authCode =>
			authCode.UserId == userId
			&& authCode.ClientId == clientId
			&& authCode.UsedAt == null
			&& authCode.RevokedAt == null;

		DbContext.StageAuthorizationCodeRevocation(
			unusedCodesOfUserForClient,
			async saveCancellationToken =>
			{
				DateTimeOffset? revokedAt = DateTimeOffset.UtcNow;

				await DbContext.AuthorizationCodes
					.Where(unusedCodesOfUserForClient)
					.ExecuteUpdateAsync(
						setters =>
							setters.SetProperty(
								authCode =>
									authCode.RevokedAt,
								revokedAt),
						saveCancellationToken);
			});

		return Task.CompletedTask;
	}
}
