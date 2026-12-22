using System.Diagnostics.CodeAnalysis;
using DMAuth.AspNetCore.Internal;

namespace DMAuth.AspNetCore.Endpoints;

/// <summary>
///		Resolves the return URL the login endpoint redirects to, honouring a local one and an
///		absolute one on an origin of <see cref="DmAuthOptions.AllowedReturnOrigins"/>.
/// </summary>
internal static class DmAuthReturnUrl
{
	/// <summary>
	///		The URL every return URL that is not honoured resolves to.
	/// </summary>
	public const string Root = "/";

	/// <summary>
	///		Resolves <paramref name="returnUrl"/> to the location to redirect to. The location of a
	///		return URL that is honoured holds ASCII characters only, because Kestrel answers 500 for a
	///		<c>Location</c> header with any other character.
	/// </summary>
	/// <param name="returnUrl">
	///		The return URL from the request's query, or <see langword="null"/> when it has none.
	/// </param>
	/// <param name="allowedOrigins">
	///		The origins an absolute return URL may be on.
	/// </param>
	/// <returns>
	///		<paramref name="returnUrl"/> with its non-ASCII characters percent-encoded when it is
	///		local; the location <see cref="DmAuthAllowedReturnOrigins.TryGetLocation"/> gives when it is
	///		on an allowed origin; otherwise <see cref="Root"/>.
	/// </returns>
	public static string Resolve(
		string? returnUrl,
		DmAuthAllowedReturnOrigins allowedOrigins)
	{
		if (IsLocal(returnUrl))
		{
			return EncodeNonAscii(returnUrl);
		}

		return returnUrl is not null
			&& allowedOrigins.TryGetLocation(returnUrl, out var location)
				? location
				: Root;
	}

	/// <summary>
	///		Gets whether <paramref name="returnUrl"/> is local: it is exactly <c>/</c>, or starts with
	///		a single <c>/</c> followed by neither <c>/</c> nor <c>\</c>, and it contains no control
	///		character (U+0000 to U+001F, or U+007F) anywhere: a browser's URL parser strips a tab or a
	///		newline, so <c>/</c>, a tab and <c>/host</c> would reach the browser as <c>//host</c>.
	///		The rule reads the string itself and never parses it as a <see cref="Uri"/>, which on
	///		Linux reads a rooted path as a <c>file:</c> URI.
	/// </summary>
	/// <param name="returnUrl">
	///		The URL to judge.
	/// </param>
	/// <returns>
	///		<see langword="true"/> when it is local.
	/// </returns>
	public static bool IsLocal([NotNullWhen(true)] string? returnUrl) =>
		returnUrl is not null
			&& returnUrl.StartsWith('/')
			&& (returnUrl.Length == 1
				|| (returnUrl[1] != '/' && returnUrl[1] != '\\'))
			&& !ContainsControlCharacter(returnUrl);

	private static bool ContainsControlCharacter(string returnUrl) =>
		returnUrl.AsSpan().ContainsAnyInRange('\u0000', '\u001F')
			|| returnUrl.Contains('\u007F');

	/// <summary>
	///		Percent-encodes the non-ASCII characters of <paramref name="returnUrl"/> as UTF-8 and leaves
	///		every ASCII character as it is, so a URL that is already encoded is not encoded again.
	/// </summary>
	/// <param name="returnUrl">
	///		The local URL to encode.
	/// </param>
	/// <returns>
	///		The URL in ASCII characters only.
	/// </returns>
	private static string EncodeNonAscii(string returnUrl) =>
		string.Concat(returnUrl
			.EnumerateRunes()
			.Select(rune =>
				rune.IsAscii
					? rune.ToString()
					: Uri.EscapeDataString(rune.ToString())));
}
