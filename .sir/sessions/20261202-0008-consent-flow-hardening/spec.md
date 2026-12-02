# Consent flow hardening

Make the authorize → sign-in → consent leg work and be safe when an external application starts it at the API host.

## Context

The previous session (`20261124-0129-external-sso-readiness`) made the build, the test runners and the authorization-code path work, and deferred four rows this session closes. At base `15a5790`:

- `AuthController.cs:72` redirects to `/login{returnUrl}` and `:290` builds `/consent{query}`, both relative to the API host. In production the SPA (Static Web Apps) and the API (App Service) are on different hosts, so a browser starting at `<API>/connect/authorize` lands on pages that do not exist (backlog `:146`).
- `ConsentPage.tsx:62-68` builds the Deny redirect in the browser from the query's `redirect_uri` with `new URL`, so `/consent?...&redirect_uri=https://attacker.example` sends the user, with `state`, anywhere (FE-001, `:12`).
- `POST /connect/consent` binds `[FromForm]`, the session cookie is `SameSite=None`, and no antiforgery service is registered (`grep -rn -i antiforgery src/DMAuth.Web --include=*.cs` prints 0), so a cross-site auto-submitted form can grant consent for an attacker's client (FE-002/IW-002, `:13`).
- `/connect/token` responses carry no `Cache-Control: no-store` (IW-003, `:21`).

## Definition of done

