# Coverage

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| D3a code grant accepts Basic, no form id or secret | T1, T5 | covered | met: T1 23/23, T5 23/23 |
| D3b refresh grant accepts Basic | T1, T5 | covered | met: T1 23/23, T5 23/23 |
| D3c Basic halves URL-decoded (RFC 6749 §2.3.1) | T1, T5 | covered | met: T1 23/23, T5 23/23 |
| D3d header and form credentials together → 400 invalid_request | T1, T5 | covered | met: T1 23/23, T5 23/23 |
| D3e wrong or malformed Basic → 401 invalid_client with Basic challenge | T1, T5 | covered | met: T1 23/23, T5 23/23 |
| D3f client_secret_post and public clients unchanged | T5 | covered | met: T5 23/23 |
| D4a token_endpoint_auth_methods_supported lists three values | T1, T4 | covered | met: T1 23/23, T4 5/5 |
| D4b revocation_endpoint_auth_methods_supported advertised | T1, T4 | covered | met: T1 23/23, T4 5/5 |
| D5a revoke authenticates by form or Basic; public client by client_id | T1, T5 | covered | met: T1 23/23, T5 23/23 |
| D5b revoke only the client's own token, else 200 and token usable | T1, T5 | covered | met: T1 23/23, T5 23/23 |
| D5c failed client auth at revoke → 401 invalid_client | T1, T5 | covered | met: T1 23/23, T5 23/23 |
| D5d one shared credential-reading path | T5 | covered | met: T5 23/23 |
| D6a rotation refuses inactive user | T2 | covered | met: T2 12/12 |
| D6b exchange refuses inactive user, with or without openid, before the code is used | T2 | covered | met: T2 12/12 |
| D7 password change revokes refresh tokens; refused change revokes nothing | T3, T1 | covered | met: T3 11/11 (criterion 8 as amended by A1), T1 23/23 |
| D8 each fix shown failing without it | T1, T2, T3, T5 | covered | met: T1 23/23, T2 12/12, T3 11/11, T5 23/23 |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| Credential resolution R1–R5 (token and revoke) | T5 | T1 | covered | applied: `ClientCredentialReader.ReadAsync`, called from src/DMAuth.Web/Auth/AuthController.cs:283 (token) and :349 (revoke) |
| `POST /connect/token` with Basic, both grants | T5 | T1 | covered | applied: `[HttpPost("token")]` at src/DMAuth.Web/Auth/AuthController.cs:272 |
| `POST /connect/revoke` V1–V6 | T5 | T1 | covered | applied: `[HttpPost("revoke")]` at src/DMAuth.Web/Auth/AuthController.cs:340, RevokeTokenHandler and RevokeTokenValidator |
| `WWW-Authenticate` rule | T5 | T1 | covered | applied: `MapClientAuthenticationError` in src/DMAuth.Web/Auth/AuthController.cs (doc at :408) |
| Discovery `token_endpoint_auth_methods_supported` | T4 | T1 | covered | applied: src/DMAuth.Web/Discovery/DiscoveryController.cs:40 |
| Discovery `revocation_endpoint_auth_methods_supported` | T4 | T1 | covered | applied: src/DMAuth.Web/Discovery/DiscoveryController.cs:41 |
| Change-password revocation effect | T3 | T1 | covered | applied: `RevokeByUserAsync` called at src/DMAuth.Application/Features/Users/ChangePassword/ChangeUserPasswordHandler.cs:48 |
