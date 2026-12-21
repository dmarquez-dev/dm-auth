using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Logging;

namespace DMAuth.AspNetCore.Internal;

/// <summary>
///		Redeems each refresh token once, however many requests carry it: DM Auth treats a second
///		redemption as reuse and revokes the session's tokens.
///		Requests that arrive while the refresh runs wait for it and receive its outcome. New tokens
///		are reused for 30 seconds after the refresh completed, by requests that still carry the old
///		cookie; a refused, unavailable or failed refresh reaches only the requests already waiting.
///		The refresh belongs to no request, so an aborted request does not end it for the others.
///		Entries are held in process memory under a hash of the refresh token, never the token.
/// </summary>
/// <param name="tokenClient">
///		The client that redeems the refresh token at DM Auth.
/// </param>
/// <param name="timeProvider">
///		The app's clock, with which the reuse window is measured.
/// </param>
/// <param name="logger">
///		The logger that records a refresh that threw.
/// </param>
internal sealed class DmAuthSharedRefresh(
	DmAuthTokenClient tokenClient,
	TimeProvider timeProvider,
	ILogger<DmAuthSharedRefresh> logger)
		: IDisposable
{
	private static readonly TimeSpan _reuseWindow = TimeSpan.FromSeconds(30);

	private readonly Lock _lock = new();
	private readonly Dictionary<string, DmAuthHeldRefresh> _held = new(StringComparer.Ordinal);

	/// <summary>
	///		Gets the outcome of redeeming <paramref name="refreshToken"/>, starting the refresh only
	///		when none is running for that token and none completed within the reuse window.
	/// </summary>
	/// <param name="refreshToken">
	///		The refresh token saved in the session.
	/// </param>
	/// <param name="cancellationToken">
	///		The waiting request's own token, which ends its wait and not the refresh.
	/// </param>
	/// <returns>
	///		The outcome every request carrying that token shares.
	/// </returns>
	/// <exception cref="OperationCanceledException">
	///		Thrown when <paramref name="cancellationToken"/> is cancelled.
	/// </exception>
	public Task<DmAuthRefreshOutcome> RefreshAsync(
		string refreshToken,
		CancellationToken cancellationToken)
	{
		var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));
		DmAuthHeldRefresh? held;
		var starts = false;

		lock (_lock)
		{
			if (!_held.TryGetValue(key, out held)
				|| held.HasEnded(timeProvider.GetUtcNow()))
			{
				held?.Expiry?.Dispose();
				held = new DmAuthHeldRefresh();
				_held[key] = held;
				starts = true;
			}
		}

		if (starts)
		{
			// Not awaited: RunAsync does not throw, and every request, this one included, waits on
			// the entry's completion instead.
			_ = RunAsync(
				key,
				held,
				refreshToken);
		}

		return held.Completion.Task.WaitAsync(cancellationToken);
	}

	/// <summary>
	///		Stops the timers of the entries still held.
	/// </summary>
	public void Dispose()
	{
		lock (_lock)
		{
			foreach (var held in _held.Values)
			{
				held.Expiry?.Dispose();
			}

			_held.Clear();
		}
	}

	private async Task RunAsync(
		string key,
		DmAuthHeldRefresh held,
		string refreshToken)
	{
		DmAuthRefreshOutcome outcome;

		try
		{
			// No request's token is passed, because the refresh outlives the request that started
			// it. The named client's timeout bounds the call.
			outcome = await tokenClient.RefreshAsync(
				refreshToken,
				CancellationToken.None);
		}
		catch (Exception exception)
		{
			logger.LogError(
				exception,
				"The shared token refresh at DM Auth threw.");

			Drop(
				key,
				held);
			held.Completion.SetException(exception);

			// Read so the exception counts as observed when every waiting request was aborted.
			_ = held.Completion.Task.Exception;
			return;
		}

		// The entry is held or dropped before the outcome is delivered, so a request arriving after
		// a failure completed starts a new refresh.
		if (outcome.Status == DmAuthRefreshStatus.Refreshed)
		{
			HoldForReuse(
				key,
				held);
		}
		else
		{
			Drop(
				key,
				held);
		}

		held.Completion.SetResult(outcome);
	}

	private void HoldForReuse(
		string key,
		DmAuthHeldRefresh held)
	{
		// The timer would otherwise keep the starting request's execution context for the window.
		using var flow = ExecutionContext.SuppressFlow();

		lock (_lock)
		{
			held.ReusableUntil = timeProvider.GetUtcNow() + _reuseWindow;
			held.Expiry = timeProvider.CreateTimer(
				_ =>
					DropWhenEnded(
						key,
						held),
				state: null,
				_reuseWindow,
				Timeout.InfiniteTimeSpan);
		}
	}

	private void DropWhenEnded(
		string key,
		DmAuthHeldRefresh held)
	{
		lock (_lock)
		{
			// The timer and the clock are read separately, so a timer that fires while the clock is
			// still inside the window is set again for what remains of it.
			if (held.ReusableUntil - timeProvider.GetUtcNow() is { } remaining
				&& remaining > TimeSpan.Zero)
			{
				held.Expiry?.Change(
					TimeSpan.FromMilliseconds(Math.Ceiling(remaining.TotalMilliseconds)),
					Timeout.InfiniteTimeSpan);
				return;
			}

			Drop(
				key,
				held);
		}
	}

	// Removes this entry only: another refresh may already be held under the same key.
	private void Drop(
		string key,
		DmAuthHeldRefresh held)
	{
		lock (_lock)
		{
			held.Expiry?.Dispose();

			if (_held.TryGetValue(key, out var current)
				&& ReferenceEquals(current, held))
			{
				_held.Remove(key);
			}
		}
	}
}
