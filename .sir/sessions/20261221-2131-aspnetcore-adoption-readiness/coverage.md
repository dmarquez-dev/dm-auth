# Coverage

**Definition of done**

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| 1. Concurrent requests: one grant, both 200 | T1 (c1) | covered | met |
| 2. Pre-refresh cookie at 29 s: 200, no second grant | T1 (c2) | covered | met |
| 3. Pre-refresh cookie at 30 s: new grant | T1 (c3) | covered | met |
| 4. Aborted waiting request does not end the shared refresh | T1 (c4) | covered | met |
| 5. Unavailable shared refresh reaches every waiter: 503, one grant | T1 (c5) | covered | met |
| 6. Refused refresh not held | T1 (c6) | covered | met |
| 7. No refresh token or client secret in the logs | T1 (c7) | covered | met |
| 8. SHA-256 key; held entry keeps no token | T1 (c8) | covered | met |
| 9. Missing expires_at refreshes | T1 (c9) | covered | met |
| 10. Unparsable expires_at refreshes | T1 (c10) | covered | met |
| 11. No expires_in saves expires_at 5 minutes ahead | T1 (c11) | covered | met |
| 12. Unreachable, default options: 503, cookie kept | T1 (c12) | covered | met |
| 13. Unreachable, API mode: 503, cookie kept | T1 (c13) | covered | met |
| 14. Timeout: 503, cookie kept | T1 (c14) | covered | met |
| 15. Status 500: 503, cookie kept | T1 (c15) | covered | met |
| 16. Malformed body: 503, cookie kept | T1 (c16) | covered | met |
| 17. Next request refreshes again | T1 (c17) | covered | met |
| 18. Refused with 401 ends the session | T1 (c18) | covered | met |
| 19. Refused with 400 ends the session (existing tests kept) | T1 (c19) | covered | met |
| 20. Refused in API mode: 401 ProblemDetails, cookie deleted | T1 (c20) | covered | met |
| 21. Anonymous endpoint during an unavailable refresh: unauthenticated, cookie kept | T1 (c21) | covered | met |
| 22. API mode, not signed in: 401 ProblemDetails | T1 (c22) | covered | met |
| 23. API mode, forbidden: 403 ProblemDetails | T1 (c23) | covered | met |
| 24. API mode: /auth/login still signs in | T1 (c24) | covered | met |
| 25. API mode off by default (existing tests kept) | T1 (c25) | covered | met |
| 26. SessionCookieName renames the cookie | T1 (c26) | covered | met |
| 27. Null or empty SessionCookieName keeps the default | T1 (c27, c28) | covered | met |
| 28. Invalid SessionCookieName fails startup | T1 (c29) | covered | met |
| 29. RequireSecureCookies: correlation and nonce Secure over http | T1 (c30) | covered | met |
| 30. RequireSecureCookies: session cookie Always | T1 (c31) | covered | met |
| 31. Denied sign-in redirects to an absolute URI | T1 (c32) | covered | met |
| 32. Failed sign-in redirects to a local path | T1 (c33) | covered | met |
| 33. Without the setting, no redirect | T1 (c34) | covered | met |
| 34. Invalid SignInFailureRedirectUri fails startup | T1 (c35) | covered | met |
| 35. Release build 0 warnings, 0 errors | T1 (c36), T2 (c9) | covered | met |
| 36. dotnet test exits 0; existing package tests kept | T1 (c37, c38), T2 (c10) | covered | met |
| 37. Comments and XML docs describe 0.3.0 | T1 (c39, c40) | covered | met |
| 38. Project conventions | T1 (c41-c46, c48) | covered | met |
| 39. Public surface changes only as C1 says | T1 (c47) | covered | met |
| 40. Root LICENSE holds the MIT text | T2 (c1) | covered | met |
| 41. Copyright line | T2 (c2) | covered | met |
| 42. PackageLicenseExpression MIT; project comment updated | T2 (c3, c4) | covered | met |
| 43. Packed nuspec holds the MIT license expression | T2 (c6, c7) | covered | met |
| 44. Version 0.3.0 | T2 (c5) | covered | met |
| 45. 0.3.0 not yet on nuget.org | T2 (c8) | covered | met |
| 46. Root README: SessionCookieName | T3 (c1, c12, c13) | covered | met |
| 47. Root README: RequireSecureCookies | T3 (c2, c12, c13) | covered | met |
| 48. Root README: SignInFailureRedirectUri | T3 (c3, c12, c13) | covered | met |
| 49. Root README: ApiMode | T3 (c4, c12, c13) | covered | met |
| 50. Root README: shared refresh | T3 (c5, c12, c13) | covered | met |
| 51. Root README: expires_at rules | T3 (c6, c12, c13) | covered | met |
| 52. Root README: refused against unavailable | T3 (c7, c12, c13) | covered | met |
| 53. Package README: stale sentence gone | T3 (c8) | covered | met |
| 54. Package README: settings table | T3 (c9, c12) | covered | met |
| 55. Package README: refused and unavailable | T3 (c10, c12) | covered | met |
| 56. Package README: shared refresh and expiry | T3 (c11, c12) | covered | met |
| 57. Human check: the sample stays signed in past access-token expiry | Gate 3 human check | uncovered; Gate 2 D3: a Gate 3 human check, stack prepared first (pending migrations listed and applied with the user's say-so; API on `--launch-profile https --Jwt:AccessTokenExpiryMinutes=1`; the sample's client registered and its id and secret set per `samples/DMAuth.AspNetCore.Sample/README.md`; the user signs in, waits more than a minute, reloads a protected page) | met by human check H1: passed by the user at 404c7e4 and again at 30fcde7, against the sample run from the session worktree with the API on one-minute access tokens |
| 58. Gate 3 backlog edits (concurrent-refresh and license rows removed, adoption row reworded) | orchestrator | uncovered; Gate 2 D4: the orchestrator's at Gate 3, rows cited by session and words; evidence: `git diff` of `.sir/backlog.md` in the records commit, recorded here and in the Gate 3 report | met: the concurrent-refresh and license rows are removed and the adoption row names 0.3.0 and its four settings |
| 59. Sign-out while the refresh is unavailable: cookie deleted, revocation attempted, 204 | T1 (c49), T3 (c14) | covered (added by Gate 2 D2) | met |

