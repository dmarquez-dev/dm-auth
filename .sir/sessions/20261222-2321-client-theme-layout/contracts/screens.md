<!-- frozen: 20261222-2321-client-theme-layout, Gate 2 -->

# Screens

What each screen shows and does. Colours, sizes and animations are the names in `theme.css`; shared components are in `components.ts`. Text in quotes is exact.

## Every page

- No page container has a width cap. A `field` caps itself, and a dialog may have a cap.
- Panels sit side by side from the `wide` breakpoint and stack below it. No page scrolls sideways at 390px.
- A page's `h1` uses `title`, a section's heading uses `heading`, and an app's or client's name uses `name`.
- `outline-none` appears only on a heading with `tabIndex={-1}`, which takes focus from code.
- An `errors.root` banner keeps its condition, `errors.root && (`, at the end of one line and `<p role="alert"` at the start of the next. The backlog's check for these banners reads exactly that.
- Text and background pairs that may be used: `ink`, `muted`, `primary`, `danger` or `accent` on `page`, `panel` or `art`; `on-primary` on `primary` or `ink`; `on-accent` on `accent`; `on-active` on `active`; `on-inactive` on `inactive`.

## Signed-in layout (T2)

- `<header>` holds one `<nav aria-label="Main">`, and the nav holds everything in the header: the "DM Auth" wordmark, the links "Dashboard", "Clients", "Connected apps" and "Profile", the user's email, and the "Sign out" button. The email appears once in the nav. The active link has the `art` background.
- `<main>` spans the window with 40px side padding from the `wide` breakpoint and 16px below it. The document scrolls, not `<main>`.
- `AppVersion` is in a `<footer>` after `<main>`.

## Sign in and create account (T2 layout, T3 pages)

- `PublicLayout` is a `SplitScreen`. Its art is two circles joined by still lines, with no form labels or animation. The left circle reads "DM" and the right one "Auth", and there is no other wordmark on these pages. Assistive technology gets the art as one image named "DM Auth". `AppVersion` is under the form.

## Lists (T3)

- Clients: when the list fails, an alert "Could not load your clients." and a "Try again" button that fetches it again. Neither "No clients yet." nor a table shows then.
- While the client list loads, its placeholders are in one element with `role="status"` labelled "Loading clients".
- Connected apps: cards in a grid that fills the width. Revoke keeps its present behaviour.

## Client detail, new client, profile (T4)

From the `wide` breakpoint, two columns with widths 3 to 2:

| Page | Left | Right | Full width below |
|---|---|---|---|
| Client detail | Name; Redirect URIs | Details (type, status, created); Allowed scopes | Banners, "Save changes" and "Discard"; then Danger zone |
| New client | Name; Redirect URIs | Client type; Allowed scopes | Banners, "Register client" and "Cancel" |
| Profile | Display name; Change password | Account | Danger zone |

- Redirect URI inputs have `aria-label` "Redirect URI 1", "Redirect URI 2" and so on. The placeholder on new client stays `https://example.com/callback`.
- While client detail loads, its placeholders are in one element with `role="status"` labelled "Loading client".
- The profile's display name input has an `id` and a `<label htmlFor>` "Display name".

## Dashboard (T5)

`pages/DashboardPage.tsx` holds the queries, the sorting and the revoke sequence. `components/ConnectionBoard.tsx` draws the five columns from props.

- `h1` "Welcome back, {displayName}", the line "Every app that signs in through DM Auth, and every app you let in.", and a "New client" link to `/clients/new`.
- From the `wide` breakpoint, five columns: `minmax(260px,1fr) minmax(60px,.45fr) 250px minmax(60px,.45fr) minmax(260px,1fr)`, holding clients, lines, circle, lines, apps, with no column gap. The circle is 250px across and centred in its column.
- Two sections, each named by its `h2`: "Clients you registered" and "Apps with access to you". Between them, the user's circle: display name, username, and an "Edit profile" link to `/profile`. A press anywhere on the circle follows that link. Hovering the circle, or keyboard focus on its link, gives it a shadow and grows it slightly, over about .2s; its column, the lines and the sections around it stay where they are. With reduced motion it does not grow.
- A section labelled "Client list" with a `ClientTable` of every client, without status. It is absent while the client list is loading, empty or failed.
- Document order, which is also the stacked order: clients, circle, apps, table.

