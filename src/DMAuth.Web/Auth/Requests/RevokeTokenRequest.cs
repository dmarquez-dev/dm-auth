using Microsoft.AspNetCore.Mvc;

namespace DMAuth.Web.Auth.Requests;

/// <summary>
///		Form fields submitted to the token revocation endpoint per RFC 7009.
/// </summary>
public record RevokeTokenRequest
{
	/// <summary>
	///		The plain refresh token value to revoke.
	/// </summary>
	[FromForm(Name = "token")]
	public string Token { get; init; } = string.Empty;

	/// <summary>
	///		The OAuth 2.0 client identifier of the requesting client.
	///		Optional at binding, because a client authenticating with client_secret_basic may send
	///		its client identifier only in the <c>Authorization</c> header.
	/// </summary>
	[FromForm(Name = "client_id")]
	public string? ClientId { get; init; }

	/// <summary>
	///		The plain client secret, sent as a form field (client_secret_post).
	///		Required for confidential clients that do not use client_secret_basic,
	///		and ignored for public clients.
	/// </summary>
	[FromForm(Name = "client_secret")]
	public string? ClientSecret { get; init; }
}
