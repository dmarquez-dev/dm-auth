# Client theme and layout

Make DM Auth's pages use the full width of the window, and replace the plain grey and indigo look with the Patch theme, including its connection animations on the dashboard and the consent screen.

## Context

- The user reported two problems: empty space on the right of the main view, and a look that is "a bit sterile/bland". DM Fitness has finished adopting NuGet 0.4.0 and spawned no new work.
- Three rounds of mockups led to the choice. They are at https://claude.ai/artifact/PNcnvdJSfLmHX8uLa46k7y (private to the user). The approved boards are `project/PatchMotionDashboard.dc.html`, `project/PatchMotionConsent.dc.html` and `project/PatchClient.dc.html`. Everything needed from them is written out below, so the link is a reference and not a dependency.
- The empty space comes from width caps in `src/DMAuth.Client/src/pages/`: `DashboardPage.tsx:36` (`max-w-3xl`), `ClientsPage.tsx:12` (`max-w-4xl`), `ConnectedAppsPage.tsx:78` (`max-w-2xl`), and `max-w-xl` at `ProfilePage.tsx:260`, `ClientCreatePage.tsx:151` and `ClientDetailPage.tsx:218`, `:228`, `:246`. Consent (`ConsentPage.tsx:75`, `:84`) and `PublicLayout.tsx` use `max-w-sm`.
- `indigo` classes are in 12 files: `App`, `ProtectedRoute`, `AppLayout`, `PublicLayout` and 8 pages. `ConnectedAppsPage` uses grey and red only. `index.css` holds only the Tailwind import and button cursors.
- `AppLayout` has a fixed `w-56` sidebar at every width. `ConsentPage` repeats `PublicLayout`'s chrome instead of using it.
- The stack is React 19, Vite 8, Tailwind 4 through `@tailwindcss/vite`, TanStack Query, react-hook-form and zod.
- `closeout.mjs preflight` passed: base `main` at `01ec493`, `gh` ready, no CLAUDE.md or auto-memory lines override the PR closeout.

## Decisions

### Answered by the user

- **Track:** Standard. Branch `feat/client-theme-layout`.
- **E1, theme:** Patch, chosen over Vault in the final animated round, and over Keyring, Rosette, Ribbon, Seal and Circuit before that.
- **E2, consent timing:** Allow holds for about 1 second so the connection animation finishes, then sends the form. The option the user accepted also said that Deny, and people who turn off motion, get no wait.

### Scope, accepted at Gate 1

- Remove the width caps and lay each signed-in page out for the space: side-by-side panels on profile, client detail and new client; full-width lists on clients and connected apps; connected apps shown on the dashboard.
- Define the theme once, as tokens in `src/DMAuth.Client/src/index.css`, and move every page and shared component onto it.
- Carry the theme to sign in, create account and consent.
- Stack the navigation above the content on phones.
- Close five rows of `.sir/backlog.md`: line 6 (error states for the `['clients']` queries on dashboard and clients), 43 (`role="alert"` on `errors.root` banners), 50 (labels on redirect URI and display name inputs), 88 (one shared `Spinner`), 90 (tab title and README). Each row carries its own Verify command.

### Defaults, accepted at Gate 1

- Routes, form behaviour and API calls stay as they are. E2's hold is the one agreed exception.
- Patch needs no API change. The `clientId` addition to `GET /api/consents` was for Rosette only and is dropped.
- Fonts ship with the app through npm packages, because the production CSP allows fonts and styles from the site itself only (`infra/iis/dmauth-spa.web.config:12`).
- One theme, with no light and dark switch.
- Text inputs stay inside panels at a readable width.
- Text contrast is at least 4.5:1, with visible keyboard focus.
- Implementers and reviewers run on opus, git operations on haiku.
- Human check: one look at the running app at desktop and phone width, including a real consent. The session starts the API and the client.

### Patch: colour

| Role | Value |
|---|---|
| Page background, input background | `#171C42` |
| Panel background | `#20275A` |
| Consent and public art side, active navigation item | `#2C3571` |
| Panel borders and dividers | `#3D4788` |
| Control borders (inputs, quiet buttons), inactive client line | `#6670AE` |
| Text | `#EEF0FF` |
| Secondary text | `#B3BAE6` |
| Primary: buttons, links, client lines, the user's circle | `#9DB0FF`, text on it `#12173A` |
| Accent: connected-app lines, focus ring, granted app | `#FFB48F`, text on it `#3A1807` |
| Requested permission lines on consent | `#8F9AD6` |
| Danger text / danger border | `#FFA8A0` / `#8A4A63` |
| Active badge, background / text | `#1F4A57` / `#A6F0DC` |
| Inactive badge, background / text | `#3B3F63` / `#D3D6EC` |

### Patch: type and shape

- Headings and names use Red Hat Display at 800; everything else uses Red Hat Text at 400 and 600. Client IDs use the system monospace stack. `@fontsource-variable/red-hat-display` and `@fontsource-variable/red-hat-text` exist on npm (5.3.1, OFL-1.1).
- Sizes: page heading 34px, section headings 18 to 20px, app names 18px, body 15px, small text 13 to 14px. Consent body is 16px.
- Radii: buttons, badges and navigation items are full pills, panels 14px, inputs 10px. Controls are at least 44px high.
- Focus is a 3px solid accent outline with a 2px offset.

