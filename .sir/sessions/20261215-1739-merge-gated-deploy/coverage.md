# Coverage

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| DoD1 One workflow: `.github/workflows/` holds only `ci-cd.yml`, which parses; `ci.yml`, `deploy-api.yml`, `deploy-spa.yml` deleted | T1 | covered | met (T1 31/31) |
| DoD2 Triggers: `CI/CD` on `pull_request` and `push` to `main` and `workflow_dispatch`, no path filter | T1 | covered | met (T1 31/31) |
| DoD3 Test job `test` / `Build and Test` identical to `ci.yml`'s, runs on every trigger | T1 | covered | met (T1 31/31) |
| DoD4 Pull-request path reads no secret, variable or OIDC token; workflow permissions `contents: read`, no workflow-level concurrency | T1 | covered | met (T1 31/31) |
| DoD5 API packaged after the tests without re-running them; deployed only on `main`, in `production`, OIDC, group `deploy-api`; deploy steps unchanged | T1 | covered | met (T1 31/31) |
| DoD6 SPA as DoD5, origin check only in `package-spa` | T1 | covered | met (T1 31/31) |
| DoD7 Every pinned action keeps its SHA and comment; no `${{ }}` in any `run:` | T1 | covered | met (T1 31/31) |
| DoD8 `.github/rulesets/main.json` holds contract C1.5's content | T1 | covered | met (T1 31/31) |
| DoD9 The ruleset's required context equals `jobs.test.name` | T1 | covered | met (T1 31/31) |
| DoD10 The two script comments name the new workflow; the scripts are otherwise unchanged, parse, and the `.ps1` stays ASCII | T1 | covered | met (T1 31/31) |
| DoD11 The runbook describes the one workflow (no old names, titles and anchors, PR / merge / manual paths, independent targets, concurrency, `VITE_API_BASE_URL`, untouched regions unchanged) | T2 | covered | met (T2 29/29) |
| DoD12 Runbook section 15.6 gives the ruleset's apply, check and update commands, the rights needed, what it enforces; section 16's day-to-day bullet | T2 | covered | met (T2 29/29) |
| DoD13 ADR-012 names the one workflow, the pull-request consequence and the ruleset; no stale plural; other ADRs unchanged | T2 | covered | met (T2 29/29) |
| DoD14 The vm-deploy-cicd human-check backlog row is rewritten for `CI/CD`, its jobs and the ruleset step | T3 | covered | met (T3 21/21) |
| DoD15 The audit's RP-004 required-check row is folded into the rewritten vm-deploy-cicd row and deleted | T3 | covered (Gate 2 D1: fold in and delete) | met (T3 21/21) |
| DoD16 The vm-deploy-cicd migrations feature row is retargeted to `ci-cd.yml` and its `Package the API` / `Deploy the API to vm-shared` jobs | T3 | covered (Gate 2 D2: retarget the names) | met (T3 21/21) |
| DoD17 Nothing changed in GitHub or Azure (D7) | T1 (report) and orchestrator | covered by T1's criterion; orchestrator, Gate 2 D4: at Gate 3 run `"C:/Program Files/GitHub CLI/gh.exe" api repos/dmarquez-dev/dm-auth/rulesets` (expect `[]`) and `"C:/Program Files/GitHub CLI/gh.exe" api repos/dmarquez-dev/dm-auth/environments/production --jq .deployment_branch_policy` (expect `null`), outputs recorded in this End state cell | met: T1 criterion 31 met; orchestrator's own row, run 2026-12-15 at Gate 3: the rulesets read printed `[]`, exit 0; the environment read printed an empty line, exit 0, because `gh --jq` prints a JSON `null` as nothing, so `--jq '.deployment_branch_policy == null, .name'` was run as the control and printed `true` and `production` |
| DoD18 The session pull request's `Build and Test` check passes | — | uncovered; accepted out of scope (Gate 2 D3): removed from the definition of done, the closeout's wait reports it at the merge | out of scope |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| C1.1 workflow file `.github/workflows/ci-cd.yml` and `name: CI/CD` | T1 | T2, T3 | covered | applied: `.github/workflows/ci-cd.yml:10`; cited by `docs/deployment.md`, `docs/architecture-decisions.md` and `.sir/backlog.md` rows 127-128 |
| C1.2 triggers and no path filter | T1 | T2 | covered | applied: `.github/workflows/ci-cd.yml:12-19` (T1 criterion 4); described in `docs/deployment.md` sections 12-13 |
| C1.3 job `test` / `Build and Test` | T1 | T2, T3 | covered | applied: `.github/workflows/ci-cd.yml:27`, read by `.github/rulesets/main.json:36` as the required context |
| C1.3 jobs `Package the API`, `Deploy the API to vm-shared`, `Package the SPA`, `Deploy the SPA to vm-shared` | T1 | T2, T3 | covered | applied: `.github/workflows/ci-cd.yml:62`, `:95`, `:178`, `:228`; groups `deploy-api` `:105` and `deploy-spa` `:238`; cited by `docs/deployment.md` and `.sir/backlog.md` rows 127-128 |
| C1.4 cited step names (`Sign in to Azure`, `Upload the package to staging storage`, `Run the deploy script on vm-shared`, `Check the deploy script's outcome`, `Check the API origin against apiHostName`) | T1 | T2 | covered | applied: `.github/workflows/ci-cd.yml` (`Sign in to Azure` `:119`, `:252`; `Check the API origin against apiHostName` `:194`); cited by `docs/deployment.md` (T2 criterion 7) |
| C1.5 ruleset `.github/rulesets/main.json` fields | T1 | T2, T3 | covered | applied: `.github/rulesets/main.json` (`allowed_merge_methods` `:27`, `context` `:36`); described in `docs/deployment.md` section 15.6 |
| C1.6 apply and check commands | T2 | T2, T3 | covered | applied: `docs/deployment.md:700` (apply) and `:708` (check); quoted in `.sir/backlog.md` row 127, observation 16 |
| C1.6 update command | T2 | T2 | covered | applied: `docs/deployment.md:716` |
| C1.6 `gh workflow run ci-cd.yml --ref main` | T2 | T2 | covered | applied: `docs/deployment.md:525` and `:560`; quoted in `.sir/backlog.md` row 127 |
| C1.7 runbook headings and anchors, section 15.6 | T2 | T3 | covered | applied: `docs/deployment.md:490`, `:549`, `:616`, `:685`; contents anchors checked by T2 criterion 5; cited by `.sir/backlog.md` row 127 |
| C1.8 behaviour and error cases | T1 | T2, T3 | covered | applied: the `needs` and `if` of `.github/workflows/ci-cd.yml` (T1 criterion 15); described in `docs/deployment.md` sections 12, 13 and 15 and `.sir/backlog.md` row 127, observations 5, 17 and 18 |
