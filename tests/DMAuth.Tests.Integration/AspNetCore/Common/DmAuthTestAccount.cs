namespace DMAuth.Tests.Integration.AspNetCore.Common;

/// <summary>
///		A user and a confidential client registered at the DM Auth host for one
///		<see cref="ClientAppHost"/>.
///		The client's redirect URI is <c>https://app.test/signin-oidc</c> and its allowed scopes are
///		<c>openid</c>, <c>profile</c>, <c>email</c> and <c>offline_access</c>.
/// </summary>
/// <param name="UserId">
///		The <c>userId</c> DM Auth's <c>GET /api/users/me</c> answers for the user.
/// </param>
/// <param name="Email">
///		The user's email, carrying a fresh random suffix.
/// </param>
/// <param name="Password">
///		The user's password.
/// </param>
/// <param name="DisplayName">
///		The user's display name, which DM Auth issues as the <c>name</c> claim.
/// </param>
/// <param name="OAuthClientId">
///		The <c>client_id</c> of the confidential client.
/// </param>
/// <param name="ClientSecret">
///		The confidential client's secret.
/// </param>
public sealed record DmAuthTestAccount(
	Guid UserId,
	string Email,
	string Password,
	string DisplayName,
	string OAuthClientId,
	string ClientSecret);
