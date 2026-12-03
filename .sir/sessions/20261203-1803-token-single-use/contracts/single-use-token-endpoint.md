<!-- frozen: 20261203-1803-token-single-use, Gate 2 -->

# Single-use transitions: model and token-endpoint behaviour

Declarations only. Markdown because these are a persistence-model fact and HTTP-observable
responses, neither of which has a compilable form in this repository.

## 1. Model (owner T3; consumers T2, T4, T5)

| Entity | Property | EF Core configuration | Owning source file |
|---|---|---|---|
| `AuthorizationCode` | `UsedAt` (`DateTimeOffset?`) | `.IsConcurrencyToken()` | `src/DMAuth.Infrastructure/Persistence/Configurations/AuthorizationCodeConfiguration.cs` |
| `RefreshToken` | `RevokedAt` (`DateTimeOffset?`) | `.IsConcurrencyToken()` | `src/DMAuth.Infrastructure/Persistence/Configurations/RefreshTokenConfiguration.cs` |

- No column, index or type changes. The migration that records the change in the model snapshot is
  named `AddSingleUseConcurrencyTokens` and has empty `Up` and `Down`.
- Effect consumers may rely on: an `UPDATE` that EF Core issues for a tracked entity of either type
  includes the property's original value in its `WHERE`, so when another request changed that
  value after this context read it, the save fails with `DbUpdateConcurrencyException`; on SQL
  Server and SQLite the failed save's transaction commits nothing. On the EF Core in-memory provider
  the check also fires, but a failed save is **not** atomic: entries processed before the failing
  update stay written (measured in spec: an `Added` refresh token from the losing save remained).
- Bulk updates (`ExecuteUpdateAsync`) perform no concurrency check.

## 2. Unit of work and repository (owner T4)

Declared in `contracts/IUnitOfWork.cs` and `contracts/IRefreshTokenRepository.cs`.


## 3. Token endpoint errors (RFC 6749 section 5.2) and races

Owners: T5 (handler results, section 3.2), T6 (HTTP mapping, sections 3.1 and 3.3). Consumer: T2.

### 3.1 Error response shape at `POST /connect/token`

Every error the token action itself produces is a JSON object with these members and no others:

| Member | Type | Presence |
|---|---|---|
| `error` | string, one of `invalid_request`, `invalid_client`, `invalid_grant`, `unsupported_grant_type` | always |
| `error_description` | string | present for `invalid_grant` only; omitted otherwise |

