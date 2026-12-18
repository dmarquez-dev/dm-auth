namespace DMAuth.Tests.Integration.AspNetCore.Common;

/// <summary>
///		A clock that stands still at the instant it was created and moves only when a test
///		advances it.
/// </summary>
/// <param name="start">
///		The instant the clock reads until it is advanced.
/// </param>
public sealed class FrozenTimeProvider(
	DateTimeOffset start)
		: TimeProvider
{
	private readonly Lock _lock = new();
	private DateTimeOffset _utcNow = start;

	/// <summary>
	///		Returns the instant the clock currently reads.
	/// </summary>
	/// <returns>
	///		The current instant, in UTC.
	/// </returns>
	public override DateTimeOffset GetUtcNow()
	{
		lock (_lock)
		{
			return _utcNow;
		}
	}

	/// <summary>
	///		Moves the clock forward.
	/// </summary>
	/// <param name="delta">
	///		The amount to move it by; must not be negative.
	/// </param>
	public void Advance(TimeSpan delta)
	{
		ArgumentOutOfRangeException.ThrowIfLessThan(delta, TimeSpan.Zero);

		lock (_lock)
		{
			_utcNow += delta;
		}
	}
}
