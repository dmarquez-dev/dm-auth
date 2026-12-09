namespace DMAuth.Tests.Integration.Common;

/// <summary>
///		A <see cref="StartupFailureTestFactory"/> that forces the interleaving which loses the
///		start-failure race: it starts the deferred host only after the entry point's failed
///		<c>app.Run()</c> has disposed the host's service provider. Use it only for a host whose
///		startup validation fails; otherwise the wait times out.
/// </summary>
public sealed class StartupFailureDisposalFirstTestFactory
	: StartupFailureTestFactory
{
	/// <summary>
	///		Waits, bounded by <see cref="StartupFailureRecorder.Timeout"/>, until the host's service
	///		provider has been disposed.
	/// </summary>
	/// <param name="recorder">
	///		The recorder of the host being started.
	/// </param>
	protected override void BeforeHostStart(StartupFailureRecorder recorder)
	{
		recorder.WaitForDisposal();
	}
}