**Contract operations**

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| C1 O1 `DmAuthOptions.SessionCookieName` | T1 | T3 (documents it) | covered; predicted `called` | called: src/DMAuth.AspNetCore/DmAuthServiceCollectionExtensions.cs:97 (absent at base); prediction confirmed |
| C1 O2 `DmAuthOptions.RequireSecureCookies` | T1 | T3 (documents it) | covered; predicted `called` | called: src/DMAuth.AspNetCore/DmAuthServiceCollectionExtensions.cs:83 (absent at base); prediction confirmed |
| C1 O3 `DmAuthOptions.SignInFailureRedirectUri` | T1 | T3 (documents it) | covered; predicted `called` | called: src/DMAuth.AspNetCore/DmAuthServiceCollectionExtensions.cs:149 (absent at base); prediction confirmed |
| C1 O4 `DmAuthOptions.ApiMode` | T1 | T3 (documents it) | covered; predicted `called` | called: src/DMAuth.AspNetCore/DmAuthServiceCollectionExtensions.cs:80 (absent at base); prediction confirmed |
| C1 O5 Sign-in failure redirect | T1 | T3 (documents it) | covered | applied: src/DMAuth.AspNetCore/DmAuthServiceCollectionExtensions.cs:172 |
| C1 O6 API mode responses | T1 | T3 (documents it) | covered | applied: src/DMAuth.AspNetCore/Internal/DmAuthCookieEvents.cs:132 and :151 |
| C1 O7 Startup validation of the new settings | T1 | T3 (documents it) | covered | applied: src/DMAuth.AspNetCore/Internal/DmAuthOptionsValidator.cs:53 and :60 |
| C1 O8 Session refresh outcomes | T1 | T3 (documents it) | covered | applied: src/DMAuth.AspNetCore/Internal/DmAuthCookieEvents.cs:72 |
| C1 O9 Shared refresh | T1 | T3 (documents it) | covered; amended by A1 (a sign-out ends the reuse) | applied: src/DMAuth.AspNetCore/Internal/DmAuthCookieEvents.cs:89 and src/DMAuth.AspNetCore/Internal/DmAuthSignOut.cs:56 |
| C1 O10 Sign-out while the refresh is unavailable | T1 | T3 (documents it) | covered (added by Gate 2 D2) | applied: src/DMAuth.AspNetCore/Internal/DmAuthSignOut.cs |
