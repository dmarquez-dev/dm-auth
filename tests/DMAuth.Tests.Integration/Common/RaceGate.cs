using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http;

namespace DMAuth.Tests.Integration.Common;

/// <summary>
///		Forces an interleaving of concurrent HTTP requests in a test host.
///		A request that carries the <see cref="ParticipantHeaderName"/> header is held at the
///		hold point of the repository wrappers that <see cref="RaceGateHost"/> installs, until the
///		test releases that participant by name. A request without the header passes through.
///		Every wait is bounded by <see cref="Timeout"/>; nothing sleeps or polls.
/// </summary>
public sealed class RaceGate
{
	/// <summary>
	///		The request header naming the participant a request plays in the race.
	/// </summary>
	public const string ParticipantHeaderName = "X-Race-Participant";

	private readonly ConcurrentDictionary<string, (TaskCompletionSource Arrived, TaskCompletionSource Released)> _holds =
		new(StringComparer.Ordinal);

	/// <summary>
	///		The longest any wait on the gate lasts, on the test side and on the server side.
	/// </summary>
	public static TimeSpan Timeout { get; } = TimeSpan.FromSeconds(30);

	/// <summary>
	///		Creates a request that takes part in the race as the named participant.
	/// </summary>
	/// <param name="method">
	///		The HTTP method of the request.
	/// </param>
	/// <param name="requestUri">
	///		The relative URI of the request.
	/// </param>
	/// <param name="content">
	///		The body of the request.
	/// </param>
	/// <param name="participant">
	///		The name the test uses to wait for and release the request.
	/// </param>
	/// <returns>
	///		The request, carrying the participant header.
	/// </returns>
	public static HttpRequestMessage CreateRequest(
		HttpMethod method,
		string requestUri,
		HttpContent content,
		string participant)
	{
		var request = new HttpRequestMessage(method, requestUri)
		{
			Content = content,
		};
		request.Headers.Add(ParticipantHeaderName, participant);

		return request;
	}

	/// <summary>
	///		Holds the current request at the hold point when it names a participant, until the test
	///		releases that participant. The first pass of a participant is held; a later pass of the
	///		same participant finds it released and continues.
	/// </summary>
	/// <param name="httpContext">
	///		The context of the request reaching the hold point, or null outside a request.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the wait.
	/// </param>
	/// <returns>
	///		A task that completes when the request may continue.
	/// </returns>
	public async Task HoldAsync(
		HttpContext? httpContext,
		CancellationToken cancellationToken)
	{
		var participant = httpContext?.Request.Headers[ParticipantHeaderName].ToString();

		if (string.IsNullOrEmpty(participant))
		{
			return;
		}

		var hold = GetHold(participant);
		hold.Arrived.TrySetResult();

		await hold.Released.Task.WaitAsync(Timeout, cancellationToken);
	}

	/// <summary>
	///		Waits until the named participant reaches the hold point.
	/// </summary>
	/// <param name="participant">
	///		The participant to wait for.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the wait.
	/// </param>
	/// <returns>
	///		A task that completes when the participant is held, or faults with a
	///		<see cref="TimeoutException"/> after <see cref="Timeout"/>.
	/// </returns>
	public Task WaitForArrivalAsync(
		string participant,
		CancellationToken cancellationToken) =>
		GetHold(participant).Arrived.Task.WaitAsync(Timeout, cancellationToken);

	/// <summary>
	///		Releases the named participant and waits for its response.
	/// </summary>
	/// <param name="participant">
	///		The participant to release.
	/// </param>
	/// <param name="pendingResponse">
	///		The in-flight request of that participant.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the wait.
	/// </param>
	/// <returns>
	///		The participant's response, or a <see cref="TimeoutException"/> after <see cref="Timeout"/>.
	/// </returns>
	public Task<HttpResponseMessage> ReleaseAsync(
		string participant,
		Task<HttpResponseMessage> pendingResponse,
		CancellationToken cancellationToken)
	{
		GetHold(participant).Released.TrySetResult();

		return pendingResponse.WaitAsync(Timeout, cancellationToken);
	}

	private (TaskCompletionSource Arrived, TaskCompletionSource Released) GetHold(string participant) =>
		_holds.GetOrAdd(
			participant,
			newParticipant =>
				(new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously),
					new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously)));
}
