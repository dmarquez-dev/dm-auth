using Microsoft.AspNetCore.Mvc;

namespace DMAuth.Web.Auth.Requests;

/// <summary>
///		Form fields submitted from the consent page when the user denies the authorization request.
/// </summary>
public record DenyConsentRequest
{
	/// <summary>
	///		The public OAuth 2.0 client identifier.
	/// </summary>
	[FromForm(Name = "client_id")]
	public string OAuthClientId { get; init; } = string.Empty;

	/// <summary>
	///		The redirect URI the access_denied error will be delivered to.
	/// </summary>
	[FromForm(Name = "redirect_uri")]
	public string RedirectUri { get; init; } = string.Empty;

	/// <summary>
	///		The opaque state value passed through to the redirect response.
	/// </summary>
	[FromForm(Name = "state")]
	public string State { get; init; } = string.Empty;
}
