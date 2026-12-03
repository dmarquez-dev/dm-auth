# Coverage

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| DoD1 racing exchanges: one winner, loser 400 invalid_grant "already been used", family revoked | T2, T3, T4, T5, T6 | covered | met: T2 18/18 met (criterion 9 amended, A2), T3 8/8, T4 16/16, T5 11/11, T6 10/10 |
| DoD2 racing rotations: one winner, loser 400 invalid_grant "already been used", family revoked | T2, T3, T4, T5, T6 | covered | met: T2 18/18 met (A2), T3 8/8, T4 16/16, T5 11/11, T6 10/10 |
| DoD3 concurrency tokens plus migration AddSingleUseConcurrencyTokens | T3 | covered | met: T3 8/8 met |
| DoD4 revoke racing a rotation answers 200, never 500 | T2, T5 | covered | met: T2 18/18 met (A2), T5 11/11 |
| DoD5 RevokeByUserAsync set-based in the password change's save | T4, T2, T6 | covered | met: T4 16/16 met, T2 18/18 (A2), T6 10/10 |
| DoD6 RevokeByTokenFamilyAsync same treatment | T4 | covered | met: T4 16/16 met |
| DoD7 ChangeUserPasswordTests pass (expected status at :94 moves to 400), handler unchanged | T2, T4, T6 | covered | met: T2 18/18 met (A2), T4 16/16, T6 10/10 |
| DoD8 S256 challenge exactly 43 base64url characters, message fixed | T1 | covered | met: T1 14/14 met (criterion 13 after revision round 1) |
| DoD9 code_verifier 43-128 unreserved characters | T1 | covered | met: T1 14/14 met |
| DoD10 each fix shown failing first | T1, T2, T4, T5, T6 | covered | met: T1 14/14 met, T2 18/18 (A2), T4 16/16, T5 11/11, T6 10/10 |
| DoD11 unit suite and named integration classes pass | T1, T3, T4, T5, T6 | covered | met: T1 14/14 met, T3 8/8, T4 16/16, T5 11/11, T6 10/10 |
| DoD12 every grant failure at /connect/token answers 400 invalid_grant with error_description | T5, T6, T2 | covered | met: T5 11/11 met, T6 10/10, T2 18/18 (A2) |
| DoD13 client failures answer 401 {"error":"invalid_client"}, Basic rule kept | T5, T6, T2 | covered | met: T5 11/11 met, T6 10/10, T2 18/18 (A2) |
| DoD14 malformed credentials or missing grant_type 400 invalid_request; unknown grant_type 400 unsupported_grant_type | T6, T2 | covered | met: T6 10/10 met, T2 18/18 (A2) |
| DoD15 revoke and other endpoints, validator and domain failures keep their bodies | T6, T2 | covered | met: T6 10/10 met, T2 18/18 (A2) |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| IUnitOfWork.TrySaveChangesAsync | T4 | T5 | covered; predicted called | called: ExchangeTokenHandler.cs:162, RotateTokenHandler.cs:116, RevokeTokenHandler.cs:74 (`git grep -nw` at 4a2eea9); prediction confirmed |
| IUnitOfWork.SaveChangesAsync (amended semantics) | T4 | T5; existing ChangeUserPasswordHandler | covered; predicted called | called (pre-existing): ExchangeTokenHandler.cs:201 and RotateTokenHandler.cs:156 (both files call it at f525a6f); prediction confirmed |
| IRefreshTokenRepository.RevokeByTokenFamilyAsync | T4 | T5 | covered; predicted called | called (pre-existing): ExchangeTokenHandler.cs:197, RotateTokenHandler.cs:152 (both call it at f525a6f, :93 and :70); prediction confirmed |
| IRefreshTokenRepository.RevokeByUserAsync | T4 | existing ChangeUserPasswordHandler.cs:48 (no task owns it; T2 exercises it over HTTP) | covered; predicted called | called (pre-existing): ChangeUserPasswordHandler.cs:48, found by the whole-repository search (the session diff holds only its T4 definition sites), present at f525a6f:48; prediction confirmed |
