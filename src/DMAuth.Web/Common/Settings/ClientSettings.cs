namespace DMAuth.Web.Common.Settings;

/// <summary>
///		Configuration settings for the single-page application that hosts the login and
///		consent pages, bound from the <c>Client</c> configuration section.
/// </summary>
public class ClientSettings
{
	/// <summary>
	///		The name of the configuration section these settings are bound from.
	/// </summary>
	public const string SectionName = "Client";

	/// <summary>
	///		The absolute http or https base URL of the single-page application, such as
	///		<c>https://app.example.com</c>. An empty value keeps the redirects to the login and
	///		consent pages relative to this server.
	/// </summary>
	public string BaseUrl { get; set; } = string.Empty;

	/// <summary>
	///		Determines whether <see cref="BaseUrl"/> is empty or an absolute http or https URL.
	/// </summary>
	/// <returns>
	///		True when the base URL is empty or an absolute http or https URL; otherwise, false.
	/// </returns>
	public bool HasValidBaseUrl() =>
		string.IsNullOrEmpty(BaseUrl)
			|| (Uri.TryCreate(BaseUrl, UriKind.Absolute, out var baseUri)
				&& (baseUri.Scheme == Uri.UriSchemeHttp || baseUri.Scheme == Uri.UriSchemeHttps));
}
