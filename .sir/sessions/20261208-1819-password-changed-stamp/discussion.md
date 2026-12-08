# Password-changed security stamp

Add a `PasswordChangedAt` security stamp to `User`, set by a successful password change, so that authorization-code exchange and refresh-token rotation at `POST /connect/token` reject with `invalid_grant` any code or refresh token created before it, including one issued while the change was in flight.

## Context

PR mode · gh ready. No CLAUDE.md or auto-memory line overrides the PR closeout (preflight at e97a8ec printed empty `claudeMd` and `memory`).

Source: `.sir/backlog.md` row 128 (20261202-1809-token-client-auth, trimmed by 20261207-1959-password-change-revokes-codes, D2). Its Verify: unit tests on ExchangeTokenHandler and RotateTokenHandler reject a code and a refresh token whose creation time precedes the user's `PasswordChangedAt` with `invalid_grant`, and `dotnet test src/DM-Auth.sln` passes.

What exists at e97a8ec:

- `src/DMAuth.Application/Features/Users/ChangePassword/ChangeUserPasswordHandler.cs:48` calls `user.ChangePassword(...)`; `:50` revokes the user's refresh tokens (`RevokeByUserAsync`), `:54` revokes their unused authorization codes (`RevokeUnusedByUserAsync`), `:58` saves. Revocation covers only what exists at the save; the stamp covers a code or token created concurrently with the change.
- No `PasswordChangedAt` or `SecurityStamp` exists anywhere under `src/` (`grep -rn "PasswordChangedAt\|SecurityStamp" src` printed nothing).
- `ExchangeTokenHandler` already loads the user at `ExchangeTokenHandler.cs:119`, after the revoked-code check at `:104` (`TypedResult<ExchangeTokenResponse>.Invalid("Authorization code has been revoked.")`) and the PKCE check. The code's creation time is `authCode.CreatedAt` (used at `:147`).
- `RotateTokenHandler` already loads the user at `RotateTokenHandler.cs:89`, after the revoked-token check at `:70` (which routes to `RejectReusedTokenAsync`, family revocation), the client check and the expiry check.
- Six migrations exist under `src/DMAuth.Infrastructure/Migrations` (`ls` at e97a8ec), the latest `20261207221124_AddRevokedAtToAuthorizationCodes`; this session adds the seventh.

## Decisions

- D1 Track: Standard, confirmed at Gate 1. Branch `fix/password-changed-stamp` (type `fix`).
- D2 `User` gains a nullable `PasswordChangedAt` (`DateTimeOffset?`), set by `User.ChangePassword` to the time of the change. Existing users keep null; a null stamp rejects nothing; no backfill.
- D3 Persistence: map the column in `UserConfiguration` and add one new EF migration. Released migrations are not edited.
- D4 `ExchangeTokenHandler` rejects a code whose `CreatedAt` is strictly earlier than the user's `PasswordChangedAt`; `RotateTokenHandler` does the same for a refresh token's creation time. At or after the stamp is accepted.
- D5 The rejection is a `TypedResult<ExchangeTokenResponse>.Invalid(...)` with its own message, the shape the revoked-code check at `ExchangeTokenHandler.cs:104` returns, so it surfaces as `invalid_grant`.
- D6 A refresh token rejected by the stamp does not go through `RejectReusedTokenAsync`: it is not a replay, so no family revocation.
- D7 Out of scope: already-issued access tokens (valid until `Jwt:AccessTokenExpiryMinutes`, 15), the browser session cookie, and the existing revocations at `ChangeUserPasswordHandler.cs:50` and `:54`, which stay.
- D8 Tests: unit tests on `User.ChangePassword`, `ExchangeTokenHandler` and `RotateTokenHandler`, and an integration test that a code and a refresh token issued before a password change are refused at `POST /connect/token`. No human checks planned. Note for the spec: over HTTP, a code or token issued before the change is already revoked by `:50`/`:54`, so an end-to-end test cannot tell the stamp from the revocation; the stamp's own proof is the unit tests (or a persistence-level arrangement that skips the revocation), and the spec decides which.
- D9 Backlog: row 128 closes when this session merges.
- D10 Dispatch models per `.sir/config.json`: implementers and reviewer on opus, sir-git on haiku.
