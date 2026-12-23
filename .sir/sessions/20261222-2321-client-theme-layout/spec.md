# Client theme and layout

Every DM Auth page uses the full width of the window and wears the Patch theme, with its connection animations on the dashboard and the consent screen.

## Context

The client (`src/DMAuth.Client`) caps every signed-in page between `max-w-xl` and `max-w-4xl` beside a fixed sidebar, which leaves the right of the window empty, and its grey and indigo styling is repeated class by class in 12 files. The user chose the Patch theme from animated mockups. Its colours, type, layout and motion are written out in `discussion.md` and carried into the contracts here.

## Definition of done

1. No signed-in page has a width cap on its page container. Profile, client detail and new client lay their panels side by side on a wide window; clients and connected apps use the full width.
2. The Patch colours, fonts, radii, 1000px breakpoint and animations are defined once in `src/index.css`, and no page or shared component uses a Tailwind default-palette colour class.
3. Red Hat Display and Red Hat Text are served by the app itself, and the production build holds no `data:` font.
4. Every signed-in page has the top header: wordmark, four navigation links, email, Sign out. It wraps on a narrow window, and `AppVersion` still shows.
5. The dashboard shows registered clients, the user's circle and connected apps joined by lines, with the client table below. Each side has a loading, an empty and an error state, and handles more items than it draws.
6. The dashboard lines draw once on arrival and then stay still. Inactive clients have a dotted line. Hovering or focusing an app thickens its line.
7. Revoking an app on the dashboard removes its card only after the server confirms, plays the withdrawal in full, moves focus to a heading and refreshes the list. A failure shows an alert and keeps the card.
8. The consent screen has the two halves, with one dotted line per requested permission and a status line under the circles. The client ID is never shown.
9. Allow disables both buttons at once, plays the connection and submits the same native POST, with the same fields, after 1 second. Deny submits immediately.
10. The hold survives a second press, an unmount during the wait, and a return through the browser's Back button.
11. With reduced motion requested, nothing animates or transitions and Allow submits with no hold.
12. Sign in and create account use the same two halves in the Patch theme.
13. Below 1000px the dashboard lines are hidden and its columns stack in the order clients, circle, apps, table. No page scrolls sideways at 390px.
14. Text contrast is at least 4.5:1 for every text and background pair in the theme, and keyboard focus shows the accent outline.
15. A failed client list shows an error with a retry on the clients page and an error on the dashboard, never an empty list or a zero.
16. Every `errors.root` banner has `role="alert"`.
17. Every redirect URI input and the profile display name input has an associated label.
18. One `Spinner` component, with `role="status"` and a hidden "Loading…" label, replaces the four copies.
19. The tab title is "DM Auth" and the client README describes this client.
20. The Playwright specs match the new markup.
21. Lint reports no errors, and the unit tests and the production build pass.
22. The five backlog rows this session closes are removed from `.sir/backlog.md`.
23. A person has seen the running app at desktop and phone width, including a real consent.
24. On the dev server, loading `/connected-apps` opens the page, and the API's `/connect/` addresses still reach the API.

## Scope

Everything under `src/DMAuth.Client` that the definition of done names, and project text the change makes false.

### Not in scope

