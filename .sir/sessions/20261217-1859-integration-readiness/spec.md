# Integration readiness

Clear the five backlog rows still on the path an external relying party drives through DM Auth: token signing, the sign-in session, sign-out, and error responses.

## Context

DM Auth is getting ready for an external relying party (DM Fitness, a .NET API and React SPA). Gate 1 (E1) scoped this session to five `.sir/backlog.md` rows at `d0e5cf6`: line 53 (IW-008, signing key held once), 121 (signature-provider cache eviction), 133 (end a deleted account's other sessions), 131 (logout `X-Requested-With`) and 9 (IW-007, exception middleware `HasStarted`). Each row's own Verify step is the basis of its criteria (D2). Today `TokenService` is scoped and imports the PEM into a new `RSA` per instance (`TokenService.cs:35-36`, `DependencyInjection.cs:75`), duplicating `SigningKeyProvider`'s import (`SigningKeyProvider.cs:32-33`); the cookie scheme has no `OnValidatePrincipal` (`Program.cs:64`); `POST /api/users/logout` has no CSRF header guard (`UserController.cs:107`); `ExceptionHandlingMiddleware` sets `StatusCode` at lines 53, 70 and 86 with no `HasStarted` check.

## Definition of done

1. `ITokenService` is registered as a singleton (row :53 Verify).
2. The signing PEM is imported at exactly one call site in `src/`.
3. `TokenService` and the JWKS endpoint use one key (the issued token's `kid` matches the JWKS `kid`).
4. Disposing the container disposes the signing RSA.
5. Disposing one key holder never breaks signing through another holder over the same key in the same process.
6. Row :121 is closed, citing the Microsoft.IdentityModel 8.16.0 source that shows eviction never disposes a caller-supplied RSA.
7. A deleted account's other session answers 401 on `GET /api/users/me`.
8. That 401 expires the session cookie.
9. The cookie scheme's 401 and 403 answers are unchanged (no redirect).
10. Logout without `X-Requested-With` answers 400.
11. A rejected logout leaves the session valid.
12. Logout with the header answers 204.
13. `authApi.logout` sends `X-Requested-With: XMLHttpRequest`, asserted by an `authApi` test.
14. `ExceptionHandlingMiddleware` checks `HasStarted` (row :9 Verify, first half).
15. After the response has started, the original exception propagates.
16. After the response has started, the original exception is logged (row :9 Verify, second half).
17. Responses that have not started keep their status and body.
18. `dotnet build src/DM-Auth.sln` has 0 warnings and 0 errors, and the full .NET suite passes on the final tree.
19. Client test, lint and build pass.
20. The closed rows (lines 9, 53, 121, 131 and 133 at `d0e5cf6`) are removed from `.sir/backlog.md`.

## Scope

Five tasks: T1 the signing-key holder (rows :53 and D3), T2 the cookie existence check (row :133, D5), T3 the logout guard (row :131 server, D6), T4 the client header (row :131 client), T5 the middleware `HasStarted` check (row :9, D7). Row :121 needs no code (D4, resolved below) and is closed by the orchestrator. Every fix ships with a test red at the base and green after (D8).

### Not in scope

- Signing out other sessions after a password change (no cookie security stamp); D5.
- E-mail verification (backlog line 127), the deploy-side rows (lines 119, 120, 126), the integrator-facing rows (lines 111, 87, 89, 94) and every other row; D10.
- Running the Playwright e2e suite (`tests/e2e/auth.spec.ts` logs out through `authApi`); it needs a live backend.
- Human checks: none planned (D9).
- Retiring or repurposing `TokenSigningCacheTests`, which can no longer fail once T1's holder signs through its own factory: carried to `.sir/backlog.md` as a row at Gate 3 (Gate 2 D2).

The worktree's client dependencies were installed with `npm ci --legacy-peer-deps --prefix src/DMAuth.Client` before dispatch (Gate 2 D1), so T4's npm criteria run.

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| Can Microsoft.IdentityModel's provider-cache eviction dispose our signing RSA? | No, on net10.0. Eviction calls `SignatureProvider.Dispose`, which disposes its pooled `AsymmetricAdapter`s; an adapter disposes its RSA only when `_disposeCryptoOperators` is true, set only when it created the RSA itself or under `#if DESKTOP`, never on the `rsaSecurityKey.Rsa != null` path `new RsaSecurityKey(rsa)` takes. Row :121 closes citing this (D4). | 3 | https://raw.githubusercontent.com/AzureAD/azure-activedirectory-identitymodel-extensions-for-dotnet/8.16.0/src/Microsoft.IdentityModel.Tokens/InMemoryCryptoProviderCache.cs, .../AsymmetricAdapter.cs, .../AsymmetricSignatureProvider.cs; version from `src/DMAuth.Application/DMAuth.Application.csproj:11` |
| Can the key holder's credentials sign through the default `CryptoProviderFactory`? | No. The default factory caches providers process-wide by JWK thumbprint and the cached adapter holds the caller's RSA, so a disposed holder would poison every later test host signing with the same PEM. The holder owns `new CryptoProviderFactory { CacheSignatureProviders = false }` (a holder-owned caching factory would also pass T1 criterion 5). Measured in a scratch probe on 8.16.0: default factory → `ObjectDisposedException` on the second signing; own factory → OK. | 1 | `tests/DMAuth.Tests.Integration/Common/IntegrationTestFactory.cs:118-136`; architect probe |
| Where does the key holder live? | `src/DMAuth.Infrastructure/Security/RsaSigningKey.cs`, registered singleton in `AddInfrastructure`; `TokenService` (singleton) and `SigningKeyProvider` both read it. | 1 | `.sir/disciplines/dotnet.md` dependency direction (Web → Infrastructure, never back); `DependencyInjection.cs:74` (`BcryptPasswordHasher` under `Security/`) |
| How is "PEM parsed once" measured? | `grep -rnoE '\.ImportFromPem\(' src --include=*.cs` prints exactly one line, in `RsaSigningKey.cs` (2 at base). Row :53's literal two-file `grep -c` totals 0 after T1 by design, since D3 moves the one import into a holder that is neither file. | 1 | D3; base run in the worktree |
| Does D8 ("red at the base") bind every test? | Every fix has at least one test red at the base (T1 c2, T2 c1-c2, T3 c2-c3, T4 c2, T5 c2-c6). Tests that cannot compile at the base (the new holder) or that pin preserved behaviour are shown able to fail by an injected defect instead, per the test discipline's either-route rule. | 1 | `.sir/sessions/20261217-1859-integration-readiness/disciplines/test.md`; D8 |
| Does D5's per-request user lookup conflict with the discipline? | Yes, and D5 governs: `dotnet.md` Performance asks the authentication middleware to stay lean and names `GET /api/users/me` as a hot path; the user chose an existence lookup on every cookie-authenticated request. | 1 | D5; `.sir/disciplines/dotnet.md` (Performance) |
| How does the lookup reach the user store? | Through `IMediator` with the existing `GetUserProfileQuery` (which answers NotFound for a missing user), from a `CookieAuthenticationEvents` subclass set through `EventsType`, dependencies by constructor; the 401/403 overrides at `Program.cs:74-83` move with it and are preserved. | 1 | `GetUserProfileHandler.cs:24-27`; `.sir/disciplines/dotnet.md` CQRS; `.sir/disciplines/backend.md` DI |
| Can two .NET tasks build at once in one worktree? | No: every project writes its own `obj/` and `bin/` and `Directory.Build.props` sets no per-task output path, so T1 → T2 → T3 → T5 is a chain. T4 (client, not in the solution) runs beside any of them. | 1 | `Directory.Build.props`; `src/DM-Auth.sln` project list |
| Where do the middleware tests live? | `tests/DMAuth.Tests.Integration/Common/`; `Tests.Unit` does not reference Web. | 1 | `tests/DMAuth.Tests.Unit/DMAuth.Tests.Unit.csproj:28-29` |
| What is red at the base for row :9's "original exception is logged"? | Only the Validation and Domain arms (lines 35-39 and 64-68 log without the exception); the generic arm already logs it (lines 80-84), so that criterion is preserved, newly tested. The red-at-base observable on all three arms is the escaping `InvalidOperationException` ("The status code cannot be set, the response has already started."), measured in a scratch probe. | 1 | `ExceptionHandlingMiddleware.cs:35-39, 64-68, 80-86`; architect probe |
| How is the known integration flake read? | A `dotnet test` run after the build; where its only failure is `RateLimitingSettingsTests.Startup_WithRateLimitingValueOfZero_ThrowsOptionsValidationException` with `ObjectDisposedException`, one further run must exit 0, and both are reported. | 1 | `.sir/lessons.md` (20261209-0041-email-canonical-key) |

## Contracts

- [C1 — `POST /api/users/logout` requires `X-Requested-With`](contracts/C1-logout-endpoint.md): T3 implements, T4 calls.

## Open questions

None.
