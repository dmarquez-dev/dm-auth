# Coverage

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| D1 Login past its limit → 429 | T1, T2 | covered | met (T1 15/15 met, T2 16/16 met) |
| D2 Register past its limit → 429 | T1, T2 | covered | met (T1 15/15 met, T2 16/16 met) |
| D3 Token past its limit → 429 | T1, T2 | covered | met (T1 15/15 met, T2 16/16 met) |
| D4 Revoke past its limit → 429 | T1, T2 | covered | met (T1 15/15 met, T2 16/16 met) |
| D5 Every 429 carries `Retry-After` in whole seconds | T1, T2 | covered | met (T1 15/15 met, T2 16/16 met) |
| D6 Per-IP partition; null address in a shared fallback | T1, T2 | covered | met (T1 15/15 met, T2 16/16 met) |
| D7 An endpoint with no policy is never 429 | T1, T2 | covered | met (T1 15/15 met, T2 16/16 met) |
| D8 Typed, start-validated limits; defaults in `appsettings.json` | T1, T2 | covered | met (T1 15/15 met, T2 16/16 met) |
| D9 Existing suite passes on the normal host | T1, T2 | covered | met (T1 15/15 met, T2 16/16 met) |
| D10 A 429 to an allowed SPA origin carries `Access-Control-Allow-Origin` | T1, T2 | covered (architect's addition, kept at Gate 2 D3) | met (T1 15/15 met, T2 16/16 met) |
| D11 Build has 0 warnings | T1, T2 | covered | met (T1 15/15 met, T2 16/16 met) |
| D12 No forwarded-headers middleware, no new package | T1 (forwarded headers); ownership (no task owns a `.csproj`) | covered | met (T1 15/15 met; `git diff --stat 04ba0b7..229b402` lists no `.csproj`) |
| D13 Backlog row 15 deleted | orchestrator: no task edits `.sir/backlog.md` | uncovered; Gate 2 D4: the orchestrator's, filled at Gate 3 from `grep -c "IW-005" .sir/backlog.md` over the records commit, which must print `0` (prints `1` at 04ba0b7) | met (orchestrator's row, applied after approval: `grep -c "IW-005" .sir/backlog.md` printed `0` after Gate 3's backlog edit) |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| `RateLimitingSettings` / `FixedWindowPolicySettings` | T1 | T2 | covered | called (`src/DMAuth.Web/Program.cs:111`, found by the whole-repository search; absent at 04ba0b7) |
| §1 configuration keys | T1 | T2 | covered | applied (`src/DMAuth.Web/appsettings.json:30` `RateLimiting` section) |
| §2 binding and validation | T1 | T2 | covered | applied (`src/DMAuth.Web/Program.cs:111-119` `AddOptions`/`Bind`/`Validate`/`ValidateOnStart`) |
| §3 four endpoint policies, no other endpoint limited | T1 | T2 | covered | applied (`[EnableRateLimiting]` at `UserController.cs:38`, `:73`, `AuthController.cs:326`, `:411`) |
| §4 partition and null fallback | T1 | T2 | covered | applied (`src/DMAuth.Web/Common/RateLimiting/RateLimiterOptionsExtensions.cs:45`, `:75` `GetPartitionKey`) |
| §5 rejection response | T1 | T2 | covered | applied (`src/DMAuth.Web/Common/RateLimiting/RateLimiterOptionsExtensions.cs:69` `RejectionStatusCode`) |
| §6 pipeline position | T1 | T2 | covered | applied (`src/DMAuth.Web/Program.cs:251-252` `UseCors` then `UseRateLimiter`) |
| §7 normal integration test host | T1 | T2 | covered | applied (`tests/DMAuth.Tests.Integration/Common/IntegrationTestFactory.cs:64-67`) |
