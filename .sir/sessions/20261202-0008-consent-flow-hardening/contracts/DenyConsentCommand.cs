// frozen: 20261202-0008-consent-flow-hardening, Gate 2
//
// Boundary T1 (Application feature) -> T2 (Web controller).
// Source home: src/DMAuth.Application/Features/Auth/DenyConsent/DenyConsentCommand.cs, owned by T1.
// T2 imports that file; it never re-declares this record.
//
// Dispatched through IMediator, so the validation pipeline runs DenyConsentValidator first:
//   - OAuthClientId empty, or not starting with OAuthSettings.ClientIdPrefix (ordinal)
//   - RedirectUri empty
//   - State empty
//   -> FluentValidation.ValidationException (the pipeline's existing behaviour), which
//      ExceptionHandlingMiddleware maps to 400 { message, errors }. The handler does not run.
//
// DenyConsentHandler returns DMAuth.Application.Common.Results.Result:
//   - no client with OAuthClientId                  -> Result.NotFound   (ResultError.NotFound)
//   - client found, IsActive == false               -> Result.Forbidden  (ResultError.Forbidden)
//   - RedirectUri not in client.RedirectUris, compared as an exact ordinal string match,
//     the same rule GrantConsentHandler and AuthorizeHandler apply (no parsing, no
//     normalisation: a malformed URI, a trailing-slash or a case variant is "not registered")
//                                                   -> Result.Invalid    (ResultError.Invalid)
//   - otherwise                                     -> Result.Success()
// Checks run in the order listed; the first failure is returned.
// The handler writes nothing: no consent row, no authorization code, no SaveChangesAsync.
// It never throws for any of the cases above.

using DMAuth.Application.Common.Results;
using MediatR;

namespace DMAuth.Application.Features.Auth.DenyConsent;

public record DenyConsentCommand(
	string OAuthClientId,
	string RedirectUri,
	string State)
		: IRequest<Result>;
