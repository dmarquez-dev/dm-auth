# Coverage

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| D1 Unknown-email login runs one `Verify` against a once-computed dummy hash at the same work factor; response unchanged | T1 | covered | met: T1 15/15 met (`reviews/T1.md`) |
| D2 Known-email login still runs one `Verify`, against the stored hash | T1 | covered | met: T1 15/15 met (`reviews/T1.md`) |
| D3 One email limited across addresses: account limit 2, third login from a third address is 429 | T2, T3 | covered | met: T2 14/14 met, T3 17/17 met (`reviews/T2.md`, `reviews/T3.md`) |
| D4 Account key folds case and surrounding white space; different emails keep separate windows | T2, T3 | covered | met: T2 14/14 met, T3 17/17 met |
| D5 Every attempt counts, successful or not | T2, T3 | covered | met: T2 14/14 met, T3 17/17 met |
| D6 Account 429: whole-seconds `Retry-After` as the per-IP 429's, empty body, CORS header for an allowed origin | T2, T3 | covered | met: T2 14/14 met, T3 17/17 met (T3 criterion 8 as amended by A1) |
| D7 `RateLimiting:LoginAccount` settings (10, 900), start-up fails below 1 | T2, T3 | covered | met: T2 14/14 met, T3 17/17 met |
| D8 Per-IP `Login` policy and other endpoints' limits unchanged | T2, T3 | covered | met: T2 14/14 met, T3 17/17 met |
| D9 Build 0 warnings 0 errors; unit and integration Failed: 0 with flake handling | T1, T2, T3 | covered | met: T1 15/15, T2 14/14, T3 17/17 met |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| C1 O1 `RateLimitingSettings.LoginAccount` | T2 | T3 | covered; predicted `called` | called: `src/DMAuth.Web/Program.cs:118` (validation set) and `src/DMAuth.Web/Common/RateLimiting/LoginAccountRateLimitFilter.cs:31` (limiter construction), both absent at f0ff5f8, found by the whole-repository search at 52481f0; prediction confirmed |
| C1 O2 `LoginAccountRateLimitFilter` on `POST /api/users/login` | T2 | T3 | covered; predicted `called` | called: `src/DMAuth.Web/Users/UserController.cs:74` (`[ServiceFilter<LoginAccountRateLimitFilter>]` on `LoginAsync`), absent at f0ff5f8, found by the whole-repository search at 52481f0; prediction confirmed |
