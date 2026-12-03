using System.Text.Json.Serialization;

namespace DMAuth.Web.Auth.TokenEndpoint;

/// <summary>
///		The body of an error response from the token and revocation endpoints, per RFC 6749
///		section 5.2 and RFC 7009.
///		It carries <c>error</c> always, and <c>error_description</c> for <c>invalid_grant</c> and for
///		an <c>invalid_request</c> that answers a validation failure; every other error omits the
///		description member rather than writing it as null.
/// </summary>
/// <param name="Error">
///		The RFC 6749 error code.
/// </param>
/// <param name="ErrorDescription">
///		The human-readable description of an <c>invalid_grant</c> failure or of a validation
///		failure, or null when the error carries none.
/// </param>
public sealed record TokenErrorResponse(
	[property: JsonPropertyName("error")]
	string Error,
	[property: JsonPropertyName("error_description")]
	[property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	string? ErrorDescription)
{
	/// <summary>
	///		The body for malformed client credentials or a missing <c>grant_type</c>.
	/// </summary>
	public static TokenErrorResponse InvalidRequest { get; } =
		new("invalid_request", null);

	/// <summary>
	///		Creates the body for a request that failed validation.
	/// </summary>
	/// <param name="description">
	///		The validation failure messages, returned as <c>error_description</c>.
	/// </param>
	/// <returns>
	///		An <c>invalid_request</c> body carrying the description.
	/// </returns>
	public static TokenErrorResponse InvalidRequestWithDescription(string description) =>
		new("invalid_request", description);

	/// <summary>
	///		The body for a client that failed to authenticate.
	/// </summary>
	public static TokenErrorResponse InvalidClient { get; } =
		new("invalid_client", null);

	/// <summary>
	///		The body for a <c>grant_type</c> the endpoint does not support.
	/// </summary>
	public static TokenErrorResponse UnsupportedGrantType { get; } =
		new("unsupported_grant_type", null);

	/// <summary>
	///		Creates the body for a grant that is invalid, expired, revoked, already used, or issued to
	///		another client.
	/// </summary>
	/// <param name="description">
	///		The handler's failure text, returned as <c>error_description</c>.
	/// </param>
	/// <returns>
	///		An <c>invalid_grant</c> body carrying the description.
	/// </returns>
	public static TokenErrorResponse InvalidGrant(string description) =>
		new("invalid_grant", description);
}
