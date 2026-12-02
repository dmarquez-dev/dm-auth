namespace DMAuth.Application.Features.Auth.GetConsentClient;

/// <summary>
///		The display details of a client shown on the consent page.
/// </summary>
/// <param name="ClientName">
///		The client's registered display name, exactly as stored.
/// </param>
public record GetConsentClientResponse(
	string ClientName);