1. With `Client:BaseUrl` set, an unauthenticated `GET /connect/authorize` for a registered client redirects (302) to `<BaseUrl>/login?returnUrl=...`.
2. With `Client:BaseUrl` set, an authenticated, consent-required `GET /connect/authorize` redirects to `<BaseUrl>/consent?...` with the request's OAuth parameters.
3. `Client:BaseUrl` is a declared non-secret setting: `""` in `appsettings.json`, `http://localhost:5173` in `appsettings.Development.json`; empty keeps today's relative `/login` and `/consent`; a trailing `/` produces no doubled slash; a value that is not an absolute http/https URL fails host startup.
4. The SPA's Deny is a form POST to the API (`POST /connect/consent/deny`); `ConsentPage.tsx` no longer builds a URL from the `redirect_uri` query parameter and never assigns `window.location.href` on Deny.
5. A Deny for a registered redirect URI redirects (302) to that URI with `error=access_denied` and `state` appended, keeping any existing query.
6. A Deny whose `redirect_uri` is unregistered for the client, or malformed, returns 400 with no `Location` header; an unknown client returns 404 with no `Location`.
7. `POST /connect/consent` and `POST /connect/consent/deny` without a valid antiforgery token (missing, garbage, or another user's) return 400 with no `Location` header.
8. The SPA fetches the antiforgery token from `GET /connect/consent/antiforgery` (authenticated; 401 otherwise) and posts it as a hidden field with both Approve and Deny; while the token is loading or has failed, both buttons are disabled, and a failure shows an alert.
9. The antiforgery cookie `dm_auth_antiforgery` is HttpOnly, Secure and `SameSite=None`.
10. `grep -rn --include=*.cs -i 'antiforgery' src/DMAuth.Web` prints the registration site in `Program.cs` and the validation sites in `AuthController.cs`.
11. Every response the `TokenAsync` action produces (success, handler failure, validation failure, both grant types) carries `Cache-Control: no-store` and `Pragma: no-cache`; `grep -n 'NoStore\|no-store' src/DMAuth.Web/Auth/AuthController.cs` prints a line.
12. Each fix has a test that fails before the fix and passes after it (red step or injected defect, reported per task).
13. `dotnet build src/DM-Auth.sln`, the unit suite, the integration suite, `npm run test` and `npm run build` in `src/DMAuth.Client` all pass at the session's tip.
14. Signed out, a browser that starts an authorization at the API's `/connect/authorize` for a registered client, signs in, and reaches the SPA's consent page; clicking Deny on a consent URL whose `redirect_uri` is `https://example.org/` does not send the browser to example.org (the Verify steps of `:146` and `:12`). A human check at Gate 3, run locally against the API's dev profile and the SPA on port 5173 (Gate 2 D1).
15. The four closed rows (`:12`, `:13`, `:21`, `:146`) are removed from `.sir/backlog.md` at Gate 3, and nothing else is removed from it. Covered by the orchestrator from `git diff` of `.sir/backlog.md` between base and the records commit (Gate 2 D2).

## Scope

The four backlog rows, D2 of `discussion.md`: AuthController SPA redirects (`:146`), server-side Deny (FE-001, `:12`), consent CSRF (FE-002/IW-002, `:13`), token no-store (IW-003, `:21`).

### Not in scope

- `:147` client_secret_basic, `:6` DA-004 revoke client binding, `:5` DA-003 inactive users, `:27` RP-003 CI test gate, `:14` FE-003 deployed human check (D7).
- Setting `Client__BaseUrl` in the production App Service. It is deployment configuration outside the repository. Until it is set, production keeps today's relative redirects, so it is carried to `.sir/backlog.md` at Gate 3.
- The Playwright e2e suite (`tests/e2e/consent.spec.ts`). It needs a running stack and no task runs it.
- Whole-project `npm run lint` exit 0. Problems at base are in files no task owns.

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| What is the SPA base URL setting called? | `Client:BaseUrl`, bound into `ClientSettings` in the Web layer (`src/DMAuth.Web/Common/Settings/`), because only `AuthController` reads it | 1 | `.sir/backlog.md:146` names it; `src/DMAuth.Web/appsettings.json` has no SPA URL setting (only `Cors:AllowedOrigins`) |
| What does an empty `Client:BaseUrl` do? | Keeps today's relative `/login` and `/consent`, so existing integration tests (which load `appsettings.json`) stay green; new tests set it with `UseSetting` | 1 | `.sir/lessons.md:10`; architect scratch measurement (`UseSetting` overrides, no doubled slash) |
| Development value? | `http://localhost:5173`, the SPA origin already allowed by CORS | 1 | `src/DMAuth.Web/appsettings.Development.json:11-13` |
| CSRF mechanism? | ASP.NET Core's built-in antiforgery synchronizer token, posted as a hidden form field; a custom request header is impossible because Approve and Deny are native form POSTs the browser must follow | 1 | `ConsentPage.tsx:122-123` (native form POST); `.sir/backlog.md:13` |
| How is the token validated with `AddControllers()` only? | `IAntiforgery.IsRequestValidAsync(HttpContext)` in each action; `[ValidateAntiForgeryToken]` and `UseAntiforgery` were not measured | 1 | Architect scratch build: no token / garbage / other user's token → 400, valid → 302 |
| Will the token work cross-origin? | Yes: cookie `dm_auth_antiforgery` with `SameSite=None`, `Secure`, `HttpOnly`, like `dm_auth_session`; the token GET is a credentialed XHR that CORS lets only configured origins read | 1 | `Program.cs:60-80`, `:123-137`; architect scratch Set-Cookie measurement |
| Is the token bound to the user? | Yes, a token issued to one user is rejected with another user's session | 1 | Architect scratch measurement (400) |
| Deny endpoint shape? | A separate `POST /connect/consent/deny` (authenticated, antiforgery-protected), backed by a new Application `DenyConsent` feature that writes nothing | 4 | Judgment within D4; mirrors `GrantConsent` feature layout |
| Redirect-URI rule for Deny? | The exact ordinal match `client.RedirectUris.Contains(redirectUri)`, as inlined in two handlers, with no shared helper to reuse; a malformed URI is simply "not registered" | 1 | `GrantConsentHandler.cs:48`, `AuthorizeHandler.cs:43` |
| Inactive client on Deny? | 403, as GrantConsent returns | 1 | `GrantConsentHandler` |
| No-store mechanism? | `[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]` on `TokenAsync`; it emits `Cache-Control: no-store, no-cache` and `Pragma: no-cache` on success and on every error the action returns; the framework's 415 for a wrong content type gets neither, accepted at Gate 2 (D3) since a 415 carries no token | 1 | `.sir/backlog.md:21`; architect scratch measurement |
| Do the integration tests need an antiforgery override? | Yes, the factory relaxes only the antiforgery cookie's SecurePolicy to SameAsRequest, beside its session-cookie override, because the test host speaks http | 1 | `tests/DMAuth.Tests.Integration/Common/IntegrationTestFactory.cs` (session-cookie override) |
| Does antiforgery survive App Service restarts and scale-out? | Yes, Data Protection keys are persisted to SQL | 1 | Project architecture notes (Data Protection persistence) |
| Can two tasks build concurrently? | Not two .NET tasks: they share `obj/` and `bin/`, so T2 runs after T1. T3 (npm only) runs alongside either one, because `DM-Auth.sln` holds no client project | 1 | `src/DM-Auth.sln` (6 csproj, no client); architect report |
| Do injected defects collide? | No, each task injects only into its own files, and the only concurrent task uses the other toolchain | 1 | `manifest.json` `owns` |
| Client toolchain in the worktree? | Not installed at base; T3 starts with `npm ci --legacy-peer-deps --prefix src/DMAuth.Client` | 1 | `.sir/lessons.md:9`; probe `'vitest' is not recognized` |

## Contracts

- [`contracts/DenyConsentCommand.cs`](contracts/DenyConsentCommand.cs): the Application command T1 defines and T2 sends, with its validator and handler result rules.
- [`contracts/consent-flow.openapi.yaml`](contracts/consent-flow.openapi.yaml): the HTTP boundary between T2 and T3, covering `authorize` Locations, `getConsentAntiforgeryToken`, `grantConsent` with the token field, `denyConsent`, the cookie and the setting.

## Open questions

None.
