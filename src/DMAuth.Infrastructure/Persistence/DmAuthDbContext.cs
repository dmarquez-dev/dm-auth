using System.Linq.Expressions;
using DMAuth.Application.Common.Interfaces;
using DMAuth.Domain.Entities.AuthorizationCode;
using DMAuth.Domain.Entities.Client;
using DMAuth.Domain.Entities.Consent;
using DMAuth.Domain.Entities.RefreshToken;
using DMAuth.Domain.Entities.User;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace DMAuth.Infrastructure.Persistence;

/// <summary>
///		EF Core database context for the DM Auth authorization server.
/// </summary>
/// <param name="options">
///		The database context options configured via dependency injection.
/// </param>
public class DmAuthDbContext(
	DbContextOptions<DmAuthDbContext> options)
		: DbContext(options), IUnitOfWork, IDataProtectionKeyContext
{
	/// <summary>
	///		Data Protection keys for session cookie encryption persistence.
	/// </summary>
	public DbSet<DataProtectionKey> DataProtectionKeys =>
		Set<DataProtectionKey>();

	/// <summary>
	///	User accounts.
	/// </summary>
	public DbSet<User> Users =>
		Set<User>();

	/// <summary>
	///	OAuth 2.0 client registrations.
	/// </summary>
	public DbSet<Client> Clients =>
		Set<Client>();

	/// <summary>
	///	Refresh tokens for token rotation and revocation.
	/// </summary>
	public DbSet<RefreshToken> RefreshTokens =>
		Set<RefreshToken>();

	/// <summary>
	///	Short-lived authorization codes for the authorization code flow.
	/// </summary>
	public DbSet<AuthorizationCode> AuthorizationCodes =>
		Set<AuthorizationCode>();

	/// <summary>
	///	User consent grants for client applications.
	/// </summary>
	public DbSet<Consent> Consents =>
		Set<Consent>();

	/// <summary>
	///		The refresh token revocations staged since the last save, applied by the next save
	///		after its authorization code revocations; a save discards them whether it succeeds
	///		or fails. Each holds the filter selecting the live tokens to revoke, and the
	///		set-based update that revokes them on a relational provider.
	/// </summary>
	private readonly List<(Expression<Func<RefreshToken, bool>> LiveTokens, Func<CancellationToken, Task> BulkRevokeAsync)> _stagedRefreshTokenRevocations = [];

	/// <summary>
	///		The authorization code revocations staged since the last save, applied by the next
	///		save before its refresh token revocations; a save discards them whether it succeeds
	///		or fails. Each holds the filter selecting the unused codes to revoke, and the
	///		set-based update that revokes them on a relational provider.
	/// </summary>
	private readonly List<(Expression<Func<AuthorizationCode, bool>> UnusedCodes, Func<CancellationToken, Task> BulkRevokeAsync)> _stagedAuthorizationCodeRevocations = [];

	/// <inheritdoc />
	Task IUnitOfWork.SaveChangesAsync(CancellationToken cancellationToken) =>
		CommitAsync(cancellationToken);

	/// <inheritdoc />
	async Task<bool> IUnitOfWork.TrySaveChangesAsync(CancellationToken cancellationToken)
	{
		try
		{
			await CommitAsync(cancellationToken);

			return true;
		}
		catch (DbUpdateConcurrencyException)
		{
			// A lost single-use race is an expected outcome the caller handles through the return
			// value. Discard everything this unit of work held, so the caller can stage new work.
			ChangeTracker.Clear();
			_stagedAuthorizationCodeRevocations.Clear();
			_stagedRefreshTokenRevocations.Clear();

			return false;
		}
	}

	/// <summary>
	///		Stages a refresh token revocation that the next save of this unit of work applies
	///		before its tracked changes. A SaveChangesAsync that throws, or a TrySaveChangesAsync
	///		that returns false, discards it.
	/// </summary>
	/// <param name="liveTokens">
	///		The filter selecting the non-revoked tokens to revoke; on a non-relational provider
	///		the save loads the tokens it selects and revokes each as a tracked change.
	/// </param>
	/// <param name="bulkRevokeAsync">
	///		The set-based update that revokes the selected tokens on a relational provider; the
	///		save runs it inside its transaction and passes it the save's cancellation token.
	/// </param>
	internal void StageRefreshTokenRevocation(
		Expression<Func<RefreshToken, bool>> liveTokens,
		Func<CancellationToken, Task> bulkRevokeAsync) =>
		_stagedRefreshTokenRevocations.Add((liveTokens, bulkRevokeAsync));

	/// <summary>
	///		Stages an authorization code revocation that the next save of this unit of work
	///		applies before its staged refresh token revocations and before its tracked changes.
	///		A SaveChangesAsync that throws, or a TrySaveChangesAsync that returns false, discards
	///		it. A caller must not stage it in a unit of work that also holds a tracked, modified
	///		authorization code the filter selects: on a relational provider the set-based update
	///		runs first, and the tracked update's concurrency check would then fail on the save's
	///		own write.
	/// </summary>
	/// <param name="unusedCodes">
	///		The filter selecting the unused, non-revoked codes to revoke; on a non-relational
	///		provider the save loads the codes it selects and revokes each as a tracked change.
	/// </param>
	/// <param name="bulkRevokeAsync">
	///		The set-based update that revokes the selected codes on a relational provider; the
	///		save runs it inside its transaction and passes it the save's cancellation token.
	/// </param>
	internal void StageAuthorizationCodeRevocation(
		Expression<Func<AuthorizationCode, bool>> unusedCodes,
		Func<CancellationToken, Task> bulkRevokeAsync) =>
		_stagedAuthorizationCodeRevocations.Add((unusedCodes, bulkRevokeAsync));

	/// <summary>
	///		Applies the staged revocations and then the tracked changes, in one transaction run
	///		through the execution strategy on a relational provider. Whether the commit succeeds
	///		or throws, it ends with no staged revocation left: a failed commit discards them all
	///		once the execution strategy has given up, leaves the change tracker as it is, and
	///		rethrows the original exception. On a non-relational provider the revocations the
	///		failed commit already applied as tracked changes therefore stay tracked.
	/// </summary>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	private async Task CommitAsync(CancellationToken cancellationToken)
	{
		try
		{
			if (!Database.IsRelational())
			{
				await CommitWithoutTransactionAsync(cancellationToken);

				return;
			}

			var executionStrategy = Database.CreateExecutionStrategy();

			// The discard sits outside the delegate the strategy runs, so a retry still applies
			// the staged revocations.
			await executionStrategy.ExecuteAsync(
				CommitInTransactionAsync,
				cancellationToken);

			ChangeTracker.AcceptAllChanges();
			_stagedAuthorizationCodeRevocations.Clear();
			_stagedRefreshTokenRevocations.Clear();
		}
		catch
		{
			_stagedAuthorizationCodeRevocations.Clear();
			_stagedRefreshTokenRevocations.Clear();

			throw;
		}
	}

	/// <summary>
	///		Runs one attempt of a relational commit: opens a transaction, applies every staged
	///		set-based authorization code revocation, then every staged set-based refresh token
	///		revocation, saves the tracked changes without accepting them (so a retry resends
	///		them), and commits. A failure disposes the transaction uncommitted.
	/// </summary>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	private async Task CommitInTransactionAsync(CancellationToken cancellationToken)
	{
		await using var transaction = await Database.BeginTransactionAsync(cancellationToken);

		// Codes before tokens: an exchange that commits before the code update has its refresh
		// token revoked by the token update; one that commits after it fails its RevokedAt check.
		foreach (var codeRevocation in _stagedAuthorizationCodeRevocations)
		{
			await codeRevocation.BulkRevokeAsync(cancellationToken);
		}

		foreach (var revocation in _stagedRefreshTokenRevocations)
		{
			await revocation.BulkRevokeAsync(cancellationToken);
		}

		await base.SaveChangesAsync(
			acceptAllChangesOnSuccess: false,
			cancellationToken);

		await transaction.CommitAsync(cancellationToken);
	}

	/// <summary>
	///		Commits on a provider that supports neither transactions nor set-based updates (the
	///		EF Core in-memory provider): loads the authorization codes and then the tokens each
	///		staged revocation selects, revokes them as tracked changes, and saves.
	/// </summary>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	private async Task CommitWithoutTransactionAsync(CancellationToken cancellationToken)
	{
		foreach (var codeRevocation in _stagedAuthorizationCodeRevocations)
		{
			var unusedCodes = await AuthorizationCodes
				.Where(codeRevocation.UnusedCodes)
				.ToListAsync(cancellationToken);

			foreach (var authCode in unusedCodes)
			{
				// A code already tracked by this context may carry a pending revocation the
				// store does not have yet; it needs no second revocation.
				if (authCode.RevokedAt is null)
				{
					authCode.Revoke();
				}
			}
		}

		_stagedAuthorizationCodeRevocations.Clear();

		foreach (var revocation in _stagedRefreshTokenRevocations)
		{
			var liveTokens = await RefreshTokens
				.Where(revocation.LiveTokens)
				.ToListAsync(cancellationToken);

			foreach (var token in liveTokens)
			{
				// A token already tracked by this context may carry a pending revocation or
				// rotation the store does not have yet; it needs no second revocation.
				if (token.RevokedAt is null)
				{
					token.Revoke();
				}
			}
		}

		_stagedRefreshTokenRevocations.Clear();

		await base.SaveChangesAsync(cancellationToken);
	}

	/// <inheritdoc />
	protected override void OnModelCreating(ModelBuilder modelBuilder)
	{
		modelBuilder.ApplyConfigurationsFromAssembly(typeof(DmAuthDbContext).Assembly);
	}
}