- Any API, route, form validation or request change. The 1 second hold on Allow is the one behaviour change.
- A light theme or a theme switch.
- Per-route tab titles.
- Drawing a line for every item when a side holds more than the dashboard shows.

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| How many cards does each side of the dashboard draw? | Four. Above that, the four are shown with a link to the full list and its count. Clients: active first, then newest. Apps: newest grant first. | 4, assumption | The approved mockup drew up to four per side; the full client list is in the table below, and apps have `/connected-apps` |
| How are line heights computed without inline styles? | Cards sit in equal-height rows, so card `i` of `n` is centred at `(i + 0.5) * 100 / n` in the SVG's own coordinates. Nothing is measured in the browser. | 1, repo | `.sir/disciplines/typescript-style.md`, Styling: no inline `style` prop |
| How are line delays set without inline styles? | A fixed class per position. Four per side makes the set finite; on consent, every line after the fourth shares the fourth's delay. | 1, repo | Same rule |
| Which breakpoint is "under 1000px"? | One theme breakpoint at 1000px, used wherever the layout stacks. | 1, repo | `discussion.md`, Patch: layout |
| What happens to a restored page? | A `pageshow` event with `persisted` true resets the consent screen to waiting, with its buttons enabled. | 4, assumption | `discussion.md`, constraints: the hold needs this protection |
| How long does the dashboard keep a revoked card? | Until its animation ends, 750ms (.4s after a .35s delay), then the list is refreshed. With reduced motion, at once. | 1, repo | `discussion.md`, Patch: motion |
| Does the tab title change per route? | No. It is "DM Auth" everywhere. | 1, repo | `.sir/backlog.md:90` asks for the product title and calls per-route "ideally" |
| Do the e2e specs run in this session? | They are listed and type-checked during implementation, and run against the live stack at Gate 3 with the human check. | 1, repo | `.sir/lessons.md:63`, they need the API running with `--launch-profile https` |
| Can tasks test, lint and build at the same time in one worktree? | Unit tests on a task's own files, lint, type checks and browser checks: yes. `npm run build`: no, because its output folder is shared, so only T1 and T7 build and both run alone. | 1, repo | The architect ran three test runs, lint and types together, exit 0; `src/DMAuth.Client/tsconfig.app.json` |
| Do any tasks inject defects into files another task reads? | None that needs ordering. T3 to T6 inject only into their own files. | 1, repo | `owns` in `manifest.json` |
| How are shared button and panel styles written? | As Tailwind `@utility` classes in `src/index.css`. | 1, repo | `.sir/disciplines/typescript-style.md`, Styling |
| What happens to Tailwind's own colours? | They are removed, so a leftover grey or indigo class has no effect. | 4, assumption | Definition of done 2 |
| What does consent say without a client name? | "An application" alone or at the start of a sentence, "an application" inside one. | 1, repo | `src/DMAuth.Client/src/pages/ConsentPage.tsx:98` |
| Dashboard headings, and the shape of the consent lines? | "Clients you registered" and "Apps with access to you"; arcs from circle to circle, spread by permission. | 1, repo | The approved mockups named in `discussion.md` |
| Hover colours? | Primary buttons turn to the text colour; quiet and danger buttons get the lighter indigo background. | 4, assumption | Not in the mockups |
| Panel order on profile, new client and client detail? | As the table in `contracts/screens.md` sets out. | 4, assumption | `discussion.md`, Patch: layout; profile and new client were not mocked up |
| What if the user leaves the dashboard while a card is withdrawing? | The list refreshes at once, so no other page shows the revoked app. | 4, assumption | `discussion.md`, constraints |
| How is the production content policy checked before deployment? | The built client is served locally with the policy from `infra/iis/dmauth-spa.web.config`, and the browser must report no violation. | 1, repo | `infra/iis/dmauth-spa.web.config:12` |
| Do control borders meet the 3:1 guideline for non-text? | Input and quiet button borders are 3.00:1 on panels. The danger button's border is 2.16:1; its label carries it. The palette is kept as approved. | 1, repo | `discussion.md`, Patch: colour; ratios measured by the architect |

## Contracts

- [theme.css](contracts/theme.css): every token, animation and shared class in `index.css`.
- [components.ts](contracts/components.ts): the shared components and helpers, their owners and consumers.
- [screens.md](contracts/screens.md): what each screen shows, the dashboard's revoke sequence and the consent states.
- [checks.md](contracts/checks.md): the commands the criteria name, and how a browser check is run.

## Open questions

None. Answered at Gate 2: the session installs the client's packages in the worktree with `npm ci --legacy-peer-deps`; T1 fixes the dev-server address clash (item 24); the orchestrator proves items 22 and 23 at Gate 3, and runs the Playwright tests against the local API, which adds test accounts to the local database.
