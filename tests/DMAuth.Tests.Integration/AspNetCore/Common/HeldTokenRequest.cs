namespace DMAuth.Tests.Integration.AspNetCore.Common;

/// <summary>
///		One token request the backchannel holds until the test releases or fails it. Only the first
///		request to DM Auth's token endpoint is held; every other request passes to DM Auth at once.
/// </summary>
public sealed class HeldTokenRequest
{
	private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

	private readonly TaskCompletionSource _received = new(TaskCreationOptions.RunContinuationsAsynchronously);
	private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
	private int _requests;

	/// <summary>
	///		Waits, with a timeout, until the backchannel holds the token request.
	/// </summary>
	/// <param name="cancellationToken">
	///		A token to cancel the wait.
	/// </param>
	/// <returns>
	///		A task that completes when the request is held.
	/// </returns>
	public Task WaitUntilHeldAsync(CancellationToken cancellationToken) =>
		_received.Task.WaitAsync(
			_timeout,
			cancellationToken);

	/// <summary>
	///		Lets the held request go on to DM Auth.
	/// </summary>
	public void Release() =>
		_released.TrySetResult();

	/// <summary>
	///		Fails the held request, which never reaches DM Auth.
	/// </summary>
	/// <param name="exception">
	///		The exception the request throws.
	/// </param>
	public void Fail(Exception exception) =>
		_released.TrySetException(exception);

	/// <summary>
	///		Holds the first token request until the test releases or fails it, or until the request's
	///		own token is cancelled, as a request on a network would be.
	/// </summary>
	/// <param name="request">
	///		The request the package sent.
	/// </param>
	/// <param name="cancellationToken">
	///		The request's own token.
	/// </param>
	/// <returns>
	///		<see langword="null"/>, so that DM Auth answers the request.
	/// </returns>
	internal async Task<HttpResponseMessage?> InterceptAsync(
		HttpRequestMessage request,
		CancellationToken cancellationToken)
	{
		if (request.RequestUri!.AbsolutePath == DmAuthBackchannelExtensions.TokenPath
			&& Interlocked.Increment(ref _requests) == 1)
		{
			_received.TrySetResult();
			await _released.Task.WaitAsync(cancellationToken);
		}

		return null;
	}
}
