<!-- frozen: 20261203-2235-oauth-error-responses, Gate 2 -->

# OAuth error responses

Declarations only. Line citations are at `77a42e7`. Response bodies quoted as "measured" were
read from a scratch copy of `77a42e7` under `IntegrationTestFactory` during decomposition.

## 1. Client-id rule of the eight Features/Auth validators (defined by T1; consumed by T2)

The eight validators and the property whose rule chain carries `StartsWith(prefix, ...)`:

| Validator (src/DMAuth.Application/Features/Auth/...) | Request type | Property |
| --- | --- | --- |
| Authorize/AuthorizeValidator.cs:25 | AuthorizeCommand | ClientId |
| DenyConsent/DenyConsentValidator.cs:25 | DenyConsentCommand | OAuthClientId |
| ExchangeToken/ExchangeTokenValidator.cs:34 | ExchangeTokenCommand | ClientId |
| GetAuthorizationDetails/GetAuthorizationDetailsValidator.cs:29 | GetAuthorizationDetailsQuery | OAuthClientId |
| GetConsentClient/GetConsentClientValidator.cs:26 | GetConsentClientQuery | OAuthClientId |
| GrantConsent/GrantConsentValidator.cs:25 | GrantConsentCommand | OAuthClientId |
| RevokeToken/RevokeTokenValidator.cs:26 | RevokeTokenCommand | ClientId |
| RotateToken/RotateTokenValidator.cs:25 | RotateTokenCommand | ClientId |

Guarantees after T1, for each validator above, with `OAuthSettings.ClientIdPrefix` as the prefix:

- `Validate` never throws for a null property value.
- Property value `null` or `""`: the result holds exactly one `ValidationFailure` whose
  `PropertyName` is the property, with `ErrorCode` `"NotEmptyValidator"`. No prefix failure is
  added for that value.
- For `ClientId` properties that message is `'Client Id' must not be empty.` (FluentValidation
  12.1.1 default; measured at `/connect/revoke` and `/connect/token` at `77a42e7`, where it was
  followed by a second message, `client_id must begin with 'dmauth_'.`).
- A non-empty value that does not start with the prefix: exactly one failure on the property, with
  message `client_id must begin with '<prefix>'.` (unchanged from `77a42e7`).
- Rule order within each validator is unchanged, so `ValidationException.Errors` lists failures in
  the order the rules are declared. In `RevokeTokenValidator` the `ClientId` rule precedes the
  `Token` rule (`RevokeTokenValidator.cs:22` and `:29`).

## 2. Endpoint responses (defined by T2; a response specification, not contract operations — external OAuth clients call these endpoints, and T2's criteria pin every row over HTTP)

### 2.1 Body

An error body is a JSON object (`Content-Type: application/json`) with member `error` always and
member `error_description` only where the tables below show one. It has no other member: never
`message`, never `errors`, never `error_description: null`. The type that serializes it is
`DMAuth.Web.Auth.TokenEndpoint.TokenErrorResponse` (src/DMAuth.Web/Auth/TokenEndpoint/TokenErrorResponse.cs,
owned by T2).

### 2.2 `error_description` for a validation failure

The `ErrorMessage` of every failure in the thrown `FluentValidation.ValidationException.Errors`,
in the order that sequence yields them, joined with a single space (U+0020). The messages are
written verbatim, without truncation, de-duplication or added punctuation.

### 2.3 `POST /connect/token`

Checks run in this order; the first failure answers. Rows 1-5 are unchanged from `77a42e7`.

| # | Failure | Status | Body | Headers |
| --- | --- | --- | --- | --- |
| 1 | Credential reader `Invalid` (form secret with a Basic header; Basic and form client ids differ) | 400 | `{"error":"invalid_request"}` | |
| 2 | Credential reader `Unauthorized` (undecodable Basic header) | 401 | `{"error":"invalid_client"}` | `WWW-Authenticate: Basic realm="DMAuth", charset="UTF-8"` |
| 3 | `grant_type` missing or empty | 400 | `{"error":"invalid_request"}` | |
| 4 | `grant_type` other than `authorization_code` or `refresh_token` | 400 | `{"error":"unsupported_grant_type"}` | |
| 5 | Handler `Unauthorized` / handler `Invalid` | 401 / 400 | `{"error":"invalid_client"}` / `{"error":"invalid_grant","error_description":<Error>}` | Basic challenge on the 401 when the Basic header was used |
| 6 | **New:** `ValidationException` from the mediator pipeline, on either grant (dispatch sites `AuthController.cs:352` and `:375`) | 400 | `{"error":"invalid_request","error_description":<2.2>}` | |

Every response of this action keeps `Cache-Control: no-store` (the `[ResponseCache]` at
`AuthController.cs:323`; measured on a validation 400 at `77a42e7`: `Cache-Control: no-store,
no-cache` and `Pragma: no-cache`).

### 2.4 `POST /connect/revoke`

Checks run in this order: credential reader, then the pipeline's validators, then the handler.
The handler's only failure is `Unauthorized` with Error `"invalid_client"`
(`RevokeTokenHandler.cs:55`).

| # | Failure | Status | Body | Headers |
| --- | --- | --- | --- | --- |
| 1 | Credential reader `Invalid` | 400 | `{"error":"invalid_request"}` | |
| 2 | Credential reader `Unauthorized` (undecodable Basic header) | 401 | `{"error":"invalid_client"}` | `WWW-Authenticate: Basic realm="DMAuth", charset="UTF-8"` |
| 3 | `ValidationException` from the mediator pipeline (dispatch site `AuthController.cs:421`) | 400 | `{"error":"invalid_request","error_description":<2.2>}` | |
| 4 | Handler `Unauthorized` (unknown or inactive client, missing or wrong confidential secret) | 401 | `{"error":"invalid_client"}` | Basic challenge only when the client authenticated with the Basic header; none for form credentials |
| 5 | Handler result of any other failed category | — | a defect: `InvalidOperationException`, answered by the exception middleware as 500 | |

At `77a42e7` rows 1, 2 and 4 answered `{"message":"invalid_request"}` / `{"message":"invalid_client"}`
(`MapClientAuthenticationError`, `AuthController.cs:471`, via `ApiControllerBase.MapError`), and
row 3 answered `{"message":"One or more validation errors occurred.","errors":{...}}`. Status codes
and the Basic challenge rule do not change. No cache header is added to this action.

### 2.5 Not covered (unchanged)

- A `DomainException` or any other exception at either action keeps `ExceptionHandlingMiddleware`'s
  response (`ExceptionHandlingMiddleware.cs:62` and `:78`).
- Every other endpoint, including every other `AuthController` action, keeps the middleware's
  validation body `{"message":"One or more validation errors occurred.","errors":{<property>:[<message>...]}}`
  (`ExceptionHandlingMiddleware.cs:33-60`). `ExceptionHandlingMiddleware.cs` is not changed.
