# Coverage

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| 1. `ITokenService` registered as a singleton | T1 (c1, c2) | covered | met (T1 c1, c2) |
| 2. Signing PEM imported at exactly one call site in `src/` | T1 (c3) | covered | met (T1 c3) |
| 3. `TokenService` and JWKS use one key | T1 (c6) | covered | met (T1 c6) |
| 4. Disposing the container disposes the signing RSA | T1 (c4) | covered | met (T1 c4) |
| 5. Disposing one holder never breaks signing through another | T1 (c5, c9 as suite witness) | covered | met (T1 c5, c9) |
| 6. Row :121 closed citing the IdentityModel 8.16.0 source | orchestrator | covered: orchestrator's, per D4; evidence is the 8.16.0 source URLs in spec.md's Assumptions, and the row's removal in the records commit's `.sir/backlog.md` diff, recorded here at Gate 3 | met (applied after approval): the 8.16.0 source URLs stand in spec.md's Assumptions, and the row (line 121 at `d0e5cf6`) is removed in the records commit's `.sir/backlog.md` diff |
| 7. Deleted account's other session answers 401 on `GET /api/users/me` | T2 (c1) | covered | met (T2 c1) |
| 8. That 401 expires the session cookie | T2 (c2) | covered | met (T2 c2) |
| 9. Cookie scheme's 401/403 answers unchanged | T2 (c5, c6) | covered | met (T2 c5, c6) |
| 10. Logout without `X-Requested-With` answers 400 | T3 (c1, c2) | covered | met (T3 c1, c2) |
| 11. A rejected logout leaves the session valid | T3 (c3) | covered | met (T3 c3) |
| 12. Logout with the header answers 204 | T3 (c4) | covered | met (T3 c4) |
| 13. `authApi.logout` sends the header, asserted by an `authApi` test | T4 (c2) | covered; client installed before dispatch (Gate 2 D1) | met (T4 c2) |
| 14. Middleware checks `HasStarted` | T5 (c1) | covered | met (T5 c1) |
| 15. Started response: original exception propagates | T5 (c2, c3, c4) | covered | met (T5 c2, c3, c4) |
| 16. Started response: original exception logged | T5 (c5, c6, c7) | covered | met (T5 c5, c6, c7) |
| 17. Not-started responses keep status and body | T5 (c8, c9, c10) | covered | met (T5 c8, c9, c10) |
| 18. .NET build 0 warnings 0 errors, full suite passes on the final tree | T1 c8-c9, T2 c7-c8, T3 c6-c7, T5 c11-c12 (T5 last in the .NET chain) | covered | met (T5 c11, c12 on the final tree: 0 warnings, 0 errors; Unit 408/408, Integration 330/330) |
| 19. Client test, lint and build pass | T4 (c3, c4, c5) | covered; client installed before dispatch (Gate 2 D1) | met (T4 c3, c4, c5) |
| 20. Closed rows removed from `.sir/backlog.md` | orchestrator | covered: orchestrator's, per D11; evidence is the records commit's `.sir/backlog.md` diff, which removes exactly lines 9, 53, 121, 131 and 133 of `d0e5cf6`, recorded here at Gate 3 | met (applied after approval): lines 9, 53, 121, 131 and 133 of `d0e5cf6` are removed in the records commit's `.sir/backlog.md` diff (`git diff --numstat` 4 added, 6 removed: the 5 closed rows, line 58 trimmed, 3 rows appended) |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| C1 O1 `POST /api/users/logout` | T3 | T4 (`authApi.logout`, called by `AuthProvider.tsx:21`) | covered; predicted called | called (pre-existing): `src/DMAuth.Client/src/api/authApi.ts:12`, which posts to `/api/users/logout` at `d0e5cf6:12` too; definition site `UserController.cs:110` (`[HttpPost("logout")]`, T3); prediction confirmed |
