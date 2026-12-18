namespace DMAuth.AspNetCore.Internal;

/// <summary>
///		Validates the <see cref="DmAuthOptions"/> an app gives
///		<see cref="DmAuthServiceCollectionExtensions.AddDmAuth"/>, so a bad configuration fails the
///		app's startup at the registration line.
///		No message it throws carries a setting's value, so the client secret never reaches a log.
/// </summary>
internal static class DmAuthOptionsValidator
{
	/// <summary>
	///		Throws for the first invalid setting, checking <see cref="DmAuthOptions.Authority"/>,
	///		<see cref="DmAuthOptions.ClientId"/> and <see cref="DmAuthOptions.ClientSecret"/> for a
	///		value in that order, and then the authority's form.
	/// </summary>
	/// <param name="options">
	///		The options the app configured.
	/// </param>
	/// <exception cref="InvalidOperationException">
	///		Thrown when a setting is null, empty or whitespace, or when the authority is not an
	///		absolute URI whose scheme is <c>https</c>. The message names the setting.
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
