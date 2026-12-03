# Consent screen shows the client name

Show the requesting OAuth client's registered name (`Client.ClientName`) on the consent screen instead of its `client_id`.

## Context

- DM Fitness ran its OIDC sign-in against a local/dev DM Auth instance and it largely succeeded; the consent page, reached at `/consent?client_id=dmauth_JU2S1OG0e58NvC-v8ULsFQ&redirect_uri=http://localhost:5080/signin-oidc&scope=openid profile email offline_access&...`, labelled the requester with the raw `client_id` rather than the client's name. Part of clearing backlog items to get DM Auth ready for external integrations.
- Cause: `src/DMAuth.Client/src/pages/ConsentPage.tsx:88` renders `clientId`, read from the `client_id` query parameter at `:32`. The page calls only `consentApi.getAntiforgeryToken` (`src/DMAuth.Client/src/api/consentApi.ts:5-6`), so it has no source for the name.
- The name exists server-side: `src/DMAuth.Domain/Entities/Client/Client.cs:20` declares `ClientName`, and `IClientRepository.FindByClientIdAsync` resolves a client by its public id (used at `src/DMAuth.Application/Features/Auth/GetAuthorizationDetails/GetAuthorizationDetailsHandler.cs:21`). `GetAuthorizationDetailsResponse` carries only `IsConsentRequired` (`GetAuthorizationDetailsResponse.cs:12-13`) and is used internally by `/connect/authorize` (`src/DMAuth.Web/Auth/AuthController.cs:105`), not exposed to the SPA.
- Existing consent endpoints on `AuthController` (`[Route("connect")]`, `:42`): `GET consent/antiforgery` (`[Authorize]`, `:140-141`), `POST consent` (`:166-167`), `POST consent/deny` (`:222-223`).
- No `.sir/backlog.md` row covers this label (rows matching ConsentPage / client name: `:10`, `:28`, `:31`, `:62`, `:108`, `:142`, `:144`, none about it). Row `:142` (antiforgery query `retry: false`) touches the same `useQuery` area of `ConsentPage.tsx` and row `:62` (wrap `/consent` in `ProtectedRoute`) the same page; neither is in this session's scope unless the spec phase finds it free.
- Preflight: PR mode, `gh` ready, no CLAUDE.md or auto-memory override lines.

## Decisions

- Track: Standard (Gate 1, approved). Branch type `fix`, proposed branch `fix/consent-client-name`.
- Add an authenticated read under `/connect/consent` that resolves a `client_id` to its display name, backed by a new Application query over `IClientRepository.FindByClientIdAsync`; cookie-authenticated like `consent/antiforgery`; returns 404 for an unknown `client_id`.
- The SPA fetches it through `consentApi` and `ConsentPage` shows the client name, keeping the `client_id` as secondary detail.
- While the name loads, or if its fetch fails, the page falls back to the `client_id`, so the label never blocks consent.
- Tests at three levels: Application unit, Web integration, ConsentPage Vitest — found, unknown and failed-fetch cases.
- One human check: re-run DM Fitness against the local instance and confirm the consent screen names the client.
