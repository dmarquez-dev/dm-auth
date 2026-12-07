sir-sdlc 1.0.62 — Gate 3 report — Small

**Decisions needed:** none blocking — E1 was answered at Gate 1 with no deferred action, and Gate 3 asks a disposition on 1 finding in section 4.

## 2. Acceptance criteria

- **C1** · met: the diff adds a top-level `globalHeaders` object whose `Content-Security-Policy` matches the criterion's string character for character and has no `form-action` directive (`git diff HEAD -- src/DMAuth.Client/staticwebapp.config.json`).
- **C2** · met: parsing the file gives `globalHeaders` exactly 4 keys, `Content-Security-Policy`, `X-Frame-Options: DENY`, `X-Content-Type-Options: nosniff` and `Referrer-Policy: strict-origin-when-cross-origin` (`node -e` `Object.keys` printout).
- **C3** · met: `JSON.parse` succeeds and prints `navigationFallback` as `{"rewrite":"/index.html","exclude":["/assets/*"]}`; the diff hunk only adds lines; `git status --short --untracked-files=all` lists only this file and the orchestrator's untracked session record.
- **C4** · met: judged from the build output the implementer left in `src/DMAuth.Client/dist/` (the reviewer did not rebuild, so "build succeeds" rests on the implementer's `tsc -b && vite build` run); `dist/index.html` has one `<script>`, with a `src`, no `<style>` and no `style=`; no `url(` or `@import` in `dist/assets/*.css`, whose only absolute URL is the `https://tailwindcss.com` licence comment.

**Human checks:** three, as Gate 1 listed. H1 and H2 are made now against what is live; H3 needs this branch deployed, so it becomes a backlog row whatever you answer. Nothing here needs a local launch.

- **H1** · passed, made locally · the user asked for the local stack in place of the deploy; the session started the API on `https://localhost:7259` and the SPA on `http://localhost:5173` with `VITE_API_BASE_URL=https://localhost:7259`, and, at the user's request, a scratch redirect-receiving test client on `http://localhost:5300` that sent S256 PKCE and `state`; the user registered a client with redirect URI `http://localhost:5300/callback`, clicked Allow, and reported landing on the callback with `code` present and `state` matching (three re-asks: the local stack, a plain-http address, the test client) · presented as FE-003, asked by 20261123-0703-codebase-audit, "check that the consent form posts to the API" (on the current deploy, without this change's headers):
  1. Sign in on the deployed SPA.
  2. Open `/consent?client_id=<registered client>&redirect_uri=<its registered redirect URI>&scope=openid&state=s&code_challenge=<43-char S256 challenge>&code_challenge_method=S256` directly.
  3. Click Allow.
  - Pass: the browser lands on the redirect URI with `code=` and `state=s` in its query, after a 302 from the API host.
  - Fail: a 404 or 405 from the Static Web Apps host.
- **H2** · passed · the user reported the link scrolls to section 3 · presented as asked by 20261204-0008-local-sql-dev, "check the README's new section 3 link renders on GitHub":
  1. Open `README.md` on `main` on GitHub.
  2. Under `## Configuration`, find the Key Vault Secrets paragraph.
  3. Click its `§ 3` link.
  - Pass: the page scrolls to "3. Set Up the Development Environment".
  - Fail: the page does not move, or lands elsewhere.
- **H3** · carried to the backlog after the deploy · this session's header check, holding the reviewer's four post-deploy observations:
  1. `curl -sI https://<swa host>/` and `curl -sI https://<swa host>/consent`: both list the four headers, including on the `navigationFallback`-rewritten `/consent` response.
  2. With the DevTools Console open, sign in, open the Clients pages and the Profile page: no `Refused to ... Content Security Policy` message, and calls to `app-dmauth-api.azurewebsites.net` succeed.
  3. Run an authorization-code flow from a registered client through the consent screen, once with Allow and once with Deny: the browser lands on the client's redirect URI each time, with no CSP violation.
  4. Load the deployed `/consent` inside an `<iframe>` on another origin: the browser refuses to render it.

## 3. What ran

- **T1** · sir-frontend-engineer, then sir-reviewer · frontend · opus / opus · 1 review · 0 rounds · commit after approval
- Gate 1 answered **Small** (the recommended track), and E1 with **Enforce full policy** (the recommended option).
- Change surface, working tree against `HEAD` on `fix/swa-security-headers` (cut from `origin/main` at 043b367): `git diff --stat HEAD -- src/DMAuth.Client/staticwebapp.config.json` reports 1 file changed, 6 insertions; `git status --short -- src/DMAuth.Client/staticwebapp.config.json` shows it modified and no untracked file. The full diff is `git diff HEAD -- src/DMAuth.Client/staticwebapp.config.json`.
- Under PR mode no local merge is made: GitHub performs the merge after this gate, so there is no merged-tree comparison here.

## 4. Advisory findings

correctness risks: 1

- `src/DMAuth.Client/staticwebapp.config.json:7`: the CSP copies the API origin `https://app-dmauth-api.azurewebsites.net` by hand from the workflow's `VITE_API_BASE_URL` (`.github/workflows/azure-static-web-apps-purple-island-0b65ca11e.yml:42`); if the API moves or gets a custom domain and only the workflow is updated, every API call is blocked by `connect-src`, and nothing ties the two together.

test and CI concerns: 1

- `src/DMAuth.Client/src/api/client.ts:5`: the local `dist/` was built without `VITE_API_BASE_URL`, so the client falls back to `'/'` and the bundle holds no azurewebsites URL; C4's check covers the static structure the production build shares, but not the production bundle itself.
