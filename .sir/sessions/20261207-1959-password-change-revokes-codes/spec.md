# Password change revokes authorization codes

A successful password change revokes the user's unused authorization codes in the same save that already revokes their refresh tokens, so a code issued before the change cannot be exchanged afterwards.

## Context

`ChangeUserPasswordHandler` stages `RevokeByUserAsync` for refresh tokens and saves once (`ChangeUserPasswordHandler.cs:48`, `:52`); nothing touches authorization codes, so a code issued before the change can still be exchanged at `POST /connect/token`. `AuthorizationCode` has `UsedAt` and `ExpiresAt` but no revoked state, and `ExchangeTokenHandler` treats a set `UsedAt` as a replay that revokes a refresh-token family (`ExchangeTokenHandler.cs:94`), so revocation cannot reuse `UsedAt`. Source: `.sir/backlog.md` row from 20261202-1809-token-client-auth (post-commit security review on 038e98a, MEDIUM); this session builds its code-revocation half only (discussion D2).

## Definition of done

1. After a successful password change, a code the user obtained before the change and had not exchanged is rejected at `POST /connect/token` with HTTP 400, `error` `invalid_grant`, `error_description` `Authorization code has been revoked.`
2. Rejecting a revoked code revokes no refresh-token family and saves nothing.
3. The password change, the refresh-token revocation and the code revocation are persisted together or not at all.
4. An already-used code is not marked revoked, and replaying it still takes the replay path (`Authorization code has already been used.`, family revoked).
5. An expired code still answers `Authorization code has expired.`
6. Other users' codes are untouched by a password change.
7. A failed password change (wrong current password, or a new password failing policy) revokes no codes.
8. An exchange that read its code before a concurrent password change and saves after it fails with `invalid_grant` and issues no token.
9. The schema gains a nullable `RevokedAt` column on `AuthorizationCodes` through a generated migration whose Up adds only that column, whose Down drops only it, and after which `dotnet ef migrations has-pending-model-changes` reports none.
10. `dotnet build src/DM-Auth.sln` reports 0 warnings and 0 errors, and the unit and integration suites report Failed: 0.

## Scope

In: `AuthorizationCode.RevokedAt` and `Revoke()`; `IAuthorizationCodeRepository.RevokeUnusedByUserAsync`, staged in `DmAuthDbContext` beside the refresh-token revocations on both the relational and in-memory paths; the migration; the change-password handler staging it; the exchange handler's revoked branch; unit, persistence and HTTP integration tests.

### Not in scope

- A `PasswordChangedAt` security stamp checked at code exchange and refresh rotation (D2): stays in the backlog row, which Gate 3 trims to it.
- Revoking already-issued access tokens (D3): they are stateless JWTs and expire after `Jwt:AccessTokenExpiryMinutes` (15).
- The ordering hazard between a staged refresh-token revocation and a tracked modified `RefreshToken` (backlog row from 20261203-1803-token-single-use): stays open; this session only avoids repeating it for codes, by contract C1 O3's restriction.
- The Static Web Apps `Strict-Transport-Security` check (D7): a backlog row Gate 3 appends, not a task.

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| How is a code marked revoked? | A nullable `RevokedAt` column on `AuthorizationCode`, configured `.IsConcurrencyToken()` as `UsedAt` is; `UsedAt` is never written by revocation | repo | `RefreshTokenConfiguration.cs` (RevokedAt as concurrency token), `AuthorizationCodeConfiguration.cs:75`; D5 |
| Which codes does the revocation select? | `UserId == userId && UsedAt == null && RevokedAt == null`, no `ExpiresAt` predicate, so expired unused codes are revoked too (decided at Gate 2, D1) | external + repo | Microsoft Learn, SQLite EF Core provider limitations (no `DateTimeOffset` comparison translation); `ExchangeTokenHandler.cs:88` answers expiry before any revoked check |
| Where does the revoked check sit in the exchange? | After the expiry and used checks, so a used code keeps replay detection and an expired code still answers expiry | repo | `ExchangeTokenHandler.cs:88`, `:94` |
| How does a revoked code answer? | `Invalid("Authorization code has been revoked.")`, mapped to 400 `invalid_grant` | repo | `AuthController.cs:552` (`ResultError.Invalid => BadRequest(TokenErrorResponse.InvalidGrant(...))`) |
| In what order are staged revocations applied at save? | Code revocations, then refresh-token revocations, then tracked changes, in one transaction on a relational provider | judgment | An exchange committing before the code update has its token revoked by the later refresh-token update; one committing after fails the `RevokedAt` concurrency check. No deterministic test interleaves it; the reviewer reads the method |
| What does an exchange that loses the race answer? | The existing lost-race path: 400 `invalid_grant`, `Authorization code has already been used.`, no token issued | judgment | `ExchangeTokenHandler.cs` TrySave path; contract C1 O4 |
| Migration name and generation | `AddRevokedAtToAuthorizationCodes`, generated by `dotnet ef migrations add ... --project src/DMAuth.Infrastructure --startup-project src/DMAuth.Web`; T1 owns it, its Designer and the snapshot | repo | Precedent `20260302213715_AddScopesToRefreshTokens`; `dotnet ef migrations has-pending-model-changes` ran in the worktree at 46e3218 and printed `No changes have been made to the model since the last migration.`, exit 0 |
| Is a new index needed? | No: `AuthorizationCodes` already has `HasIndex("UserId")` | repo | `DmAuthDbContextModelSnapshot.cs:84` |
| Can tasks build concurrently in one worktree? | No: one solution, shared `obj/`/`bin/`, and `dotnet ef` builds the startup project; T1 → T2 → T3 is a strict chain | repo | `src/DM-Auth.sln` holds all six projects (`grep -c '\.csproj' src/DM-Auth.sln`) |
| Can an injected defect leak into a peer's run? | No: every injection is into a file the injecting task (or T3's reviewer) runs alone, and the chain orders every task | repo | `manifest.json` `dependsOn` |
| Which implementations of `IAuthorizationCodeRepository` must change? | `AuthorizationCodeRepository` and the integration test wrapper `RaceGateAuthorizationCodeRepository` (delegates, no gate); both owned by T1 | repo | `RaceGateAuthorizationCodeRepository.cs:24`; the unit tests use NSubstitute |

## Contracts

- [C1: authorization code revocation](contracts/authorization-code-revocation.md): O1 `RevokedAt`, O2 `Revoke()`, O3 `RevokeUnusedByUserAsync`, O4 token-endpoint answer, O5 handler staging.

## Open questions

None.
