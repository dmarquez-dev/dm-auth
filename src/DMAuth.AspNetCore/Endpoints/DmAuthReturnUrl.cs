using System.Diagnostics.CodeAnalysis;

namespace DMAuth.AspNetCore.Endpoints;

/// <summary>
///		Resolves the return URL the login endpoint redirects to, honouring only a local one.
/// </summary>
internal static class DmAuthReturnUrl
{
	/// <summary>
	///		The URL every return URL that is not local resolves to.
	/// </summary>
	public const string Root = "/";

	/// <summary>
	///		Resolves <paramref name="returnUrl"/>: it is kept when local and replaced by
	///		<see cref="Root"/> otherwise.
	/// </summary>
	/// <param name="returnUrl">
	///		The return URL from the request's query, or <see langword="null"/> when it has none.
	/// </param>
	/// <returns>
	///		<paramref name="returnUrl"/> when it is local; otherwise <see cref="Root"/>.
	/// </returns>
	public static string Resolve(string? returnUrl) =>
		IsLocal(returnUrl)
			? returnUrl
			: Root;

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
}
