using Microsoft.Net.Http.Headers;

namespace DMAuth.Tests.Integration.AspNetCore.Common;

/// <summary>
///		Reads the <c>Set-Cookie</c> headers of a response.
/// </summary>
public static class SetCookieHeaders
{
	/// <summary>
	///		Reads every <c>Set-Cookie</c> value of <paramref name="response"/>.
	/// </summary>
	/// <param name="response">
	///		The response to read.
	/// </param>
	/// <returns>
	///		The parsed values, in the response's order; empty when it sets no cookie.
	/// </returns>
	public static IReadOnlyList<SetCookieHeaderValue> Read(HttpResponseMessage response) =>
		response.Headers.TryGetValues(HeaderNames.SetCookie, out var values)
			? [.. SetCookieHeaderValue.ParseList([.. values])]
			: [];

	/// <summary>
	///		Gets whether <paramref name="response"/> deletes the cookie <paramref name="cookieName"/>:
	///		it carries a <c>Set-Cookie</c> for that exact name whose expiry is in the past.
	/// </summary>
	/// <param name="response">
	///		The response to read.
	/// </param>
	/// <param name="cookieName">
	///		The cookie's name.
	/// </param>
	/// <returns>
	///		<see langword="true"/> when the response deletes the cookie.
	/// </returns>
	public static bool Deletes(
		HttpResponseMessage response,
		string cookieName) =>
		response.Headers.TryGetValues(HeaderNames.SetCookie, out var values)
			&& values.Any(value =>
				SetCookieHeaderValue.TryParse(value, out var setCookie)
					&& setCookie.Name.Equals(cookieName, StringComparison.Ordinal)
					&& setCookie.Expires is { } expires
					&& expires < DateTimeOffset.UtcNow);
}
