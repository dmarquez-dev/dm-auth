namespace DMAuth.Tests.Integration.AspNetCore.Common;

/// <summary>
///		One request the client-app host sent to DM Auth through the package's named client.
/// </summary>
/// <param name="Method">
///		The request's HTTP method.
/// </param>
/// <param name="RequestUri">
///		The request's absolute URI.
/// </param>
/// <param name="HasAuthorizationHeader">
///		Whether the request carried an <c>Authorization</c> header.
/// </param>
/// <param name="Form">
///		The request's form fields; empty when the request had no form body.
/// </param>
public sealed record BackchannelRequest(
	HttpMethod Method,
	Uri RequestUri,
	bool HasAuthorizationHeader,
	IReadOnlyDictionary<string, string> Form)
{
	/// <summary>
	///		Gets whether this request is a <c>POST</c> to <c>/connect/token</c> with the given
	///		<c>grant_type</c>.
	/// </summary>
	/// <param name="grantType">
	///		The grant type to match.
	/// </param>
	/// <returns>
	///		<see langword="true"/> when the request is such a token request.
	/// </returns>
	public bool IsTokenRequest(string grantType) =>
		Method == HttpMethod.Post
			&& RequestUri.AbsolutePath == "/connect/token"
			&& Form.TryGetValue("grant_type", out var value)
			&& value == grantType;
}
