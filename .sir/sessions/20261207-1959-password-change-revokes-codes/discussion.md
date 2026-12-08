# Password change revokes authorization codes

When a user changes their password, revoke their unused authorization codes in the same save that already revokes their refresh tokens, so a code issued before the change can no longer be exchanged for tokens at `POST /connect/token`.

## Context

- Source: `.sir/backlog.md` line 128, appended by 20261202-1809-token-client-auth (`[correctness/security risk]`, from the post-commit security review on 038e98a, MEDIUM). Its verify step: an integration test gets a code, changes the password, then exchanges the code and gets 400 or 401 `invalid_grant`.
- `src/DMAuth.Application/Features/Users/ChangePassword/ChangeUserPasswordHandler.cs:48` calls `refreshTokenRepository.RevokeByUserAsync(user.Id, cancellationToken)` and then `unitOfWork.SaveChangesAsync` at line 52; nothing touches authorization codes.
- `AuthorizationCode` has `ExpiresAt` (`src/DMAuth.Domain/Entities/AuthorizationCode/AuthorizationCode.cs:50`) and `UsedAt` (`:55`) and no revoked state; `MarkAsUsed()` is in `AuthorizationCodeMethods.cs:13`.
- `IAuthorizationCodeRepository` (`src/DMAuth.Domain/Interfaces/IAuthorizationCodeRepository.cs`) has only `FindByCodeHashAsync`.
- `ExchangeTokenHandler.cs:94` treats a code with `UsedAt` set as a replay, and its replay branch revokes the refresh-token family issued from that code (`RevokeByTokenFamilyAsync`, `:197`). Reusing `UsedAt` for revocation would send a post-change exchange down that replay path.
- Refresh-token revocation is staged into the unit of work by `DmAuthDbContext.StageRefreshTokenRevocation` (`src/DMAuth.Infrastructure/Persistence/DmAuthDbContext.cs:102`) and applied by `RefreshTokenRepository` via `ExecuteUpdateAsync` (`RefreshTokenRepository.cs:33`, `:41`, `:64`, `:72`). Backlog line 133 records an ordering hazard in that staging (a staged bulk revocation conflicting with a tracked modified `RefreshToken`); it is not in this session's scope, but a new staged code revocation must not create the same hazard for `AuthorizationCode`.
- Access token lifetime: `Jwt:AccessTokenExpiryMinutes` is 15 (`src/DMAuth.Web/appsettings.json:14`).
- PR mode; `preflight` reported `gh` ready, no CLAUDE.md or auto-memory overrides.

## Decisions

- D1 (Gate 1): Track is Standard; branch `fix/password-change-revokes-codes`.
- D2 (Gate 1, E1): Revoke unused codes only. The `PasswordChangedAt` security stamp that code exchange and refresh rotation would check is not built here; Gate 3 trims backlog line 128 to the stamp part (and the access-token note) rather than closing it.
- D3 (Gate 1 default): Already-issued access tokens stay valid until expiry; they are stateless JWTs and revoking them is out of scope.
- D4: The revocation runs in the same unit of work as `RevokeByUserAsync`, so the password change, the refresh-token revocation and the code revocation persist together or not at all.
- D5: How a code is marked revoked (a new `RevokedAt` column with an EF migration, or another representation) is left to the spec; reusing `UsedAt` is discouraged because of the replay branch at `ExchangeTokenHandler.cs:94`. A revoked code must fail exchange with `invalid_grant` and must not revoke any refresh-token family.
- D6: Codes already used or already expired need not be changed; only codes still exchangeable are in scope.
- D7 (Gate 1 default): Gate 3 appends a `[correctness/security risk]` backlog row, carried from 20261207-1907-swa-security-headers by a note, to check whether the deployed Static Web Apps host sends `Strict-Transport-Security`, and if not, add `"Strict-Transport-Security": "max-age=63072000; includeSubDomains"` to `globalHeaders` in `src/DMAuth.Client/staticwebapp.config.json`; verify with `curl -sI https://<swa host>/consent`.
- D8: Model tiers per `.sir/config.json`: implementers and reviewers on opus, `sir-git` on haiku.
