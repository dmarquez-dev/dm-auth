# Password-changed security stamp

Give `User` a `PasswordChangedAt` stamp, set by a successful password change, so that `POST /connect/token` refuses with `invalid_grant` any authorization code or refresh token created before it — including one issued while the change was in flight.

## Context

At base e97a8ec a password change revokes the user's refresh tokens and unused authorization codes at the save (`ChangeUserPasswordHandler`). Revocation only reaches rows that exist at that save, so a code or token created concurrently with the change survives it. Backlog row "Add a `PasswordChangedAt` (security stamp) on the user…" (20261202-1809-token-client-auth, trimmed by 20261207-1959-password-change-revokes-codes, D2) asks for the stamp. Decisions D1–D10 in `discussion.md` were approved at Gate 1.

## Definition of done

1. `User` has a nullable `PasswordChangedAt`: null on construction and for existing users (no backfill), set by `User.ChangePassword` to the time of the change, from the same clock reading as `UpdatedAt`, and written by nothing else (D2; C1 O1, O2).
2. `UserConfiguration` maps `PasswordChangedAt` explicitly; exactly one new generated migration, `AddPasswordChangedAtToUsers`, adds a nullable `datetimeoffset` column `PasswordChangedAt` to `Users` with no default, index or data statement, and its Down drops it; no released migration is edited and `dotnet ef migrations has-pending-model-changes` reports no changes (D3).
3. `ExchangeTokenHandler` answers a code whose `CreatedAt` is strictly earlier than the user's `PasswordChangedAt` with `Invalid("Authorization code was issued before the user's password changed.")`, without marking it used, revoking or saving; at or after the stamp, and with a null stamp, the exchange proceeds (D4, D5; C1 O3).
4. `RotateTokenHandler` answers a refresh token whose `CreatedAt` is strictly earlier than the user's `PasswordChangedAt` with `Invalid("Refresh token was issued before the user's password changed.")`, without family revocation, rotation or save; at or after the stamp, and with a null stamp, rotation proceeds (D4–D6; C1 O4).
5. At `POST /connect/token`, a code and a refresh token created before the user's stamp answer 400 `invalid_grant` with the stamp's message — proven with the stamp set directly in the database and nothing revoked, at the equality boundary (200), and over the real change flow with the request held mid-flight (D8).
6. The ten existing `ChangeUserPasswordTests` keep their bodies and pass; `ChangeUserPasswordHandler` is not changed (D7).
7. `dotnet build src/DM-Auth.sln` reports 0 warnings and 0 errors, and `dotnet test src/DM-Auth.sln` reports Failed: 0.
8. The backlog row this session implements is removed from `.sir/backlog.md` in the session's records commit (D9).

## Scope

Domain entity, EF mapping and one migration (T1); the two token handlers and their unit tests (T2); integration tests at the token endpoint (T3).

### Not in scope

- Already-issued access tokens, which stay valid until `Jwt:AccessTokenExpiryMinutes` (15) (D7).
- The browser session cookie (D7).
- The revocations `ChangeUserPasswordHandler` already stages, which stay as they are (D7).

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| Where does each stamp check go? | Right after the user-not-available branch, before the code is marked used / the new refresh token is generated: the user is loaded only there, and every existing check answers first | 1 | `src/DMAuth.Application/Features/Auth/ExchangeToken/ExchangeTokenHandler.cs:126`, `:129`; `src/DMAuth.Application/Features/Auth/RotateToken/RotateTokenHandler.cs:96`, `:99` |
| Does a revoked refresh token still take family revocation? | Yes: the revoked check and `RejectReusedTokenAsync` run before the user load, so the stamp is never reached for one and existing revocation tests keep their answers | 1 | `RotateTokenHandler.cs:72` (first `RejectReusedTokenAsync` call) precedes `:96` |
| What is a code's or token's creation time? | `Entity.CreatedAt`, set to `DateTimeOffset.UtcNow` in the constructor, `private init` | 1 | `src/DMAuth.Domain/Entities/Entity.cs:17`, `:25` |
| How does an HTTP test prove the stamp rather than the revocation (D8)? | Set `PasswordChangedAt` directly through a scoped `DmAuthDbContext` (tracked user, `Entry(...).Property(...).CurrentValue`, save) without changing the password or revoking anything; and, separately, hold the exchange/rotation on a `RaceGateHost` after it read its row, change the password, release it, and assert the stamp's message (the lost-race path answers `…has already been used.`) | 1 | `tests/DMAuth.Tests.Integration/Common/IntegrationTestFactory.cs:81` (in-memory host); `tests/DMAuth.Tests.Integration/Common/RaceGateHost.cs`; architect prototype passed in scratch |
| How do unit tests order two `UtcNow` readings strictly? | `SpinWait.SpinUntil(() => DateTimeOffset.UtcNow > earlier, TimeSpan.FromSeconds(1))`, asserted true; no sleep. This departs from the test discipline's "No test depends on the wall clock", which cannot hold while D2 fixes the stamp to `UtcNow` and no clock abstraction exists; it keeps the discipline's "wait on the condition with a timeout" | 4 | `disciplines/test.md:24`; `Entity.cs:25`; `grep -rn 'Thread.Sleep\|Task.Delay' tests --include=*.cs` prints nothing at e97a8ec |
| One clock reading or two in `ChangePassword`? | One, written to both `PasswordChangedAt` and `UpdatedAt`, so a unit test can assert equality deterministically | 4 | `src/DMAuth.Domain/Entities/User/UserMethods.cs:14` (sets `UpdatedAt = DateTimeOffset.UtcNow` today) |
| Migration name? | `AddPasswordChangedAtToUsers`, after `20261207221124_AddRevokedAtToAuthorizationCodes` | 1 | `src/DMAuth.Infrastructure/Migrations` at e97a8ec: 12 migration files (6 migrations + Designers) and the snapshot |
| Which integration hosts can catch `<` written as `<=`? | Only the equality-boundary integration tests: a unit test cannot construct a `CreatedAt` equal to the stamp | 1 | architect injection matrix in scratch: `<=` turned only the T3 equality tests red |
| Can tasks build concurrently? | No: one worktree's `bin/`/`obj/`, and every task builds and tests. T1 → T2 → T3 is a strict chain | 1 | `state.json` verification record; manifest `dependsOn` |
| Which tasks inject into production files? | T1 into `User.cs`/`UserMethods.cs`, T2 into both handlers; T3's demonstrations are reviewer-reproduced in T1's and T2's files, after both | 1 | manifest criteria |
| Does the existing race test change? | `ChangePassword_WhenExchangeReadCodeBeforeChange_ExchangeFailsWithInvalidGrant` now meets the stamp message rather than the lost-race one; it asserts only `invalid_grant`, so it passes unchanged. This supersedes the race clause of the previous session's C1 O4 | 1 | `tests/DMAuth.Tests.Integration/Users/ChangeUserPasswordTests.cs:269`; `contracts/password-changed-stamp.md` O3 race clause |

## Contracts

- [C1 — password-changed security stamp](contracts/password-changed-stamp.md): O1 `User.PasswordChangedAt`, O2 `User.ChangePassword` sets it, O3 exchange rejection, O4 rotation rejection.

## Open questions

None.
