# Retired lessons

<!-- Lessons that stopped being true, kept for a while in case a session meets the trap
     again. One line per retired lesson: the original `lessons.md` line verbatim, then
     ` — retired <YYYY-MM-DD> after <session id>: <reason>; evidence: <command or file:line>`.
     `<session id>` is the last wrapped session at the time of retirement, or `none`
     when `.sir/log.md` has no session line; a line retired `after none` never purges.

     Purge rule: a line is deleted once `upkeep.retiredRetentionSessions` wrapped
     sessions have run after `<session id>`; tend lines do not count.

     Restore rule: if a session meets a trap a retired lesson describes, wrap moves
     the line back to `lessons.md` with ` [restored <YYYY-MM-DD> <session id>]`
     instead of writing a new lesson. Check by grepping this file for the lesson's
     anchor before appending.

     Never create this file empty: it is made on the first retirement, and only then. -->

<!-- Example: 2026-10-26 20261026-1238-oauth-login [project] The token cache lives in `src/auth/cache.ts`. — retired 2026-11-18 after 20261117-0900-cache-move: the cache moved to `src/session/cache.ts`; evidence: git log --diff-filter=D -- src/auth/cache.ts -->

2026-11-20 20261120-0315-sir-bootstrap [framework] sir-phase-review's merge-session and artifact commit, and sir-phase-wrap's commit, all write directly on the base branch; a project whose policy requires pull requests forces a hand-built route (records committed on the session branch, PR, wait for merge), after which every record written post-commit — the cleanup line, the branch check, MERGED, the run end — exists only in an untracked copy until wrap. — retired 2026-12-23 after 20261223-2258-form-failure-messages: redundant-plugin: PR mode now commits every record on the session branch before the merge and writes none after it; evidence: plugin:skills/sir-closeout/SKILL.md:81 and :89
2026-11-23 20261123-0703-codebase-audit [harness] In Git Bash, `git show <branch>:<path>` with a `/` in the branch name (`chore/codebase-audit:.sir/backlog.md`) is rewritten by MSYS path conversion and fails as an ambiguous argument, so pass a commit hash (`git show <sha>:<path>`) instead. — retired 2026-12-23 after 20261223-2258-form-failure-messages: redundant-plugin: shell rule 9 states the same trap and a remedy; evidence: plugin:skills/sir-shell/SKILL.md:83
2026-11-25 20261124-0129-external-sso-readiness [project] `npm ci --prefix src/DMAuth.Client` refuses with EUSAGE on npm 11.6.2 because package-lock.json lacks the optional peers of the wasm32 rolldown binding (@emnapi/core, @emnapi/wasi-threads); `npm ci --legacy-peer-deps --prefix src/DMAuth.Client` installs from the lock unchanged, so a client task's install step names that form (E4, A2). (anchor: src/DMAuth.Client/package-lock.json) — retired 2026-12-23 after 20261223-2258-form-failure-messages: redundant-repo: the client README gives the install command and says CI runs it; evidence: src/DMAuth.Client/README.md:10
2026-12-03 20261203-1803-token-single-use [harness] Under Git Bash, a `node -e` one-liner whose regex carries escaped backslashes and pipes inside a double-quoted argument can print nothing at all instead of failing, which reads as an empty result: a masked field count over `coverage.md` came back blank until it was rewritten as a script file in the scratch directory and run with the path as an argument. — retired 2026-12-23 after 20261223-2258-form-failure-messages: redundant-plugin: shell rule 7 says a script with backslashes goes in a file, for this same coverage.md check; evidence: plugin:skills/sir-shell/SKILL.md:73
2026-12-09 20261208-2002-login-hardening [framework] The review phase wrote `PHASE review entered` with a `printf` reading its own clock, as `sir-core` asks of every log line, but that line must carry the phase-start read, so it came out three minutes late and was corrected to the start read; the read-at-the-write rule fits lines whose event is the write and not `PHASE entered`, whose event is the earlier start. — retired 2026-12-23 after 20261223-2258-form-failure-messages: redundant-plugin: the entry line is stamped from a clock read at phase start; evidence: plugin:skills/sir-core/SKILL.md:567
2026-12-21 20261221-1921-consent-hide-client-id [project] `dotnet run --project src/DMAuth.Web` starts the first launch profile, `http`, which listens only on `http://localhost:5192`, while the Vite dev-server proxy sends `/api`, `/connect` and `/.well-known` to `https://localhost:7259`; a local check through the SPA (a Playwright e2e run or a browser) starts the API with `--launch-profile https`. Gate 3's first e2e run, given the bare command, failed in `auth.setup.ts` with the proxy's `ECONNREFUSED` before any consent test ran. (anchor: src/DMAuth.Web/Properties/launchSettings.json, src/DMAuth.Client/vite.config.ts) — retired 2026-12-23 after 20261223-2258-form-failure-messages: redundant-repo: the e2e setup steps give `--launch-profile https` and the port the proxy needs; evidence: README.md:711-715
