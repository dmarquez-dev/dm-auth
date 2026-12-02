<!-- frozen: 20261202-1809-token-client-auth, Gate 2 -->

# HTTP contract: client authentication on the token and revocation endpoints

The boundary between the test task that writes the integration tests first (T1) and the tasks
that make them pass (T3 change-password revocation, T4 discovery, T5 token and revocation
endpoints). Declarations only. Every response body named below is the shape the Web layer
already produces through `ApiControllerBase.MapError`: a JSON object `{ "message": <string> }`.

## Terms

- **Basic header**: an `Authorization` request header whose scheme is `Basic`, compared
  case-insensitively. An `Authorization` header with any other scheme is not a Basic header and
  is ignored by client authentication.
- **Basic credentials**: the Basic header's parameter, base64-decoded to UTF-8, split at the
  **first** `:` into an encoded client id and an encoded secret, each then decoded as
  `application/x-www-form-urlencoded` (`+` is a space, `%XX` is a byte), per RFC 6749 §2.3.1.
- **Form secret**: a non-empty `client_secret` form field.
- **Form client id**: a non-empty `client_id` form field.

## Credential resolution (identical on `POST /connect/token` and `POST /connect/revoke`)

Evaluated before any command is dispatched, in this order:

| # | Request | Outcome |
|---|---|---|
| R1 | Basic header **and** form secret | `400`, body `{ "message": "invalid_request" }`. RFC 6749 §2.3 (a client MUST NOT use more than one authentication method per request) and §5.2 (`invalid_request`: the request utilizes more than one mechanism for authenticating the client). |
| R2 | Basic header that cannot be decoded: parameter not valid base64, decoded text contains no `:`, or the decoded client id is empty | `401`, body `{ "message": "invalid_client" }`, `WWW-Authenticate` header whose scheme is `Basic`. Never an unhandled exception and never a 500. |
| R3 | Basic header, form client id present and not ordinally equal to the Basic client id | `400`, body `{ "message": "invalid_request" }` |
| R4 | Basic header otherwise | client id and secret are the Basic credentials (`client_secret_basic`) |
| R5 | No Basic header | client id is the form `client_id` (empty when absent); secret is the form `client_secret` or null (`client_secret_post`, or `none` for a public client) |

A form client id equal to the Basic client id (R4) is accepted, because common client libraries
send both.

**`WWW-Authenticate` rule.** Every `401` answered to a request that carried a Basic header
(R2, and any later `invalid_client` below) carries a `WWW-Authenticate` response header whose
scheme is `Basic` (parameters such as `realm` are free). RFC 6749 §5.2: when the client attempted
to authenticate via the `Authorization` header, the server MUST respond 401 and include
`WWW-Authenticate` matching the scheme used. A `401` to a request without a Basic header is not
required to carry it.

## `POST /connect/token` (both `grant_type=authorization_code` and `grant_type=refresh_token`)

- Content type stays `application/x-www-form-urlencoded`; every response keeps `Cache-Control: no-store`.
- A request with no form `client_id` and a valid Basic header is **not** rejected by model
  binding: the `client_id` form field is optional at the binding layer.
- After resolution, the resolved client id and secret are what the existing commands receive,
  so every outcome after resolution is the existing one: unknown client `404`; inactive client
  `403`; confidential client whose secret is missing or wrong `401` `{ "message": "invalid_client" }`
  (plus `WWW-Authenticate: Basic…` when a Basic header was sent); public client with no secret
  proceeds; empty resolved client id `400` (validator).
- `client_secret_post` and public-client (`client_id` only, PKCE) requests behave exactly as at
  base `229f014`.
- Correct Basic credentials for a confidential client with no form secret: `200` with
  `access_token` (code grant) or `access_token` and `refresh_token` (refresh grant).

## `POST /connect/revoke`

Form fields: `token` (required), `client_id`, `client_secret`; `token_type_hint` is ignored.
Credential resolution as above, then:

| # | Condition | Outcome |
|---|---|---|
| V1 | `token` missing or empty, or resolved client id empty, or client id lacking the configured prefix | `400` (validation; unchanged shape) |
| V2 | no client with the resolved client id | `401` `{ "message": "invalid_client" }` |
| V3 | client inactive | `401` `{ "message": "invalid_client" }` |
| V4 | confidential client, secret missing or not verified | `401` `{ "message": "invalid_client" }`, token untouched |
| V5 | client authenticated; token unknown, already revoked, or issued to a different client (`token.ClientId != client.Id`) | `200`, empty body, no token changes state |
| V6 | client authenticated; token active and issued to this client | `200`, empty body, token revoked |

V2–V4 also carry `WWW-Authenticate: Basic…` when a Basic header was sent. Revocation is
idempotent: repeating V6 answers `200` (it becomes V5). Basis: RFC 7009 §2.1 (the server
authenticates the client and verifies the token was issued to it) and §2.2 (an invalid token
still answers 200); §2.2.1 defers client-authentication errors to RFC 6749 §5.2.

## `GET /.well-known/openid-configuration`

- `token_endpoint_auth_methods_supported`: exactly the set `none`, `client_secret_post`, `client_secret_basic`.
- `revocation_endpoint_auth_methods_supported` (new member): exactly the set `none`,
  `client_secret_post`, `client_secret_basic`. Advertised because RFC 8414 §2 defines its
  default when omitted as `client_secret_basic` alone, which would misdescribe the endpoint.
- Every other member unchanged.

## `POST /api/users/me/change-password` (observable effect only)

After a `204`, every refresh token issued to that user before the change is revoked: presenting
one at `POST /connect/token` with `grant_type=refresh_token` answers `401`. A failed change
(`401` wrong current password, `400` policy) revokes nothing.
