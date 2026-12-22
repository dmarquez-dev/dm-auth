using DMAuth.AspNetCore.Endpoints;

namespace DMAuth.AspNetCore.Internal;

/// <summary>
///		Validates the <see cref="DmAuthOptions"/> an app gives
///		<see cref="DmAuthServiceCollectionExtensions.AddDmAuth"/>, so a bad configuration fails the
///		app's startup at the registration line.
///		No message it throws carries a setting's value, so the client secret never reaches a log.
/// </summary>
internal static class DmAuthOptionsValidator
{
	private const string CookieNameSeparators = "()<>@,;:\\\"/[]?={}";

	/// <summary>
	///		Throws for the first invalid setting, checking <see cref="DmAuthOptions.Authority"/>,
	///		<see cref="DmAuthOptions.ClientId"/> and <see cref="DmAuthOptions.ClientSecret"/> for a
	///		value in that order, then the authority's form, then
	///		<see cref="DmAuthOptions.SessionCookieName"/>, then
	///		<see cref="DmAuthOptions.SignInFailureRedirectUri"/>, then every entry of
	///		<see cref="DmAuthOptions.AllowedReturnOrigins"/>. The last three are optional: an empty
	///		string leaves the cookie name and the failure redirect unset, and the list is empty by
	///		default. An empty entry in the list is invalid, like any other that is not an origin.
	/// </summary>
	/// <param name="options">
	///		The options the app configured.
	/// </param>
	/// <exception cref="InvalidOperationException">
	///		Thrown when a required setting is null, empty or whitespace, when the authority is not an
	///		absolute URI whose scheme is <c>https</c>, when the session cookie name is not an RFC 6265
	///		cookie name, when the failure redirect is neither a local path nor an absolute http or
	///		https URI, or when an allowed return origin is not a bare http or https origin: a scheme, a
	///		host and an optional port, with no trailing slash. The message names the setting, and the
	///		position of an invalid origin in its list.
	/// </exception>
	public static void Validate(DmAuthOptions options)
	{
		ThrowIfMissing(
			options.Authority,
			nameof(DmAuthOptions.Authority));
		ThrowIfMissing(
			options.ClientId,
			nameof(DmAuthOptions.ClientId));
		ThrowIfMissing(
			options.ClientSecret,
			nameof(DmAuthOptions.ClientSecret));

		// A rooted path such as /relative/path parses as an absolute file: URI on Linux, so the
		// scheme is checked, not only that the value is absolute.
		if (!Uri.TryCreate(options.Authority, UriKind.Absolute, out var authority)
			|| authority.Scheme != Uri.UriSchemeHttps)
		{
			throw new InvalidOperationException(
				$"The DM Auth setting {nameof(DmAuthOptions.Authority)} must be an absolute URI whose scheme is https.");
		}

		if (!string.IsNullOrEmpty(options.SessionCookieName)
			&& !IsCookieName(options.SessionCookieName))
		{
			throw new InvalidOperationException(
				$"The DM Auth setting {nameof(DmAuthOptions.SessionCookieName)} must be a cookie name: visible ASCII characters with no space or separator.");
		}

		if (!string.IsNullOrEmpty(options.SignInFailureRedirectUri)
			&& !IsRedirectTarget(options.SignInFailureRedirectUri))
		{
			throw new InvalidOperationException(
				$"The DM Auth setting {nameof(DmAuthOptions.SignInFailureRedirectUri)} must be a local path or an absolute URI whose scheme is http or https.");
		}

		ThrowIfAnyIsNotOrigin(options.AllowedReturnOrigins);
	}

	private static bool IsCookieName(string value) =>
		value.All(character =>
			character is >= '\u0021' and <= '\u007E'
				&& !CookieNameSeparators.Contains(character));

	// A value starting with a slash is judged as a path and never parsed as a Uri, which on Linux
	// reads a rooted path as an absolute file: URI.
	private static bool IsRedirectTarget(string value)
	{
		if (value.StartsWith('/'))
		{
			return DmAuthReturnUrl.IsLocal(value);
		}

		// Uri trims surrounding whitespace, which is no part of a URI and would reach the Location
		// header.
		return !value.Any(character =>
				char.IsWhiteSpace(character) || char.IsControl(character))
			&& Uri.TryCreate(value, UriKind.Absolute, out var uri)
			&& (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
	}

	/// <summary>
	///		Throws for the first entry of <see cref="DmAuthOptions.AllowedReturnOrigins"/> that is not a
	///		bare origin, naming its position and not its value.
	/// </summary>
	/// <param name="entries">
	///		The configured entries.
	/// </param>
	/// <exception cref="InvalidOperationException">
	///		Thrown when an entry is not a bare origin.
	/// </exception>
	private static void ThrowIfAnyIsNotOrigin(IList<string> entries)
	{
		for (var index = 0; index < entries.Count; index++)
		{
			if (!DmAuthAllowedReturnOrigins.IsBareOrigin(entries[index]))
			{
				throw new InvalidOperationException(
					$"The DM Auth setting {nameof(DmAuthOptions.AllowedReturnOrigins)} has an invalid entry at index {index}. Every entry must be an http or https origin: a scheme, a host and an optional port, with no trailing slash.");
			}
		}
	}

	private static void ThrowIfMissing(
		string? value,
		string settingName)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			throw new InvalidOperationException(
				$"The DM Auth setting {settingName} is missing. Set it to a non-empty value.");
		}
	}
}
