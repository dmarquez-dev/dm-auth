using System.Diagnostics.CodeAnalysis;

namespace DMAuth.AspNetCore.Internal;

/// <summary>
///		The origins of <see cref="DmAuthOptions.AllowedReturnOrigins"/>, read once at registration,
///		which decide whether the login endpoint may redirect to an absolute return URL.
///		An origin is compared by scheme, host and port after URI parsing, never as a prefix of the
///		text, so <c>http://localhost:5173.evil.com</c> does not match <c>http://localhost:5173</c>.
/// </summary>
internal sealed class DmAuthAllowedReturnOrigins
{
	private readonly HashSet<string> _origins = new(StringComparer.Ordinal);

	/// <summary>
	///		Reads the origins from entries <see cref="DmAuthOptionsValidator"/> has accepted.
	/// </summary>
	/// <param name="entries">
	///		The configured entries.
	/// </param>
	public DmAuthAllowedReturnOrigins(IEnumerable<string> entries)
	{
		foreach (var entry in entries)
		{
			if (TryParse(entry, out _, out var origin))
			{
				_origins.Add(origin);
			}
		}
	}

	/// <summary>
	///		Gets whether <paramref name="entry"/> is a bare origin: the scheme <c>http</c> or
	///		<c>https</c>, a host and an optional port, with nothing before or after them, not even a
	///		trailing slash.
	/// </summary>
	/// <param name="entry">
	///		The configured entry, which is <see langword="null"/> when the app listed a null.
	/// </param>
	/// <returns>
	///		<see langword="true"/> when it is a bare origin.
	/// </returns>
	public static bool IsBareOrigin([NotNullWhen(true)] string? entry)
	{
		if (entry is null || !TryParse(entry, out _, out _))
		{
			return false;
		}

		// Read from the text, because a parsed Uri has the path / with or without a trailing slash.
		var authorityStart = entry.IndexOf(Uri.SchemeDelimiter, StringComparison.Ordinal)
			+ Uri.SchemeDelimiter.Length;

		return entry.AsSpan(authorityStart).IndexOfAny("/?#@") < 0;
	}

	/// <summary>
	///		Gets the location to send for an absolute return URL on one of the origins.
	/// </summary>
	/// <param name="returnUrl">
	///		The return URL from the request's query.
	/// </param>
	/// <param name="location">
	///		The matched origin followed by the return URL's path, query and fragment, in ASCII
	///		characters only: the host is in punycode and the rest is percent-encoded. It is
	///		<see langword="null"/> when the method returns <see langword="false"/>.
	/// </param>
	/// <returns>
	///		<see langword="true"/> when <paramref name="returnUrl"/> is on one of the origins and holds
	///		no user information, backslash, whitespace or control character.
	/// </returns>
	public bool TryGetLocation(
		string returnUrl,
		[NotNullWhen(true)] out string? location)
	{
		if (!TryParse(returnUrl, out var uri, out var origin)
			|| !_origins.Contains(origin))
		{
			location = null;

			return false;
		}

		// Built from the origin that matched, so a browser cannot read another host in it than the
		// one compared here.
		location = origin + uri.GetComponents(
			UriComponents.PathAndQuery | UriComponents.Fragment,
			UriFormat.UriEscaped);

		return true;
	}

	/// <summary>
	///		Parses an absolute http or https URL and gets its origin in one normal form: lowercase, the
	///		host in punycode, and the port only when it is not the scheme's default.
	/// </summary>
	/// <param name="value">
	///		The text to parse.
	/// </param>
	/// <param name="uri">
	///		The parsed URL, or <see langword="null"/> when the method returns <see langword="false"/>.
	/// </param>
	/// <param name="origin">
	///		The origin, or <see langword="null"/> when the method returns <see langword="false"/>.
	/// </param>
	/// <returns>
	///		<see langword="false"/> when the text holds a backslash, whitespace or a control character,
	///		or is not an absolute http or https URL with a valid host and no user information.
	/// </returns>
	private static bool TryParse(
		string value,
		[NotNullWhen(true)] out Uri? uri,
		[NotNullWhen(true)] out string? origin)
	{
		uri = null;
		origin = null;

		// Checked on the text, because Uri trims surrounding whitespace, reads a backslash as a
		// slash and percent-encodes the rest.
		if (value.Any(character =>
				character == '\\' || char.IsWhiteSpace(character) || char.IsControl(character))
			|| !Uri.TryCreate(value, UriKind.Absolute, out var parsed)
			|| (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps)
			|| parsed.UserInfo.Length > 0
			|| !TryGetAsciiHost(parsed, out var host))
		{
			return false;
		}

		uri = parsed;
		origin = parsed.IsDefaultPort
			? $"{parsed.Scheme}{Uri.SchemeDelimiter}{host}"
			: $"{parsed.Scheme}{Uri.SchemeDelimiter}{host}:{parsed.Port}";

		return true;
	}

	/// <summary>
	///		Gets the URL's host in ASCII characters: a DNS name in punycode, or an IP address, with
	///		brackets around an IPv6 one.
	/// </summary>
	/// <param name="uri">
	///		The absolute URL.
	/// </param>
	/// <param name="host">
	///		The host, or <see langword="null"/> when the method returns <see langword="false"/>.
	/// </param>
	/// <returns>
	///		<see langword="false"/> when the host is neither an IP address nor a valid DNS name.
	/// </returns>
	private static bool TryGetAsciiHost(
		Uri uri,
		[NotNullWhen(true)] out string? host)
	{
		host = null;

		switch (uri.HostNameType)
		{
			case UriHostNameType.IPv4:
			case UriHostNameType.IPv6:
				host = uri.Host;

				return true;
			case UriHostNameType.Dns:
				try
				{
					host = uri.IdnHost;

					return true;
				}
				catch (UriFormatException)
				{
					// Uri parses some names that have no punycode form, and says so only here. Such a
					// name is no valid host, so the caller refuses the URL.
					return false;
				}
			default:
				return false;
		}
	}
}
