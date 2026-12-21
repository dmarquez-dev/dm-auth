namespace DMAuth.Tests.Integration.AspNetCore.Common;

/// <summary>
///		What the refresh tests ask of a <see cref="DmAuthBackchannel"/>: answering or failing the
///		requests to DM Auth's token endpoint, and counting the refresh grants.
/// </summary>
public static class DmAuthBackchannelExtensions
{
	/// <summary>
	///		The path of DM Auth's token endpoint.
	/// </summary>
	public const string TokenPath = "/connect/token";

	/// <summary>
	///		Answers every later token request in DM Auth's place; other requests reach DM Auth.
	/// </summary>
	/// <param name="backchannel">
	///		The backchannel to intercept.
	/// </param>
	/// <param name="answer">
	///		Builds the response to answer with, or throws to fail the request.
	/// </param>
	public static void AnswerTokenRequests(
		this DmAuthBackchannel backchannel,
		Func<HttpResponseMessage> answer) =>
		backchannel.Intercept(request =>
			request.RequestUri!.AbsolutePath == TokenPath
				? answer()
				: null);

	/// <summary>
	///		Fails every later token request with an <see cref="HttpRequestException"/>, as an
	///		unreachable DM Auth does; other requests reach DM Auth.
	/// </summary>
	/// <param name="backchannel">
	///		The backchannel to intercept.
	/// </param>
	public static void FailTokenRequests(this DmAuthBackchannel backchannel) =>
		backchannel.AnswerTokenRequests(() =>
			throw new HttpRequestException("DM Auth is unreachable in this test."));

	/// <summary>
	///		Counts the <c>refresh_token</c> grants the backchannel recorded.
	/// </summary>
	/// <param name="backchannel">
	///		The backchannel to read.
	/// </param>
	/// <returns>
	///		The number of grants, answered or not.
	/// </returns>
	public static int CountRefreshGrants(this DmAuthBackchannel backchannel) =>
		backchannel.Requests.Count(request =>
			request.IsTokenRequest("refresh_token"));
}
