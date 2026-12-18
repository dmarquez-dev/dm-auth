using System.Net;

namespace DMAuth.Tests.Integration.AspNetCore.Common;

/// <summary>
///		The message handler behind <see cref="ClientAppHost.Browser"/>: it sends a request for the
///		client app's origin to the client-app host and a request for DM Auth's origin to the DM Auth
///		host, keeps one cookie container for both, follows no redirect, and records every exchange.
/// </summary>
/// <param name="clientAppHandler">
///		The in-memory handler of the client-app host.
/// </param>
/// <param name="dmAuthHandler">
///		The in-memory handler of the DM Auth host.
/// </param>
public sealed class BrowserHandler(
	HttpMessageHandler clientAppHandler,
	HttpMessageHandler dmAuthHandler)
		: HttpMessageHandler
{
	private readonly HttpMessageInvoker _clientApp = new(clientAppHandler);
	private readonly HttpMessageInvoker _dmAuth = new(dmAuthHandler);
	private readonly CookieContainer _cookies = new();
	private readonly Lock _lock = new();
	private readonly List<BrowserExchange> _exchanges = [];

	/// <summary>
	///		Gets a snapshot of the exchanges recorded so far, in the order they were sent.
	/// </summary>
	public IReadOnlyList<BrowserExchange> Exchanges
	{
		get
		{
			lock (_lock)
			{
				return [.. _exchanges];
			}
		}
	}

	/// <summary>
	///		Gets whether the cookie container holds a cookie of the given name for the given URI.
	/// </summary>
	/// <param name="uri">
	///		The URI the cookie would be sent to.
	/// </param>
	/// <param name="cookieName">
	///		The cookie's name.
	/// </param>
	/// <returns>
	///		<see langword="true"/> when such a cookie would be sent.
	/// </returns>
	public bool HasCookie(
		Uri uri,
		string cookieName) =>
		_cookies.GetCookies(uri)
			.Any(cookie =>
				cookie.Name == cookieName);

	/// <inheritdoc />
	protected override async Task<HttpResponseMessage> SendAsync(
		HttpRequestMessage request,
		CancellationToken cancellationToken)
	{
		var requestUri = request.RequestUri
			?? throw new InvalidOperationException("The test browser sends only absolute URIs.");

		var invoker = requestUri.GetLeftPart(UriPartial.Authority) switch
		{
			ClientAppHost.AppOrigin => _clientApp,
			ClientAppHost.DmAuthOrigin => _dmAuth,
			var origin => throw new InvalidOperationException(
				$"The test browser sends no request to {origin}."),
		};

		var cookieHeader = _cookies.GetCookieHeader(requestUri);

		if (!string.IsNullOrEmpty(cookieHeader))
		{
			request.Headers.Add("Cookie", cookieHeader);
		}

		var response = await invoker.SendAsync(request, cancellationToken);
		response.RequestMessage ??= request;

		if (response.Headers.TryGetValues("Set-Cookie", out var setCookieHeaders))
		{
			foreach (var setCookieHeader in setCookieHeaders)
			{
				_cookies.SetCookies(requestUri, setCookieHeader);
			}
		}

		lock (_lock)
		{
			_exchanges.Add(new BrowserExchange(
				request.Method,
				requestUri,
				response.StatusCode,
				response.Headers.Location));
		}

		return response;
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing)
	{
		if (disposing)
		{
			_clientApp.Dispose();
			_dmAuth.Dispose();
		}

		base.Dispose(disposing);
	}
}