| Side | Loading, `role="status"` labelled | Empty | Failed, `role="alert"` |
|---|---|---|---|
| Clients | "Loading clients" | "No clients yet." and a link "Register your first client" to `/clients/new` | "Could not load your clients." |
| Apps | "Loading connected apps" | "You have not connected any apps." | "Could not load your connected apps." |

- The two sides load and fail independently.
- A clients list that failed to refresh over an empty cached list shows the failed state, not the empty one. One that failed over cached clients keeps them.
- Order: clients active first, then newest `createdAt`; apps newest `grantedAt`. The table uses the clients' order.
- Each side draws its first four cards. With five or more, a link follows them: "View all {n} clients" to `/clients`, or "View all {n} connected apps" to `/connected-apps`.
- Each card is an `<article>` named by the client's or app's name. A client card shows type and an "Active" or "Inactive" badge. An app card shows "Granted {date}" and a "Revoke" button labelled "Revoke {name}".
- Cards sit in equal-height rows that together match the height of the lines' box. Space between cards is padding inside the rows, not a grid gap, or the lines miss the card centres.
- One line per drawn card: tone `client` or `inactive` on the left, `app` on the right, drawn once with `animate-line-draw` and its `line-delay-*` class. The circle has `animate-ring-late`. Lines are keyed by client or consent id, so a refresh does not draw them again. Lines are hidden below the `wide` breakpoint.
- A client card's name is a link to `/clients/{clientId}`, and a press anywhere on the card follows it. An app card has no page to open; its only control is Revoke.
- Hovering a client or app card, or focus inside it, makes that card's line thick, and the card takes the `art` background and a shadow and lifts slightly, over about .2s. With reduced motion the card does not move. A card on its way out does not lift.

Revoke, in order:

1. The press calls `consentApi.revokeConsent`. Every Revoke button is disabled until step 4 is done or the call fails.
2. If the call fails, an alert shows the API's message, or "Failed to revoke access.", the card stays, and the buttons are enabled again. Focus returns to the Revoke button that was pressed, unless the user has moved it elsewhere. The alert goes when another revoke starts.
3. If it succeeds, a `['consents']` fetch still in flight is cancelled, focus moves to the "Apps with access to you" heading, the line gets `animate-line-withdraw` and the card `animate-card-leave`.
4. 750ms after the success the card leaves the document and `['consents']` is refreshed. The card does not come back while the refresh runs. With reduced motion, step 4 follows the success at once.
5. If the page unmounts during the 750ms, the timer is cleared and `['consents']` is refreshed at once, so no other page lists the revoked app.

## Consent (T6)

`components/useConsentDecision.ts` holds the states and the timer. `components/ConsentArt.tsx` draws the circles and lines. The page keeps the two forms, their fields, their `action` and `method`, and their labels "Approve access" and "Deny access".

- Art half: the app's circle, the lines, the user's circle, and under them one `<p role="status">` with the status text.
- Other half: `h1` "Authorize access"; a paragraph reading "{app} is requesting access to your account"; "Requested permissions" and their list; the "Allow access" and "Deny" buttons; "Authorizing as {user}". Body text here is 16px (`text-base`).
- The missing-parameters message, the redirect to sign in and the antiforgery alert keep their present text and behaviour.
- `{app}` is the client's name. Without one it is "An application" at the start of a sentence or alone, and "an application" inside one. The client ID never appears in text.

| State | Status text | Buttons | Art |
|---|---|---|---|
| waiting | "{app} is waiting for your decision" | enabled once the antiforgery token is in | one `request` line per requested scope |
| connecting | "Connecting {app}" | disabled | one `grant` line over each `request` line, with `animate-line-connect` and `line-delay-grant-*` |
| returning | "Returning to {app}" | disabled | the app's circle turns `accent` over .4s; the user's circle has `animate-ring` |
| denied | "Returning to {app} without access" | disabled | the `request` lines get `animate-line-recede`; the app's circle goes to 60% opacity over .4s |

- **Allow:** the submit is held, waiting becomes connecting, and 1000ms later connecting becomes returning and `submit()` is called once on the same form.
- **Allow with reduced motion:** the submit is not held. The browser sends the form itself and the state becomes returning. The preference is read at the press.
- **Deny:** the submit is never held. The state becomes denied.
- A submit in any state but waiting is cancelled and does nothing more.
- Unmounting clears the timer, and the form is not sent.
- A `pageshow` event whose `persisted` is true clears the timer and returns to waiting from any state. One whose `persisted` is false changes nothing.
