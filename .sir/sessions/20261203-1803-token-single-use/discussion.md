# Token single use

Make authorization codes and refresh tokens truly single-use under concurrent requests, make
user-wide refresh-token revocation set-based, and reject malformed PKCE values, so an external
client's token leg cannot be raced or fed bad PKCE input.

## Context

- The user is clearing backlog items toward DM Auth readiness for external application
  integrations (an external .NET API + React SPA such as DM Fitness signing in through DM Auth).
  `20261202-1809-token-client-auth` deferred DB-001 (`.sir/backlog.md:9`) and DA-008
  (`.sir/backlog.md:8`) and filed `.sir/backlog.md:146`, which asks to be settled together with DB-001.
- Confirmed at base `f525a6f` in this phase:
  - Grep of `IsRowVersion|IsConcurrencyToken|ExecuteUpdateAsync|ExecuteDeleteAsync` over `src` prints
    nothing: no concurrency token or set-based update exists (DB-001).
  - `src/DMAuth.Infrastructure/Persistence/Repositories/RefreshTokenRepository.cs:39-53`
    `RevokeByUserAsync` loads tracked tokens with `ToListAsync` then calls `Revoke()` on each;
    `RevokeByTokenFamilyAsync` at `:22-36` has the same read-then-write shape (`:146`).
  - `src/DMAuth.Domain/Policies/CodeChallengePolicy.cs:8-9` accepts 43-128 characters, `:46-49`
    allows `.`, and the message at `:38` calls `.` a Base64url character (DA-008).
  - Four migrations exist under `src/DMAuth.Infrastructure/Migrations` (Glob of `*.cs` lists
    InitialSchema, AddNonceAndTokenFamily, AddScopesToRefreshTokens, AddDataProtectionKeys plus
    their designers and the snapshot); a new one would be the fifth.
- `.sir/backlog.md:149` records an intermittent `/connect/token` failure in the integration suite
  when JwksTests or UserInfoTests share a run with ExchangeTokenTests; the full suite therefore is
  not reliable as a criterion, as the previous session found.
- The dev database can lag migrations (`.sir/lessons.md:11`); this session adds one.
- PR mode, `gh` ready, no `CLAUDE.md` or auto-memory line overrides the PR closeout (preflight output).

## Decisions

- D1. Track: Standard (Gate 1).
- D2. Scope (Gate 1, E1, answered "3 rows"): exactly these backlog rows — `:9` (DB-001 atomic
  single use), `:146` (set-based `RevokeByUserAsync`), `:8` (DA-008 PKCE format). Each row's own
  Verify step is its acceptance criterion's basis.
- D3. Code exchange and refresh rotation are atomic in the database: of two concurrent requests
  presenting the same code or the same refresh token, exactly one succeeds. The spec phase chooses
  between a concurrency token (with a new migration) and a conditional `ExecuteUpdateAsync`
  (`WHERE UsedAt IS NULL` / `WHERE RevokedAt IS NULL`, checking the affected row count) from the
  code (Gate 1 default). The losing request answers 400 `invalid_grant`, as a reused code does today.
- D4. `RevokeByUserAsync` becomes set-based (`ExecuteUpdateAsync` setting `RevokedAt` where
  `UserId == userId && RevokedAt == null`) inside the password-change unit of work;
  `RevokeByTokenFamilyAsync` takes the same treatment if the spec finds it in the same race.
  `ChangeUserPasswordTests` keep passing.
- D5. An S256 `code_challenge` must be exactly 43 base64url characters (`A-Z a-z 0-9 - _`, no `.`);
  the policy's message stops calling `.` base64url; `ExchangeTokenValidator` validates
  `code_verifier` as 43-128 characters of `A-Z a-z 0-9 - . _ ~`.
- D6. Each fix gets a test that fails before it and passes after; DB-001's is an integration test
  firing two parallel exchanges of one code and expecting exactly one success.
- D7. Out of scope, left in the backlog: `:145` password-change code revocation and security stamp
  (offered in E1, not chosen), `:141` and `:147` validator cascades, `:142` consent query retry,
  `:143` production `Client__BaseUrl`, `:144` consent revocation feature, `:148` `ReadAsync`
  CancellationToken, `:149` integration flake, `:150` shared `IsClientAuthenticated`.
- D8. Closed rows are removed from `.sir/backlog.md` at Gate 3.
- D9. Branch `fix/token-single-use`, branch type `fix`.

## Escalations

- E1 (asked inside Gate 1, reason `ambiguous`): "How wide should this unit be?" Options:
  (1) 3 rows, `:9`, `:146`, `:8` — recommended; (2) 2 rows, `:9` and `:146`; (3) 4 rows, + `:145`.
  Answer: 3 rows. To be recorded in `state.json`'s `escalations` at spec setup.
