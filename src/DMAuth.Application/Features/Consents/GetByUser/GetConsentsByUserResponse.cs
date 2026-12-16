namespace DMAuth.Application.Features.Consents.GetByUser;

/// <summary>
///		Represents a single consent in the user's consent list.
/// </summary>
/// <param name="ConsentId">
///		The consent's identifier, which revoking the consent takes.
/// </param>
/// <param name="ClientName">
///		The name of the client application that received the consent.
/// </param>
/// <param name="GrantedScopes">
///		The scopes the consent grants, in the order they were stored.
/// </param>
/// <param name="GrantedAt">
///		Timestamp of when the consent was granted.
/// </param>
public record GetConsentsByUserResponse(
	Guid ConsentId,
	string ClientName,
	IReadOnlyList<string> GrantedScopes,
	DateTimeOffset GrantedAt);
