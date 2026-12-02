using DMAuth.Application.Common.Results;
using MediatR;

namespace DMAuth.Application.Features.Auth.RevokeToken;

/// <summary>
///		Revokes a refresh token on behalf of an authenticated client, per RFC 7009.
///		After the client authenticates, the endpoint succeeds whether the token exists or not,
///		to prevent token enumeration, and revokes only a token issued to that client.
/// </summary>
/// <param name="ClientId">
///		The OAuth 2.0 client identifier of the requesting client, resolved from the
///		<c>Authorization</c> header or the <c>client_id</c> form field.
/// </param>
/// <param name="Token">
///		The plain refresh token value to revoke.
/// </param>
/// <param name="ClientSecret">
///		The plain client secret, from the <c>Authorization</c> header (client_secret_basic) or the
///		<c>client_secret</c> form field (client_secret_post).
///		Required for confidential clients and ignored for public clients.
/// </param>
public record RevokeTokenCommand(
	string ClientId,
	string Token,
	string? ClientSecret)
		: IRequest<TypedResult<bool>>;
