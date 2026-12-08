# Coverage

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| 1. Pre-change unused code rejected: 400 `invalid_grant`, `Authorization code has been revoked.` | T3, T2, T1 | covered | met: T3 9/9, T2 14/14, T1 26/26 |
| 2. Revoked code revokes no family and saves nothing | T2 | covered | met: T2 14/14 |
| 3. Password, refresh-token and code revocation persist together or not at all | T1, T2 | covered | met: T1 26/26, T2 14/14 |
| 4. Used code not revoked; replay path unchanged | T1, T2 | covered | met: T1 26/26, T2 14/14 |
| 5. Expired code still answers expiry | T2 | covered | met: T2 14/14 |
| 6. Other users' codes untouched | T1, T3 | covered | met: T1 26/26, T3 9/9 |
| 7. Failed password change revokes no codes | T2, T3 | covered | met: T2 14/14, T3 9/9 |
| 8. Exchange racing a password change cannot succeed | T1, T3 | covered | met: T1 26/26, T3 9/9 |
| 9. Generated, reversible, shape-only `RevokedAt` migration matching the model | T1 | covered | met: T1 26/26 |
| 10. Build 0 warnings/0 errors; unit and integration suites Failed: 0 | T1, T2, T3 | covered | met: T1 26/26, T2 14/14, T3 9/9 |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| O1 `AuthorizationCode.RevokedAt` | T1 | T2 | covered; predicted called | called: `src/DMAuth.Application/Features/Auth/ExchangeToken/ExchangeTokenHandler.cs:104` (absent at 46e3218); prediction confirmed |
| O2 `AuthorizationCode.Revoke()` | T1 | T2 | covered; predicted called | called: `src/DMAuth.Infrastructure/Persistence/DmAuthDbContext.cs:218`, the in-memory commit path, found by the whole-repository fallback because the file shares the definition's task (absent at 46e3218; the `token.Revoke()` hits are `RefreshToken.Revoke`); prediction confirmed |
| O3 `IAuthorizationCodeRepository.RevokeUnusedByUserAsync` | T1 | T2 | covered; predicted called | called: `src/DMAuth.Application/Features/Users/ChangePassword/ChangeUserPasswordHandler.cs:54` (absent at 46e3218); prediction confirmed |
| O4 token-endpoint answer for a revoked code | T2 | T3 | covered | applied: the revoked branch at `src/DMAuth.Application/Features/Auth/ExchangeToken/ExchangeTokenHandler.cs:104` |
| O5 `ChangeUserPasswordHandler` revocation | T2 | T3 | covered | applied: `src/DMAuth.Application/Features/Users/ChangePassword/ChangeUserPasswordHandler.cs:54`, staged before the single save |
