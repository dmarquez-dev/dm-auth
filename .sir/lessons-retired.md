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

2026-11-20 20261120-0315-sir-bootstrap [project] `CLAUDE.md` forbids committing or pushing directly on `main`, so a SIR session here lands through a pull request: review commits the session records on the session branch instead of merging locally, and wrap commits on its own branch with its own PR; after a PR merges, untracked local copies of committed `.sir/` paths block `git pull` and must be cleared first. (anchor: CLAUDE.md) — retired 2026-12-07 after 20261205-0113-rate-limit-partition-key: CLAUDE.md now states the PR route the plugin runs itself (records committed on the session branch, pushed, PR opened, merge awaited, cleanup), and contradicts the separate wrap PR, since wrap now runs inside review's one records commit and `closeout.mjs settle` removes the main-checkout copies; evidence: CLAUDE.md:5
