# Client failure feedback

When something fails in the DM Auth web client (an expired session, a sign-out, a copy, the consent setup), the user is told at once and correctly, and the one-time secret dialog works from the keyboard.

## Context

The user asked for the next unit of work from the backlog, to refine the DM Auth experience, and left the choice to the session. This session takes five rows of `.sir/backlog.md`. All citations below were read at 5a667b7.

- Line 5 (audit FE-006): the 401 interceptor in `src/DMAuth.Client/src/api/client.ts:58-60` exempts `/api/users/me` and `/api/users/me/change-password` by URL alone. `userApi.updateProfile` is `PUT /api/users/me` (`src/DMAuth.Client/src/api/userApi.ts:21-22`), so an expired session during a profile save shows "Failed to update profile." (`src/DMAuth.Client/src/pages/ProfilePage.tsx:230-235`) with no redirect. The interceptor tests in `src/DMAuth.Client/src/api/client.test.ts:51-65` build error configs that carry a `url` and no `method`.
- Line 6 (audit FE-009): `logout` in `src/DMAuth.Client/src/auth/AuthProvider.tsx:20-24` awaits `authApi.logout()` with no error handling, and the Sign out button passes it straight to `onClick` (`src/DMAuth.Client/src/components/AppLayout.tsx:43`). A failed request becomes an unhandled rejection and the user sees nothing. The API's logout endpoint is `[Authorize]` (`src/DMAuth.Web/Users/UserController.cs:109-110`), so an expired session answers 401 and the interceptor already sends the browser to `/login?returnUrl=...`.
- Line 7 (audit FE-010): `copy` in `src/DMAuth.Client/src/pages/ClientCreatePage.tsx:33-37` does not await `navigator.clipboard.writeText` and sets "Copied!" whatever the outcome. The dialog shows a client secret that is not shown again.
- Line 46 (audit FE-018): half done already. `DeleteConfirmModal` (`src/DMAuth.Client/src/pages/ClientDetailPage.tsx:26-104`) has `role="dialog"`, `aria-modal`, a labelled name, a focus cycle, Escape and focus return. `SecretModal` (`src/DMAuth.Client/src/pages/ClientCreatePage.tsx:24-88`) has none of these.
- Line 102: the antiforgery query in `src/DMAuth.Client/src/pages/ConsentPage.tsx:47-51` sets no `retry`, and the app's query client (`src/DMAuth.Client/src/main.tsx:13-19`) keeps TanStack Query's default, so the alert appears only after the retries. `src/DMAuth.Client/src/test/renderWithProviders.tsx:24` sets `retry: false`, which hides this from the current tests.

Playwright specs that touch these surfaces: `src/DMAuth.Client/tests/e2e/auth.spec.ts:95` (Sign out) and `src/DMAuth.Client/tests/e2e/clients.spec.ts:23` (the "client registered" text).

## Decisions

- D1. Track Standard, confirmed at Gate 1. Branch `fix/client-failure-feedback`, PR mode, `gh` ready.
- D2. The 401 exemption matches method and URL: `GET /api/users/me` and `POST /api/users/me/change-password` only. `PUT /api/users/me` gets the session-expiry redirect.
- D3. A failed sign-out keeps the user on the page, shows an error, and leaves the Sign out button working. It does not clear the query cache or go to `/login`, because the session cookie may still be valid.
- D4. A 401 on sign-out counts as already signed out: the user goes to the sign-in page and sees no error.
- D5. "Copied!" shows only after `writeText` succeeds. A failed copy leaves the value on screen and asks the user to select and copy it by hand.
- D6. The Client registered dialog is a real dialog: named, focus moved into it on open and kept inside it. Escape closes it only when it shows no secret, so one keypress cannot lose a secret. This narrows backlog line 46.
- D7. The consent antiforgery query shows its alert on the first failure, with no retries. Its test uses a query client that keeps the default retry.
- D8. The client only: no API, database or deployment change.
- D9. If the work passes, Gate 3 removes the backlog rows at lines 5, 6, 7, 46 and 102 (line numbers at 5a667b7).
- D10. Two human checks at Gate 3, on a local stack with the API on the `https` launch profile and the Vite dev server: (H1) signing out with the API stopped shows the error; (H2) the Client registered dialog keeps keyboard focus and its Copy buttons work.
- D11. Not in scope: every other backlog row, including the inline error extraction in `ClientCreatePage.tsx` and `ProfilePage.tsx` (line 41) and the interceptor tests' use of Axios internals (line 9).
