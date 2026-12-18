<!-- frozen: 20261217-1859-integration-readiness, Gate 2 -->

# C1 — `POST /api/users/logout` requires `X-Requested-With`

Between T3 (implements, `src/DMAuth.Web/Users/UserController.cs`) and T4 (calls, `src/DMAuth.Client/src/api/authApi.ts`).
Markdown fallback: an HTTP endpoint shared by a C# server and a TypeScript client has no single compilable interface form.

## O1. `POST /api/users/logout`

| Item | Value |
|---|---|
| Authentication | session cookie `dm_auth_session` (cookie scheme) |
| Request body | none |
| Required request header | `X-Requested-With: XMLHttpRequest` (exactly one value, equal ordinally to `XMLHttpRequest`) |
| Guard | `[RequireXRequestedWithHeader]` (declared at `src/DMAuth.Web/Common/Csrf/RequireXRequestedWithHeaderAttribute.cs`), the same guard as `POST /api/clients/{id}/deactivate` and `/reactivate` |

### Responses

| Condition | Status | Body | Effect |
|---|---|---|---|
| Signed in, header present and valid | 204 No Content | none | Session ended: `Set-Cookie` expires `dm_auth_session` |
| Signed in, header missing or invalid | 400 Bad Request | `{"message": "The X-Requested-With header is missing or invalid."}` | Action does not run; session stays valid |
| Not signed in (header present or not) | 401 Unauthorized | not specified | none |

### Ordering

Authentication runs before the guard, so a request with no session answers 401 whatever its headers; the guard runs before the action, so a 400 never ends the session.

### Error-case provenance

The 400 message is the literal at `RequireXRequestedWithHeaderAttribute.cs:22`, asserted at `tests/DMAuth.Tests.Integration/Clients/DeactivateClientTests.cs:197`. The "invalid" inputs (a value other than `XMLHttpRequest`, or two values) are read from `RequireXRequestedWithHeaderAttribute.cs:36-40`, not run; T3's criteria exercise only the missing-header input.

## Client side (consumer, T4)

`authApi.logout()` posts through the shared `apiClient` with no body and a request config carrying the header, in the form `clientApi.ts` already uses for deactivate and reactivate: `headers: { 'X-Requested-With': 'XMLHttpRequest' }`. The return type stays `Promise` of the `apiClient.post<void>` response.

## Shared declarations

None to import: the header name and value are a wire literal on both sides. The server's value is the private constant `RequiredHeaderValue` in the attribute file above; the client writes the literal string, as `src/DMAuth.Client/src/api/clientApi.ts` does today. Neither task declares a new shared constant.
