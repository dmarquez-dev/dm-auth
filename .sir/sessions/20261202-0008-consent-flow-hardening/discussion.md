# Consent flow hardening

Make the authorize → sign-in → consent leg of DM Auth work and be safe when an external
application (such as DM Fitness: .NET API + React SPA) starts it at the API host: redirects
built from the SPA's base URL, a Deny that the server validates, consent protected against
cross-site submission, and `Cache-Control: no-store` on token responses.

## Context

- The user is clearing backlog items toward DM Auth readiness for external application
  integrations. The previous session, `20261124-0129-external-sso-readiness`, fixed the build,
  the test runners, the consent form action, login `returnUrl`, redirect-URI query handling and
  confidential-client secrets; its D8 deferred FE-002 (`.sir/backlog.md:13`), FE-001 (`:12`),
  IW-003 (`:21`), DA-004 (`:6`) and RP-003 (`:27`), and it appended `:146` (architect finding F1).
- Confirmed at base `15a5790` in this phase:
  - `src/DMAuth.Web/Auth/AuthController.cs:72` — `return Redirect($"/login{returnUrl}");` and
    `:290` — `return $"/consent{QueryString.Create(pairs)}";`, both API-relative (`:146`).
  - `src/DMAuth.Client/src/pages/ConsentPage.tsx:30` reads `redirect_uri` from the query and `:63`
    builds the Deny redirect with `new URL(redirectUri)` in the browser (FE-001, `:12`).
  - `grep -rn -i 'antiforgery' src/DMAuth.Web --include=*.cs | wc -l` prints 0 (FE-002, `:13`).
  - `grep -n 'ResponseCache\|NoStore' src/DMAuth.Web/Auth/AuthController.cs` prints nothing (IW-003, `:21`).
- The API and the SPA are on different hosts in production (Static Web Apps for the SPA, App
  Service for the API); the session cookie is `SameSite=None` (project memory, architecture notes).
- PR mode, `gh` ready, no `CLAUDE.md` or auto-memory line overrides the PR closeout (preflight output).

## Decisions

- D1. Track: Standard (Gate 1).
- D2. Scope (Gate 1, E1, answered "4 rows"): exactly these backlog rows —
  `:146` (AuthController SPA redirects), `:12` (FE-001 server-side Deny), `:13` (FE-002/IW-002
  consent CSRF), `:21` (IW-003 token no-store). Each row's own Verify step is its acceptance
  criterion's basis.
- D3. The SPA base URL is a declared, non-secret setting (the row suggests `Client:BaseUrl`), with
  a safe default in `appsettings.json` and per-environment values; the spec settles the name from
  existing settings.
- D4. Deny goes to the server, which redirects with `error=access_denied` (and `state`) only to a
  redirect URI registered for the client; an unregistered or malformed URI never produces a redirect.
- D5. Consent CSRF: the server rejects a `POST /connect/consent` without a valid antiforgery token
  or required custom header; the spec chooses the mechanism, which must work cross-origin with the
  `SameSite=None` cookie.
- D6. Each fix gets a test that fails before it and passes after.
- D7. Out of scope, left in the backlog: `:147` client_secret_basic, `:6` DA-004 revoke client
  binding, `:5` DA-003 inactive users, `:27` RP-003 CI test gate, `:14` FE-003 deployed human check.
- D8. Closed rows are removed from `.sir/backlog.md` at Gate 3.
- D9. Branch `fix/consent-flow-hardening`, branch type `fix`.

## Escalations

- E1 (asked inside Gate 1, reason `ambiguous`): "How wide should this unit be?" Options:
  (1) the 4 rows — recommended; (2) 2 rows, `:146` + `:12`; (3) 6 rows, + `:147` and `:6`.
  Answer: the 4 rows. To be recorded in `state.json`'s `escalations` at spec setup.
