# DM Auth client

The React single-page app of DM Auth: sign in, create account, the consent screen, and the signed-in pages for registered clients, connected apps and the profile. It is built with Vite, TypeScript and Tailwind CSS, and talks to the API in `src/DMAuth.Web`.

## Install

Run every command here from `src/DMAuth.Client`. CI uses Node.js 24.

```bash
npm ci --legacy-peer-deps
```

This is the command CI runs.

## Scripts

| Command | What it does |
|---|---|
| `npm run dev` | Starts the Vite development server, by default on `http://localhost:5173`. |
| `npm run build` | Type-checks with `tsc -b`, then builds into `dist/`. |
| `npm run preview` | Serves the build in `dist/` locally. |
| `npm run lint` | Runs ESLint over the client. |
| `npm run test` | Runs the Vitest unit and component tests once. |
| `npm run test:watch` | Runs them in watch mode. |
| `npm run test:coverage` | Runs them once and writes a coverage report to `coverage/`. |
| `npm run e2e` | Runs the Playwright tests in `tests/e2e/`. |
| `npm run e2e:ui` | Opens them in Playwright's UI mode. |

The development server passes requests for `/api`, `/connect/` and `/.well-known` to the API at `https://localhost:7259` (`vite.config.ts`), so start the API first.

The Playwright tests need that API too, and Chromium, installed once with `npx playwright install chromium`. They start the development server if it is not already running. Set `PLAYWRIGHT_BASE_URL` to test another address.

## Environment variables

Both are optional. Vite writes their values into the build, so changing one means building again.

| Variable | What it sets | When unset or empty |
|---|---|---|
| `VITE_API_BASE_URL` | The API's base URL, such as `https://api.example.com`. Read in `src/api/client.ts`. | Requests go to the page's own origin, which in development is the proxy above. |
| `VITE_APP_VERSION` | The version in the page footer and under the sign-in and create-account forms. Read in `src/components/AppVersion.tsx`. | `1.0.0-dev` |

## Theme

The theme is one file, `src/index.css`. There is no `tailwind.config` file.

- `@theme` holds the colors, fonts, text sizes, corner radii, animations and the `wide:` breakpoint (1000px), below which side-by-side panels stack.
- Tailwind's default colors are removed. Only the colors named in that file produce CSS, so a class such as `bg-blue-500` does nothing.
- The shared styles are `@utility` classes in the same file, such as `panel`, `btn-primary`, `field` and `badge-active`.
- The fonts, Red Hat Display and Red Hat Text, come from the `@fontsource-variable` packages and are served with the app.
