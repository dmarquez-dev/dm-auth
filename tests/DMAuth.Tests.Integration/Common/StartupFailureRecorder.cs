using System.Runtime.ExceptionServices;

namespace DMAuth.Tests.Integration.Common;

/// <summary>
///		Records, for one test host, the exception its startup validation threw and the disposal of
///		the host's service provider. The host's container creates the recorder through a factory
///		registration, so the container disposes it when the entry point's failed <c>app.Run()</c>
///		disposes the host.
/// </summary>
public sealed class StartupFailureRecorder
	: IDisposable
{
	private readonly TaskCompletionSource _disposed =
		new(TaskCreationOptions.RunContinuationsAsynchronously);

	private ExceptionDispatchInfo? _failure;

	/// <summary>
	///		The longest <see cref="WaitForDisposal"/> waits for the host's service provider to be disposed.
	/// </summary>
	public static TimeSpan Timeout { get; } = TimeSpan.FromSeconds(30);

	/// <summary>
	///		The exception the host's startup validation threw, or null when validation has not failed.
	/// </summary>
	public ExceptionDispatchInfo? Failure =>
		Volatile.Read(ref _failure);

	/// <summary>
	///		Records the exception the host's startup validation threw.
	/// </summary>
	/// <param name="exception">
	///		The exception thrown by startup validation.
	/// </param>
	public void RecordFailure(Exception exception) =>
		Volatile.Write(
			ref _failure,
			ExceptionDispatchInfo.Capture(exception));

	/// <summary>
	///		Blocks until the host's service provider has disposed this recorder.
	/// </summary>
	/// <exception cref="TimeoutException">
	///		Thrown when the service provider is not disposed within <see cref="Timeout"/>.
	/// </exception>
	public void WaitForDisposal()
	{
		if (!_disposed.Task.Wait(Timeout))
		{
			throw new TimeoutException(
				$"The host's service provider was not disposed within {Timeout}.");
		}
	}

	/// <summary>
	///		Signals that the host's service provider has been disposed.
	/// </summary>
	public void Dispose()
	{
		_disposed.TrySetResult();
	}
}
