# Integration readiness

Clear the backlog rows that still sit on the path an external relying party (such as DM Fitness)
drives through DM Auth: token signing, the sign-in session, sign-out, and error responses.

## Context

- The user is clearing backlog items while getting DM Auth ready for external integration, the
  same framing as session `20261124-0129-external-sso-readiness`, which delivered the build/test
  unblock and the authorization-code flow fixes for an external .NET API + React SPA (DM Fitness).
- Base `main` at `d0e5cf6` (preflight fetched and fast-forwarded it). `.sir/backlog.md` holds 19
  rows tagged `[correctness/security risk]` (lines 5, 6, 7, 8, 9, 10, 111, 115, 116, 118, 119,
  120, 121, 122, 126, 128, 130, 131, 133), counted with
  `grep -n -o "\[correctness/security risk\]" .sir/backlog.md` in this phase.
- Measured at `d0e5cf6` in this phase:
  - `src/DMAuth.Infrastructure/DependencyInjection.cs:75` — `services.AddScoped<ITokenService, TokenService>();`
  - `src/DMAuth.Infrastructure/Services/TokenService.cs:35-36` — `var rsa = RSA.Create();` and
    `rsa.ImportFromPem(settings.RsaPrivateKeyPem);` in the constructor, per instance.
  - `src/DMAuth.Web/Common/SigningKey/SigningKeyProvider.cs:32-33` — its own `using var rsa = RSA.Create();`
    and `ImportFromPem`; registered `AddSingleton<ISigningKeyProvider, SigningKeyProvider>()` at
    `src/DMAuth.Web/Program.cs:175`.
  - `grep -rn OnValidatePrincipal src --include=*.cs` prints nothing; `AddCookie` is at
    `src/DMAuth.Web/Program.cs:64`.
  - `POST /api/users/logout` is `[HttpPost("logout")]` at `src/DMAuth.Web/Users/UserController.cs:107`,
    with no `[RequireXRequestedWithHeader]`; the attribute guards
    `src/DMAuth.Web/Clients/ClientController.cs:156` and `:186` and is defined at
    `src/DMAuth.Web/Common/Csrf/RequireXRequestedWithHeaderAttribute.cs:17`.
  - `src/DMAuth.Web/Common/Middleware/ExceptionHandlingMiddleware.cs` sets
    `context.Response.StatusCode` at lines 53, 70 and 86 (catch blocks for `ValidationException`,
    `DomainException`, `Exception`); `grep -rn HasStarted src --include=*.cs` prints nothing.
- PR mode · gh ready (preflight: `gh.ok` true); no `CLAUDE.md` or auto-memory line overrides the PR closeout (preflight `claudeMd` and `memory` empty).

## Decisions

- D1. Track: Standard (Gate 1).
- D2. Scope (Gate 1, E1, answered "5 rows", the recommended option): exactly these backlog rows —
  `.sir/backlog.md:53` (IW-008, signing key held once),
  `:121` (signature-provider cache eviction disposing the key),
  `:133` (end a deleted account's other sessions),
  `:131` (logout `X-Requested-With`),
  `:9` (IW-007, exception middleware `HasStarted`).
  Each row's own Verify step is the basis of its acceptance criteria.
- D3. Signing key: one singleton owns the RSA signing key and its `SigningCredentials`, built once
  per process and disposed with the holder, shared by `TokenService` and `SigningKeyProvider`;
  `TokenService` becomes a singleton or reads the holder (row :53's Verify: `AddSingleton` for
  `ITokenService, TokenService`, and `ImportFromPem` counted once across `TokenService.cs` and
  `SigningKeyProvider.cs`). Where the holder lives (Infrastructure vs Web) is the spec's call.
- D4. Row :121: the spec reads Microsoft.IdentityModel's `InMemoryCryptoProviderCache` eviction and
  `SignatureProvider.Dispose` for the referenced version. If eviction can dispose the key, add a test
  that signs through `TokenService` after a forced eviction and make it pass; if not, close the row
  citing that source.
- D5. Row :133: a cookie `OnValidatePrincipal` does an existence lookup of the user on each
  authenticated request and rejects the principal (and signs out) when the user no longer exists, so
  the second session's `GET /api/users/me` answers 401. It does not sign out other sessions after a
  password change (no cookie security-stamp check); that stays out of scope.
- D6. Row :131: `[RequireXRequestedWithHeader]` on `POST /api/users/logout`, answering 400 without the
  header as the client deactivate/reactivate endpoints do, and `authApi.logout` in
  `src/DMAuth.Client/src/api/authApi.ts` sends `X-Requested-With: XMLHttpRequest`.
- D7. Row :9: each catch block checks `context.Response.HasStarted` first; when started, it logs and
  rethrows instead of setting the status and writing a body.
- D8. Every fix gets a test that is red at the base and green after (the lessons file's red-step rule
  applies: a test edited after its red step is shown red again).
- D9. No human checks planned: every row's Verify step is an automated test.
- D10. Left in the backlog: `:127` e-mail verification (its own session), the deploy-side rows `:119`,
  `:120`, `:126`, and every other row; the integrator-facing rows `:111`, `:87`, `:89`, `:94` (E1's
  option 2) are not taken.
- D11. Closed rows are removed from `.sir/backlog.md` at Gate 3.
- D12. Branch `fix/integration-readiness`, branch type `fix`; PR mode, merged with a merge commit.
- D13. Dispatch models from `.sir/config.json`: architect, engineers, reviewer on opus; sir-git on haiku.

## Escalations

- E1 (asked inside Gate 1, reason `ambiguous`): "How wide should this session be?" Options:
  (1) the 5 rows :53, :121, :133, :131, :9 — recommended; (2) those 5 plus :111, :87, :89, :94 (9 rows);
  (3) e-mail verification (:127) instead. Answer: the 5 rows. To be recorded in `state.json`'s
  `escalations` at spec setup.
