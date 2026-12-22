using System.IdentityModel.Tokens.Jwt;
using DMAuth.Application.Common.Results;
using DMAuth.Application.Features.Auth.Authorize;
using DMAuth.Application.Features.Auth.DenyConsent;
using DMAuth.Application.Features.Auth.ExchangeToken;
using DMAuth.Application.Features.Auth.GetAuthorizationDetails;
using DMAuth.Application.Features.Auth.GetConsentClient;
using DMAuth.Application.Features.Auth.GetUserInfo;
using DMAuth.Application.Features.Auth.GrantConsent;
using DMAuth.Application.Features.Auth.RotateToken;
using DMAuth.Application.Features.Auth.RevokeToken;
using DMAuth.Web.Auth.ClientAuthentication;
using DMAuth.Web.Auth.Requests;
using DMAuth.Web.Auth.TokenEndpoint;
using DMAuth.Web.Common;
using DMAuth.Web.Common.CurrentUser;
using DMAuth.Web.Common.RateLimiting;
using DMAuth.Web.Common.Settings;
using MediatR;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Extensions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Primitives;

namespace DMAuth.Web.Auth;

/// <summary>
///		Handles OAuth 2.0 and OpenID Connect protocol endpoints.
/// </summary>
/// <param name="mediator">
///		The mediator used to dispatch commands and queries.
/// </param>
/// <param name="currentUserService">
///		The service that exposes the signed-in user of the current request.
/// </param>
/// <param name="antiforgery">
///		The antiforgery service that issues and validates the consent form tokens.
/// </param>
/// <param name="clientSettings">
///		The single-page application settings that locate the login and consent pages.
/// </param>
[Route("connect")]
public sealed class AuthController(
	IMediator mediator,
	ICurrentUserService currentUserService,
	IAntiforgery antiforgery,
	ClientSettings clientSettings)
		: ApiControllerBase(mediator)
{
	private const string InvalidAntiforgeryTokenMessage =
		"The antiforgery token is missing or invalid.";

	private const string AccessDeniedDescription =
		"The user denied the authorization request.";

	private const string BasicChallenge =
		"Basic realm=\"DMAuth\", charset=\"UTF-8\"";

	/// <summary>
	///		The <c>grant_type</c> value that exchanges an authorization code for tokens.
	/// </summary>
	private const string AuthorizationCodeGrantType = "authorization_code";

	/// <summary>
	///		The <c>grant_type</c> value that rotates a refresh token.
	/// </summary>
	private const string RefreshTokenGrantType = "refresh_token";

	private readonly string _clientBaseUrl = clientSettings.BaseUrl.TrimEnd('/');

	/// <summary>
	///		Validates an OAuth 2.0 authorization request and orchestrates the redirect flow:
	///		unauthenticated users are sent to the login page, authenticated users with insufficient
	///		consent are sent to the consent page.
	///		The login page receives this request's path and query, without its origin, as
	///		<c>returnUrl</c>.
	/// </summary>
	/// <param name="request">
	///		The OAuth 2.0 authorization request parameters.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	[HttpGet("authorize")]
	[ProducesResponseType(StatusCodes.Status302Found)]
	[ProducesResponseType(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	public async Task<IActionResult> AuthorizeAsync(
		[FromQuery] AuthorizeRequest request,
		CancellationToken cancellationToken)
	{
		var command = new AuthorizeCommand(
			request.ClientId,
			request.RedirectUri,
			request.ResponseType,
			request.Scope,
			request.State,
			request.CodeChallenge,
			request.CodeChallengeMethod,
			request.Nonce);

		var validationResult = await Mediator.Send(command, cancellationToken);

		if (!validationResult.IsSuccess)
		{
			return MapError(validationResult);
		}

		var validated = validationResult.Value;

		if (!currentUserService.IsAuthenticated)
		{
			var returnUrl = QueryString.Create("returnUrl", Request.GetEncodedPathAndQuery());
			return Redirect($"{_clientBaseUrl}/login{returnUrl}");
		}

		var detailsQuery = new GetAuthorizationDetailsQuery(
			currentUserService.UserId,
			validated.OAuthClientId,
			validated.RequestedScopes);

		var detailsResult = await Mediator.Send(detailsQuery, cancellationToken);

		if (!detailsResult.IsSuccess)
		{
			return MapError(detailsResult);
		}

		if (!detailsResult.Value.IsConsentRequired)
		{
			return await GrantConsentAsync(
				new GrantConsentCommand(
					currentUserService.UserId,
					validated.OAuthClientId,
					validated.RequestedScopes,
					validated.RedirectUri,
					validated.State,
					validated.CodeChallenge,
					validated.CodeChallengeMethod,
					validated.Nonce),
				cancellationToken);
		}

		return Redirect(BuildConsentUrl(validated));
	}

	/// <summary>
	///		Issues the antiforgery token the consent page posts with its approve and deny forms,
	///		and sets or refreshes the antiforgery cookie the token is paired with.
	///		The token is bound to the signed-in user.
	/// </summary>
	[Authorize]
	[HttpGet("consent/antiforgery")]
	[ProducesResponseType(StatusCodes.Status200OK)]
	[ProducesResponseType(StatusCodes.Status401Unauthorized)]
	public IActionResult GetConsentAntiforgeryToken()
	{
		var tokens = antiforgery.GetAndStoreTokens(HttpContext);

		return Ok(new
		{
			fieldName = tokens.FormFieldName,
			token = tokens.RequestToken,
		});
	}

	/// <summary>
	///		Resolves an OAuth 2.0 client identifier to the client's registered display name,
	///		so the consent page can name the application requesting access.
	///		An unknown or inactive client yields 404 without saying which of the two applies.
	/// </summary>
	/// <param name="clientId">
	///		The public OAuth 2.0 client identifier, as it appears in the consent URL.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	[Authorize]
	[HttpGet("consent/client")]
	[ProducesResponseType<GetConsentClientResponse>(StatusCodes.Status200OK)]
	[ProducesResponseType(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status401Unauthorized)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	public async Task<IActionResult> GetConsentClientAsync(
		[FromQuery(Name = "client_id")] string clientId,
		CancellationToken cancellationToken)
	{
		var query = new GetConsentClientQuery(clientId);

		var result = await Mediator.Send(query, cancellationToken);

		if (!result.IsSuccess)
		{
			return MapError(result);
		}

		return Ok(result.Value);
	}

	/// <summary>
	///		Records the user's consent selection and issues an authorization code,
	///		redirecting to the client's redirect URI.
	///		A request without a valid antiforgery token is rejected before consent is recorded.
	/// </summary>
	/// <param name="request">
	///		The consent form fields submitted from the consent page.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	[Authorize]
	[HttpPost("consent")]
	[ProducesResponseType(StatusCodes.Status302Found)]
	[ProducesResponseType(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status403Forbidden)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	public async Task<IActionResult> GrantConsentAsync(
		[FromForm] GrantConsentRequest request,
		CancellationToken cancellationToken)
	{
		if (!await antiforgery.IsRequestValidAsync(HttpContext))
		{
			return BadRequest(new { message = InvalidAntiforgeryTokenMessage });
		}

		return await GrantConsentAsync(
			new GrantConsentCommand(
				currentUserService.UserId,
				request.OAuthClientId,
				request.GrantedScopes,
				request.RedirectUri,
				request.State,
				request.CodeChallenge,
				request.CodeChallengeMethod,
				request.Nonce),
			cancellationToken);
	}

	private async Task<IActionResult> GrantConsentAsync(
		GrantConsentCommand command,
		CancellationToken cancellationToken)
	{
		var result = await Mediator.Send(command, cancellationToken);

		if (!result.IsSuccess)
		{
			return MapError(result);
		}

		return Redirect(BuildCodeRedirectUrl(
			command.RedirectUri,
			result.Value.PlainCode,
			command.State));
	}

	/// <summary>
	///		Records nothing and redirects the browser to the client's registered redirect URI
	///		with an <c>access_denied</c> error, after verifying the client and the redirect URI.
	///		A request without a valid antiforgery token is rejected before the client is looked up.
	/// </summary>
	/// <param name="request">
	///		The deny form fields submitted from the consent page.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	[Authorize]
	[HttpPost("consent/deny")]
	[ProducesResponseType(StatusCodes.Status302Found)]
	[ProducesResponseType(StatusCodes.Status400BadRequest)]
	[ProducesResponseType(StatusCodes.Status401Unauthorized)]
	[ProducesResponseType(StatusCodes.Status403Forbidden)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	public async Task<IActionResult> DenyConsentAsync(
		[FromForm] DenyConsentRequest request,
		CancellationToken cancellationToken)
	{
		if (!await antiforgery.IsRequestValidAsync(HttpContext))
		{
			return BadRequest(new { message = InvalidAntiforgeryTokenMessage });
		}

		var command = new DenyConsentCommand(
			request.OAuthClientId,
			request.RedirectUri,
			request.State);

		var result = await Mediator.Send(command, cancellationToken);

		if (!result.IsSuccess)
		{
			return MapError(result);
		}

		return Redirect(QueryHelpers.AddQueryString(
			command.RedirectUri,
			[
				new KeyValuePair<string, string?>("error", "access_denied"),
				new KeyValuePair<string, string?>("error_description", AccessDeniedDescription),
				new KeyValuePair<string, string?>("state", command.State),
			]));
	}

	/// <summary>
	///		Issues tokens by dispatching to the appropriate handler based on <c>grant_type</c>.
	///		Supports <c>authorization_code</c> (code exchange) and <c>refresh_token</c> (rotation).
	///		Every response it returns carries no-store, so no cache keeps a token.
	///		The client authenticates with client_secret_basic, client_secret_post, or none (a public
	///		client), resolved by <see cref="ClientCredentialReader"/> before any command is dispatched.
	///		Checks run in the order credentials, then <c>grant_type</c>, then the handler, and every
	///		failure they produce is answered with an RFC 6749 section 5.2 <see cref="TokenErrorResponse"/>.
	///		A validation failure raised by the pipeline is answered with 400 <c>invalid_request</c>,
	///		its <c>error_description</c> carrying the failure messages, by
	///		<see cref="TokenEndpointValidationExceptionFilter"/>. Domain-rule failures and other
	///		exceptions keep the exception middleware's response.
	/// </summary>
	/// <param name="request">
	///		The token request form fields.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	[HttpPost("token")]
	[EnableRateLimiting(RateLimitingPolicyNames.Token)]
	[Consumes("application/x-www-form-urlencoded")]
	[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
	[TypeFilter<TokenEndpointValidationExceptionFilter>]
	[ProducesResponseType(StatusCodes.Status200OK)]
	[ProducesResponseType<TokenErrorResponse>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType<TokenErrorResponse>(StatusCodes.Status401Unauthorized)]
	public async Task<IActionResult> TokenAsync(
		[FromForm] ExchangeTokenRequest request,
		CancellationToken cancellationToken)
	{
		var credentialsResult = await ClientCredentialReader.ReadAsync(Request);

		if (!credentialsResult.IsSuccess)
		{
			return MapTokenCredentialsError(credentialsResult);
		}

		var credentials = credentialsResult.Value;

		if (string.IsNullOrEmpty(request.GrantType))
		{
			return BadRequest(TokenErrorResponse.InvalidRequest);
		}

		if (request.GrantType == RefreshTokenGrantType)
		{
			var command = new RotateTokenCommand(
				credentials.ClientId,
				request.RefreshToken ?? string.Empty,
				credentials.ClientSecret);

			var result = await Mediator.Send(command, cancellationToken);

			if (!result.IsSuccess)
			{
				return MapTokenGrantError(result, credentials.UsedBasicHeader);
			}

			return Ok(result.Value);
		}

		if (request.GrantType != AuthorizationCodeGrantType)
		{
			return BadRequest(TokenErrorResponse.UnsupportedGrantType);
		}

		var codeCommand = new ExchangeTokenCommand(
			request.GrantType,
			request.Code,
			credentials.ClientId,
			request.RedirectUri,
			request.CodeVerifier,
			credentials.ClientSecret);

		var codeResult = await Mediator.Send(codeCommand, cancellationToken);

		if (!codeResult.IsSuccess)
		{
			return MapTokenGrantError(codeResult, credentials.UsedBasicHeader);
		}

		return Ok(codeResult.Value);
	}

	/// <summary>
	///		Revokes a refresh token per RFC 7009 on behalf of an authenticated client.
	///		The client authenticates with client_secret_basic, client_secret_post, or none (a public
	///		client), resolved by <see cref="ClientCredentialReader"/>. After the client authenticates,
	///		returns 200 OK whether the token existed or not, revoking it only when it was issued to
	///		that client.
	///		Every failure is answered with an RFC 6749 section 5.2 <see cref="TokenErrorResponse"/>:
	///		malformed credentials are 400 <c>invalid_request</c>; a validation failure raised by the
	///		pipeline is 400 <c>invalid_request</c> whose <c>error_description</c> carries the failure
	///		messages, answered by <see cref="TokenEndpointValidationExceptionFilter"/>; and a client
	///		that fails to authenticate is 401 <c>invalid_client</c>, with the Basic challenge when it
	///		authenticated through the <c>Authorization</c> header.
	/// </summary>
	/// <param name="request">
	///		The revocation request form fields.
	/// </param>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	[HttpPost("revoke")]
	[EnableRateLimiting(RateLimitingPolicyNames.Revoke)]
	[Consumes("application/x-www-form-urlencoded")]
	[TypeFilter<TokenEndpointValidationExceptionFilter>]
	[ProducesResponseType(StatusCodes.Status200OK)]
	[ProducesResponseType<TokenErrorResponse>(StatusCodes.Status400BadRequest)]
	[ProducesResponseType<TokenErrorResponse>(StatusCodes.Status401Unauthorized)]
	public async Task<IActionResult> RevokeTokenAsync(
		[FromForm] RevokeTokenRequest request,
		CancellationToken cancellationToken)
	{
		var credentialsResult = await ClientCredentialReader.ReadAsync(Request);

		if (!credentialsResult.IsSuccess)
		{
			return MapTokenCredentialsError(credentialsResult);
		}

		var credentials = credentialsResult.Value;

		var command = new RevokeTokenCommand(
			credentials.ClientId,
			request.Token,
			credentials.ClientSecret);

		var result = await Mediator.Send(command, cancellationToken);

		if (!result.IsSuccess)
		{
			return MapRevokeError(result, credentials.UsedBasicHeader);
		}

		return Ok();
	}

	/// <summary>
	///		Returns OIDC UserInfo claims for the authenticated user.
	///		Requires a valid Bearer access token; claims returned depend on the token's granted scopes.
	/// </summary>
	/// <param name="cancellationToken">
	///		A token to cancel the operation.
	/// </param>
	[HttpGet("userinfo")]
	[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
	[ProducesResponseType<UserInfoResponse>(StatusCodes.Status200OK)]
	[ProducesResponseType(StatusCodes.Status401Unauthorized)]
	[ProducesResponseType(StatusCodes.Status404NotFound)]
	public async Task<IActionResult> UserInfoAsync(CancellationToken cancellationToken)
	{
		var sub = User.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;

		if (!Guid.TryParse(sub, out var userId))
		{
			return Unauthorized(new { message = "Invalid or missing sub claim." });
		}

		var scope = User.FindFirst("scope")?.Value ?? string.Empty;
		var query = new GetUserInfoQuery(userId, scope);
		var result = await Mediator.Send(query, cancellationToken);

		if (!result.IsSuccess)
		{
			return MapError(result);
		}

		return Ok(result.Value);
	}

	/// <summary>
	///		Maps a failed revocation handler result to its RFC 7009 response: a client that failed to
	///		authenticate is 401 <c>invalid_client</c>.
	/// </summary>
	/// <param name="result">
	///		The failed result returned by the revocation handler.
	/// </param>
	/// <param name="usedBasicHeader">
	///		Whether the request authenticated through the <c>Authorization</c> header, which adds the
	///		Basic challenge to the 401.
	/// </param>
	/// <returns>
	///		The 401 response carrying the <c>invalid_client</c> <see cref="TokenErrorResponse"/>.
	/// </returns>
	/// <exception cref="InvalidOperationException">
	///		Thrown when the result carries a category the revocation handler never returns, which is
	///		a defect.
	/// </exception>
	private IActionResult MapRevokeError(
		Result result,
		bool usedBasicHeader) =>
		result.ErrorType switch
		{
			ResultError.Unauthorized => InvalidClient(usedBasicHeader),
			_ => throw new InvalidOperationException(
				$"The revocation handler returned the unexpected error category {result.ErrorType}.")
		};

	/// <summary>
	///		Maps a failed credential read at the token or revocation endpoint to its RFC 6749
	///		section 5.2 response: malformed credentials are 400 <c>invalid_request</c>, and an
	///		undecodable Basic header is 401 <c>invalid_client</c> with the Basic challenge.
	/// </summary>
	/// <param name="result">
	///		The failed result returned by <see cref="ClientCredentialReader.ReadAsync"/>.
	/// </param>
	/// <returns>
	///		The 400 or 401 response carrying a <see cref="TokenErrorResponse"/>.
	/// </returns>
	/// <exception cref="InvalidOperationException">
	///		Thrown when the result carries a category the reader never returns, which is a defect.
	/// </exception>
	private IActionResult MapTokenCredentialsError(Result result) =>
		result.ErrorType switch
		{
			ResultError.Invalid => BadRequest(TokenErrorResponse.InvalidRequest),
			ResultError.Unauthorized => InvalidClient(usedBasicHeader: true),
			_ => throw new InvalidOperationException(
				$"The client credential reader returned the unexpected error category {result.ErrorType}.")
		};

	/// <summary>
	///		Maps a failed token handler result to its RFC 6749 section 5.2 response:
	///		a client failure is 401 <c>invalid_client</c>, and a grant failure is 400
	///		<c>invalid_grant</c> carrying the handler's text as <c>error_description</c>.
	/// </summary>
	/// <param name="result">
	///		The failed result returned by the exchange or rotation handler.
	/// </param>
	/// <param name="usedBasicHeader">
	///		Whether the request authenticated through the <c>Authorization</c> header, which adds the
	///		Basic challenge to a 401.
	/// </param>
	/// <returns>
	///		The 400 or 401 response carrying a <see cref="TokenErrorResponse"/>.
	/// </returns>
	/// <exception cref="InvalidOperationException">
	///		Thrown when the result carries a category the token handlers never return, which is a defect.
	/// </exception>
	private IActionResult MapTokenGrantError(
		Result result,
		bool usedBasicHeader) =>
		result.ErrorType switch
		{
			ResultError.Invalid => BadRequest(TokenErrorResponse.InvalidGrant(result.Error)),
			ResultError.Unauthorized => InvalidClient(usedBasicHeader),
			_ => throw new InvalidOperationException(
				$"A token handler returned the unexpected error category {result.ErrorType}.")
		};

	/// <summary>
	///		Answers 401 <c>invalid_client</c>, adding a <c>WWW-Authenticate</c> challenge with the
	///		<c>Basic</c> scheme when the request authenticated through the <c>Authorization</c> header
	///		(RFC 6749 section 5.2).
	/// </summary>
	/// <param name="usedBasicHeader">
	///		Whether the request authenticated through the <c>Authorization</c> header.
	/// </param>
	/// <returns>
	///		The 401 response carrying the <c>invalid_client</c> <see cref="TokenErrorResponse"/>.
	/// </returns>
	private IActionResult InvalidClient(bool usedBasicHeader)
	{
		if (usedBasicHeader)
		{
			Response.Headers.WWWAuthenticate = BasicChallenge;
		}

		return Unauthorized(TokenErrorResponse.InvalidClient);
	}

	private string BuildConsentUrl(AuthorizeResponse validated)
	{
		var pairs = new List<KeyValuePair<string, StringValues>>
		{
			new("client_id", validated.OAuthClientId),
			new("redirect_uri", validated.RedirectUri),
			new("scope", string.Join(" ", validated.RequestedScopes)),
			new("state", validated.State),
			new("code_challenge", validated.CodeChallenge),
			new("code_challenge_method", validated.CodeChallengeMethod),
		};

		if (!string.IsNullOrEmpty(validated.Nonce))
		{
			pairs.Add(new KeyValuePair<string, StringValues>("nonce", validated.Nonce));
		}

		return $"{_clientBaseUrl}/consent{QueryString.Create(pairs)}";
	}

	private static string BuildCodeRedirectUrl(
		string redirectUri,
		string code,
		string state)
	{
		return QueryHelpers.AddQueryString(
			redirectUri,
			[
				new KeyValuePair<string, string?>("code", code),
				new KeyValuePair<string, string?>("state", state),
			]);
	}
}
