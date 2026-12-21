namespace DMAuth.Tests.Integration.AspNetCore.Common;

/// <summary>
///		Records every request the client-app host sends to DM Auth through the package's named
///		client, and lets a test answer or fail a request in DM Auth's place.
/// </summary>
public sealed class DmAuthBackchannel
{
	private readonly Lock _lock = new();
	private readonly List<BackchannelRequest> _requests = [];
	private Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage?>>? _intercept;

	/// <summary>
	///		Gets a snapshot of the requests recorded so far, in the order they were sent.
	/// </summary>
	public IReadOnlyList<BackchannelRequest> Requests
	{
		get
		{
			lock (_lock)
			{
				return [.. _requests];
			}
		}
	}

	/// <summary>
	///		Sets the function that sees every later request before DM Auth does. It returns the
	///		response to answer with in DM Auth's place, returns <see langword="null"/> to let DM Auth
	///		answer, or throws to fail the request.
	/// </summary>
	/// <param name="intercept">
	///		The function, or <see langword="null"/> to stop intercepting.
	/// </param>
	public void Intercept(Func<HttpRequestMessage, HttpResponseMessage?>? intercept)
	{
		lock (_lock)
		{
			_intercept = intercept is null
				? null
				: (request, _) =>
					Task.FromResult(intercept(request));
		}
	}

	/// <summary>
	///		Replaces the interceptor with one that holds the next token request until the test
	///		releases or fails it.
	/// </summary>
	/// <returns>
	///		The held request.
	/// </returns>
	public HeldTokenRequest HoldNextTokenRequest()
	{
		var held = new HeldTokenRequest();

		lock (_lock)
		{
			_intercept = held.InterceptAsync;
		}

		return held;
	}

	/// <summary>
	///		Records a request and returns the interceptor in force when it was sent.
	/// </summary>
	/// <param name="request">
	///		The recorded request.
	/// </param>
	/// <returns>
	///		The interceptor, or <see langword="null"/> when none is set.
	/// </returns>
	internal Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage?>>? Record(BackchannelRequest request)
	{
		lock (_lock)
		{
			_requests.Add(request);
			return _intercept;
		}
	}
}