Every such response keeps `Cache-Control: no-store` (the action's existing `ResponseCache(NoStore = true)`).

| Source of the failure | Status | Body |
|---|---|---|
| `ClientCredentialReader.ReadAsync` returns `ResultError.Invalid` (credentials in both header and form, or a form client_id that differs from the Basic one) | `400` | `{"error":"invalid_request"}` |
| `ClientCredentialReader.ReadAsync` returns `ResultError.Unauthorized` (undecodable Basic header) | `401` | `{"error":"invalid_client"}`, plus `WWW-Authenticate: Basic` |
| `grant_type` absent or empty | `400` | `{"error":"invalid_request"}` |
| `grant_type` present and neither `authorization_code` nor `refresh_token` | `400` | `{"error":"unsupported_grant_type"}` |
| A token handler returns `ResultError.Unauthorized` | `401` | `{"error":"invalid_client"}`, plus `WWW-Authenticate: Basic` when the request authenticated with a Basic header (unchanged rule) |
| A token handler returns `ResultError.Invalid` | `400` | `{"error":"invalid_grant","error_description":"<the result's Error text>"}` |

Checks run in this order: credentials read, then `grant_type`, then dispatch to a handler.

Not covered by this shape, unchanged by this session:
- A `FluentValidation` failure (for example a missing `code`, a `client_id` with the wrong prefix,
  a `code_verifier` that fails `CodeVerifierPolicy`) is still thrown as `ValidationException` and
  answered by `ExceptionHandlingMiddleware` with `400 {"message":"One or more validation errors occurred.","errors":{...}}`.
- A `DomainException` is still answered by the middleware with `400 {"message":"..."}`.
- `POST /connect/revoke` and every other endpoint keep `ApiControllerBase.MapError`'s `{"message":...}` bodies.

### 3.2 Token handler results

`ExchangeTokenHandler` and `RotateTokenHandler` return only `ResultError.Unauthorized` with Error
`"invalid_client"` for a client failure and `ResultError.Invalid` for every grant failure; they
return no `NotFound` and no `Forbidden`.

| Handler | Condition | ResultError | Error text (becomes `error_description`) |
|---|---|---|---|
| both | no client with the client_id | `Unauthorized` | `invalid_client` |
| both | client inactive | `Unauthorized` | `invalid_client` |
| both | confidential client secret missing or wrong | `Unauthorized` | `invalid_client` |
| Exchange | no code with that hash | `Invalid` | `Authorization code is invalid.` |
| Exchange | code issued to another client | `Invalid` | `Authorization code was issued to another client.` |
| Exchange | redirect_uri differs from the authorization request | `Invalid` | `redirect_uri does not match the original authorization request.` |
| Exchange | code expired | `Invalid` | `Authorization code has expired.` |
| Exchange | code already used, or the exchange lost a race (3.3) | `Invalid` | `Authorization code has already been used.` |
| Exchange | code_verifier does not hash to the code_challenge | `Invalid` | `code_verifier does not match code_challenge.` |
| Exchange | the code's user is missing or inactive | `Invalid` | `The user this authorization code was issued to is not available.` |
| Rotate | no refresh token with that hash | `Invalid` | `Refresh token is invalid.` |
| Rotate | token already revoked, or the rotation lost a race (3.3) | `Invalid` | `Refresh token has already been used.` |
| Rotate | token issued to another client | `Invalid` | `Refresh token was issued to another client.` |
| Rotate | token expired | `Invalid` | `Refresh token has expired.` |
| Rotate | the token's user is missing or inactive | `Invalid` | `The user this refresh token was issued to is not available.` |

`ExchangeTokenHandler`'s own `grant_type` check (`Invalid`, "grant_type must be 'authorization_code'.")
stays; it is unreachable over HTTP because the action answers `unsupported_grant_type` first.

The checks keep their f525a6f order, so which condition answers is unchanged where several hold.

### 3.3 Races

"Race" means two requests that both read the same code or refresh token before either commits.

| Grant | Winner | Loser | Loser: side effect |
|---|---|---|---|
| `authorization_code` | `200`, token response as today | `400 {"error":"invalid_grant","error_description":"Authorization code has already been used."}` | every non-revoked refresh token whose `FamilyId` equals the code's `Id` is revoked, including the one the winner received (RFC 6749 section 4.1.2) |
| `refresh_token` | `200`, token response as today | `400 {"error":"invalid_grant","error_description":"Refresh token has already been used."}` | every non-revoked refresh token in the presented token's family is revoked, including the one the winner received |

- The loser's response and side effect are identical to a sequential reuse of the same code or token.
- The loser never receives an access token, ID token or refresh token.
- The concurrency conflict never surfaces as `500`.

`POST /connect/revoke` racing a rotation of the same refresh token: the revoke answers `200`
whichever commits first (RFC 7009 section 2.2), with its f525a6f response unchanged. When the
rotation commits first, the revoke changes nothing further.

`POST /api/users/me/change-password` racing a rotation of one of the user's refresh tokens: the
password change answers `204` as today; no refresh token of the user that exists when the password
change commits remains un-revoked, including one a rotation inserted after the password change
started. A rotation that read its token before the password change committed and saves after it
loses as in the table above.

## Error cases summary

| Condition | Surface |
|---|---|
| Concurrency conflict on exchange or rotation save | `TrySaveChangesAsync` returns `false`; the handler stages the family revocation, saves, and returns the "already been used" `Invalid` result; HTTP `400 invalid_grant` |
| Concurrency conflict on revoke-endpoint save | `TrySaveChangesAsync` returns `false`; the handler answers success; HTTP `200` |
| Any grant failure at the token endpoint | handler `Invalid`; HTTP `400 invalid_grant` with `error_description` (3.1, 3.2) |
| Any client failure at the token endpoint | handler or reader `Unauthorized`; HTTP `401 {"error":"invalid_client"}` |
| Malformed credentials at the token endpoint | reader `Invalid`; HTTP `400 {"error":"invalid_request"}` |
| Missing or unsupported grant_type | HTTP `400` `invalid_request` or `unsupported_grant_type` (3.1) |
| Validator or domain-rule failure | unchanged: middleware `400 {"message":...}` |
| Any non-concurrency persistence failure | propagates as today (exception middleware) |
