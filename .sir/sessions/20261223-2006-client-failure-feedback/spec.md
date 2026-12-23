# Client failure feedback

When something fails in the DM Auth web client, the user is told at once and correctly, and the one-time secret dialog works from the keyboard.

## Context

Five backlog rows describe places where the client hides a failure or reports the wrong thing. All were read at 5a667b7:

- An expired session during a profile save shows "Failed to update profile." and does not go to sign-in, because the 401 interceptor exempts `/api/users/me` by URL alone.
- A failed sign-out does nothing the user can see.
- The Client registered dialog says "Copied!" even when the copy failed. It shows a secret that is never shown again.
- That dialog has no dialog role, name or focus handling.
- The consent page hides a failed setup until several retries have passed.

## Definition of done

1. `PUT /api/users/me` answering 401 sends the browser to `/login?returnUrl=<current path>`.
2. `GET /api/users/me` and `POST /api/users/me/change-password` answering 401 still do not redirect.
3. A sign-out that fails with anything but 401 shows "Could not sign you out. Try again." in an alert. The user stays on the page with the query cache intact, no unhandled rejection occurs, and pressing Sign out again works: a second attempt that succeeds goes to `/login`.
4. A sign-out answering 401 goes to `/login` and shows no error.
5. "Copied!" appears only after `writeText` succeeds.
6. A failed copy, a missing clipboard included, shows "Could not copy. Select the value and copy it by hand." and never "Copied!". The full value stays on screen.
7. The Client registered dialog has the dialog role and is named by its heading. It takes focus when it opens, and Tab and Shift+Tab keep focus inside it.
8. Escape closes the dialog when it shows no secret and does nothing when it shows one.
9. The consent page shows its alert after one failed antiforgery request, on a query client that keeps the default retry.
10. `npm run lint` reports 0 errors and at most the 8 warnings measured at base, the full unit suite passes, and `npm run build` succeeds.
11. Apart from the session's own records, only files under `src/DMAuth.Client` change.
12. The Playwright auth and clients specs pass on a local stack.
13. H1 (human check): with the API stopped, pressing Sign out shows the error in the page, and the page stays where it is.
14. H2 (human check): with a confidential client just registered, repeated Tab and Shift+Tab stay on the dialog's own buttons, Escape leaves the dialog open, one click on the secret selects all of it, and each Copy button puts the matching value on the clipboard.

## Scope

The web client in `src/DMAuth.Client`: the response interceptor, sign-out, the Client registered dialog, the consent page's antiforgery query, and their unit tests.

If the work passes, Gate 3 removes the five backlog rows FE-006, FE-009, FE-010 and FE-018 from the 20261123-0703 audit, and the antiforgery retry row from 20261202-0008.

### Not in scope

- API, database and deployment changes.
- Every other backlog row, including the inline error extraction in `ClientCreatePage.tsx` and `ProfilePage.tsx` and the interceptor tests' use of Axios internals.
- The delete dialog in `ClientDetailPage.tsx`, which already has these behaviours.

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| Where does a 401 on sign-out land? | On plain `/login`, by the same path as a successful sign-out. That replaces the interceptor's `returnUrl` address: someone who asked to leave needs no way back. | 4 | `src/DMAuth.Client/src/auth/AuthProvider.tsx:20-24`; D4 |
| How is a failed sign-out shown? | A `role="alert"` `banner-danger` message in the signed-in layout. A new attempt removes the old message. | 1 | `.sir/disciplines/react.md:60`; `src/DMAuth.Client/src/pages/ClientDetailPage.tsx`, the delete dialog's alert |
| What if a request has no method? | It is not exempt from the redirect. The method is compared without regard to case. | 4 | `src/DMAuth.Client/src/api/client.test.ts:51-65` builds configs with no method; those tests gain one |
| Is a missing clipboard a failed copy? | Yes. `navigator.clipboard` is undefined on an insecure origin, and the user needs the same message. | 4 | D5; `src/DMAuth.Client/src/pages/ClientCreatePage.tsx:33-37` |
| Native `<dialog>` or `role="dialog"`? | `role="dialog"`, as the delete dialog does. Chrome's guidance says a blocked close is not reliable for repeated Escape presses, so a native dialog could lose the secret. | 3 | `src/DMAuth.Client/src/pages/ClientDetailPage.tsx:26-104`; https://developer.chrome.com/docs/modern-web-guidance/guides/ui-components/dialog.md |
| What takes focus when the dialog opens? | The dialog itself, not a button, so a stray Enter cannot press Done and lose the secret. | 4 | D6 |
| What does Escape do with no secret? | The same as Done. | 4 | D6; `handleModalClose` in `ClientCreatePage.tsx:143-145` |
| Can the user select the whole value by hand? | The ID and the secret wrap instead of being cut short, and one click selects the whole value. A secret is 43 characters. | 1 | `src/DMAuth.Application/Features/Clients/Register/RegisterClientHandler.cs:61` (32 bytes, Base64Url); `truncate` at `ClientCreatePage.tsx:53,67` |
| How does a test keep the default retry? | `renderWithProviders` gains an opt-in. Its current default stays. | 1 | `src/DMAuth.Client/src/test/renderWithProviders.tsx:24` |
| May `AuthProvider` check for a 401 itself? | Yes, in `logout` only. The project rule keeps 401 handling in the interceptor; D4 needs this one exception, because otherwise a 401 on sign-out would show an error. | 4 | `.sir/disciplines/react.md:43`; D4 |
| Can the tasks run at the same time? | No. Their files do not overlap, but each task's tests load files another task changes, and every task breaks code on purpose to prove its tests. They run one after another. | 1 | `src/DMAuth.Client/src/test/renderWithProviders.tsx:6` loads `AuthProvider`; `src/DMAuth.Client/src/pages/ConsentPage.tsx:5` loads `api/client` |

## Contracts

None: each interface sits inside one task.

## Open questions

None.