### Patch: layout

- A top header replaces the sidebar: DM Auth wordmark, the four navigation links as pills, then email and Sign out. It wraps on narrow screens. Page padding is 40px on desktop.
- **Dashboard:** heading with New client on the right; below it a five-column grid `minmax(260px,1fr) minmax(60px,.45fr) 250px minmax(60px,.45fr) minmax(260px,1fr)`: registered clients, lines, the user's 250px circle (display name, username, Edit profile), lines, apps with access. A full-width client table (name, client ID, type, created, View) sits below. This replaces the stat cards and quick actions.
- **Client detail:** a two-column row (`flex: 3 1 460px` and `flex: 2 1 300px`), with name and redirect URIs on the left, details and allowed scopes on the right, and the danger zone across the full width below. Profile and new client follow the same panel pattern; they were not mocked up.
- **Consent:** two halves that stack when narrow. The art side shows the app's circle, the lines and the user's circle with a status line under them; the other side holds the permissions, Allow, Deny and "Authorizing as". Sign in and create account take the same two halves; they were not mocked up.
- Under 1000px the dashboard lines are hidden and the columns stack: clients, circle, apps, table.
- Lines are SVG curves that are hidden from assistive technology. From a card at height `y` to the circle's centre `c`: `M0 y C50 y 50 c 100 c`, stretched with `preserveAspectRatio="none"` and `vector-effect="non-scaling-stroke"`, 3px wide.

### Patch: motion

Easing is `cubic-bezier(.3,.8,.3,1)` unless stated.

- **Dashboard entrance, once:** each line draws from its start by animating `clip-path` from `inset(0 100% 0 0)` over .65s. Client lines start at .15s and go up in .16s steps; app lines start at .75s with the same step. The circle gives one soft ring pulse, .8s `ease-out` after .7s. It then stays still; nothing loops.
- Inactive clients have a dotted line (`stroke-dasharray` `3 7`) in `#6670AE`.
- Hovering an app, or focusing something in it, thickens its line to 8px over .25s.
- **Revoke:** the line withdraws over .55s and the card fades out over .4s after a .35s delay.
- **Consent, waiting:** one dotted line per requested permission, with the text "<app> is waiting for your decision".
- **Allow:** both buttons are disabled at once and the text becomes "Connecting <app>". Solid accent lines draw over the dotted ones, .8s each, .12s apart. At 1s the app's circle fills with the accent, the user's circle pulses once, the text becomes "Returning to <app>" and the form is sent.
- **Deny:** the dotted lines withdraw over .5s, the app's circle dims to 60%, the text becomes "Returning to <app> without access", and the form is sent immediately.
- **Reduced motion:** with `prefers-reduced-motion: reduce` nothing animates or transitions, and Allow submits with no hold.
- The mockups' Replay buttons are not part of the product.

### Constraints for the spec phase

- **The consent animation is not a progress report.** Allow is a native form POST (`ConsentPage.tsx:141`) so the browser follows the server's redirect, and nothing comes back before the page leaves. It must stay a native POST with the same fields. Holding the submit and then calling `form.submit()` on the same form keeps that.
- The hold needs protection from three things: a second press during the second, unmounting while the timer runs, and coming Back to a page restored from the browser cache with its buttons still disabled.
- The requester's name can be missing; consent then says "An application" and must not be blocked (`ConsentPage.tsx:49`). The art and status text follow the same rule and never show the client ID.
- The number of permissions varies, so consent lines are computed and not fixed at four.
- Dashboard card counts vary, so line heights are computed too. The wired layout needs a cap or a fallback for more than a few apps, and an empty, loading and error state on each side. The exact cap is open: resolve it in the spec and show it at Gate 2.
- Dashboard Revoke follows `ConnectedAppsPage`: no confirmation step, an `aria-label` of `Revoke <app>`, errors in a `role="alert"`, focus moved to a heading, and the `['consents']` query refreshed. The card may leave only after the server confirms, and the refresh must not cut the animation off.
- `AppVersion` is not in the mockups but stays on the signed-in and public layouts.
- `tests/e2e` is not run by `npm run test`. Its specs constrain the markup: `fixtures/auth.ts:44` expects the email inside `nav`; `consent.spec.ts:57` uses `getByText` for the app name, which fails if several elements match, and the new design shows the name in more than one place; `clients.spec.ts` uses `getByLabel('Name')`, the `https://example.com/callback` placeholder and several button names; `profile.spec.ts` reads the email and username inside `main`. Keep the markup compatible or update the specs in the same change.
- The CSP blocks `data:` fonts as well as remote ones. Vite inlines small assets as `data:` by default, so the build output must be checked for inlined font files. The CSP is only observable on the deployed host.
- Install with `npm ci --legacy-peer-deps`. Run the API with `--launch-profile https`. Port 5173 may be taken.

### Checked on the mockups, not on the product

- The Patch dashboard and consent mockups ran on the canvas's own runtime: entrance, revoke, allow and deny behaved as described, and the dashboard settled with no animation still running.
- At 390px neither animated screen overflowed, and with reduced motion nothing animated.
- A 12-pair text contrast check passed at 4.5:1.
