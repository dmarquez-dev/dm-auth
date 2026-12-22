using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace DMAuth.Tests.Integration.AspNetCore.Common;

/// <summary>
///		Asserts that the client app answered with a ProblemDetails body instead of a redirect.
/// </summary>
public static class ProblemDetailsResponses
{
	/// <summary>
	///		The title of the answer to a challenge when the refresh was unavailable.
	/// </summary>
	public const string RefreshUnavailableTitle = "The session could not be refreshed.";

	/// <summary>
	///		Asserts the status code, the <c>application/problem+json</c> media type, the body's
	///		<c>status</c> and <c>title</c>, and that there is no <c>Location</c> header.
	/// </summary>
	/// <param name="response">
	///		The response to check.
	/// </param>
	/// <param name="statusCode">
	///		The expected status code.
	/// </param>
	/// <param name="title">
	///		The expected title.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel reading the body.
	/// </param>
	/// <returns>
	///		A task that completes when every check has passed.
	/// </returns>
	public static async Task ShouldBeProblemAsync(
		this HttpResponseMessage response,
		HttpStatusCode statusCode,
		string title,
		CancellationToken cancellationToken)
	{
		response.StatusCode.Should().Be(statusCode);
		response.Headers.Location.Should().BeNull();
		response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");

		var body = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
		body.GetProperty("status").GetInt32().Should().Be((int)statusCode);
		body.GetProperty("title").GetString().Should().Be(title);
	}
}
