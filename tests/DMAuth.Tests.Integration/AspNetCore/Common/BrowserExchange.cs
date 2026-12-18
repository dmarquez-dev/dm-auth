using System.Net;

namespace DMAuth.Tests.Integration.AspNetCore.Common;

/// <summary>
///		One request the test browser sent and the status and redirect it was answered with.
/// </summary>
/// <param name="Method">
///		The request's HTTP method.
/// </param>
/// <param name="RequestUri">
///		The request's absolute URI.
/// </param>
/// <param name="StatusCode">
///		The response's status code.
/// </param>
/// <param name="Location">
///		The response's <c>Location</c> header, or <see langword="null"/> when it had none.
/// </param>
public sealed record BrowserExchange(
	HttpMethod Method,
	Uri RequestUri,
	HttpStatusCode StatusCode,
	Uri? Location);
