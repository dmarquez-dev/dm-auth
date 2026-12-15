# C1 — The CI/CD workflow and the `main` ruleset

Boundary between T1 (writes the workflow and the ruleset file) and T2 (runbook and ADR-012) and T3 (backlog rows), which cite the names, paths and commands declared here. Declarations only; T1 writes the files, T2 and T3 cite them verbatim.

Measured at `ef270d1` (= `origin/main`, the session's startRef) unless stated otherwise.

## C1.1 Files

| Item | Value |
|---|---|
| Workflow file | `.github/workflows/ci-cd.yml` (created by T1) |
| Workflow `name:` | `CI/CD` |
| Deleted by T1 | `.github/workflows/ci.yml`, `.github/workflows/deploy-api.yml`, `.github/workflows/deploy-spa.yml` |
| Ruleset file | `.github/rulesets/main.json` (created by T1) |
| Workflows under `.github/workflows/` after T1 | `ci-cd.yml` only |

## C1.2 Triggers and workflow-level keys

| Key | Value |
|---|---|
| `on.pull_request.branches` | `[main]`, no `paths` / `paths-ignore` filter |
| `on.push.branches` | `[main]`, no `paths` / `paths-ignore` filter |
| `on.workflow_dispatch` | present, no inputs |
| `permissions` (workflow level) | `contents: read` |
| Other top-level keys | none (no workflow-level `concurrency`, `env` or `defaults`): a workflow-level concurrency group would serialise pull-request test runs behind deploys |

No path filter, because the ruleset requires the `Build and Test` check (C1.5) and a required check that never reports on a pull request blocks its merge (D6).

## C1.3 Jobs

Job order in the file is the order of this table. `if` is the literal text below, without `${{ }}`. `needs` is a scalar.

| id | `name:` (the check-run name GitHub shows) | `needs` | `if` | `environment` | job `permissions` | job `concurrency` | `timeout-minutes` | `runs-on` |
|---|---|---|---|---|---|---|---|---|
| `test` | `Build and Test` | — | — | — | — (inherits `contents: read`) | — | — | `ubuntu-latest` |
| `package-api` | `Package the API` | `test` | `github.ref == 'refs/heads/main'` | — | — | — | — | `ubuntu-latest` |
| `deploy-api` | `Deploy the API to vm-shared` | `package-api` | `github.ref == 'refs/heads/main'` | `production` | `id-token: write`, `contents: read` | `group: deploy-api`, `cancel-in-progress: false` | `30` | `ubuntu-latest` |
| `package-spa` | `Package the SPA` | `test` | `github.ref == 'refs/heads/main'` | — | — | — | — | `ubuntu-latest` |
| `deploy-spa` | `Deploy the SPA to vm-shared` | `package-spa` | `github.ref == 'refs/heads/main'` | `production` | `id-token: write`, `contents: read` | `group: deploy-spa`, `cancel-in-progress: false` | `30` | `ubuntu-latest` |

`test` keeps the `name:` `Build and Test` because GitHub records a check run under the job's `name:`, not its id (`gh api repos/dmarquez-dev/dm-auth/commits/cd723f8/check-runs` printed `Build and Test	15368	github-actions`, orchestrator measurement), so the ruleset's required check (C1.5) and the PR history of `ci.yml` keep one name.

## C1.4 Steps

Steps are declared by reference to the workflows at `ef270d1`. "Identical" means the parsed step list is equal (YAML comments aside; the `uses:` pin comments are declared separately below).

| Job | Steps |
|---|---|
| `test` | Identical to job `test` of `ci.yml` at `ef270d1` (the whole job: `runs-on`, `name`, its 8 steps). Runs on every trigger. |
| `package-api` | The steps of job `build` of `deploy-api.yml` at `ef270d1`, in order, **without** `Build with dotnet` and `Test with dotnet`: the unnamed checkout (`persist-credentials: false`), `Set up .NET`, `Publish API`, `Zip the publish output with its files at the archive root`, `Upload the package for the deploy job` (artifact `api-package`). |
| `deploy-api` | Identical to job `deploy` of `deploy-api.yml` at `ef270d1`: `Check out the commit being deployed`, `Download the package`, `Sign in to Azure`, `Upload the package to staging storage`, `Run the deploy script on vm-shared`, `Check the deploy script's outcome`. |
| `package-spa` | The steps of job `build` of `deploy-spa.yml` at `ef270d1`, in order, **without** `Lint client` and `Test client`: the unnamed checkout (`persist-credentials: false`), `Set up Node.js`, `Check the API origin against apiHostName`, `Install client dependencies`, `Build client`, `Zip the build output with its files at the archive root`, `Upload the package for the deploy job` (artifact `spa-package`). |
| `deploy-spa` | Identical to job `deploy` of `deploy-spa.yml` at `ef270d1` (same six step names as `deploy-api`, Run Command `deploy-dmauth-spa`). |

Pinned actions: every `uses:` line keeps the exact text it has at `ef270d1`, SHA and `# vX.Y.Z` comment, and the multiset of `uses:` lines across `ci-cd.yml` equals the multiset across the three deleted files: checkout ×5, setup-dotnet ×2, setup-node ×2, upload-artifact ×2, download-artifact ×2, azure/login ×2.

Step names other tasks cite: `Sign in to Azure`, `Upload the package to staging storage`, `Run the deploy script on vm-shared`, `Check the deploy script's outcome`, `Check the API origin against apiHostName`.

## C1.5 Ruleset `.github/rulesets/main.json`

The file is the request body of `POST /repos/{owner}/{repo}/rulesets`, applied verbatim. Top-level keys: exactly `name`, `target`, `enforcement`, `conditions`, `bypass_actors`, `rules`.

| Field | Value |
|---|---|
| `name` | `main` |
| `target` | `branch` |
| `enforcement` | `active` |
| `conditions.ref_name.include` | `["refs/heads/main"]` |
| `conditions.ref_name.exclude` | `[]` |
| `bypass_actors` | `[]` |
| rule `deletion` | `{"type": "deletion"}`, no parameters |
| rule `non_fast_forward` | `{"type": "non_fast_forward"}`, no parameters (blocks force pushes) |
| rule `pull_request` parameters | `required_approving_review_count: 0`, `dismiss_stale_reviews_on_push: false`, `require_code_owner_review: false`, `require_last_push_approval: false`, `required_review_thread_resolution: false`, `allowed_merge_methods: ["merge"]`; no other parameter |
| rule `required_status_checks` parameters | `strict_required_status_checks_policy: false`, `required_status_checks: [{"context": "Build and Test", "integration_id": 15368}]`; no other parameter |

No other rule. `context` equals `jobs.test.name` of `ci-cd.yml` (C1.3). `integration_id` 15368 is GitHub Actions (orchestrator measurement above).

## C1.6 Operator commands (cited by the runbook and the backlog; run by the operator, never by this session — D7)

| Purpose | Command (from the repository root, `gh` signed in as a repository admin) |
|---|---|
| Apply | `gh api --method POST repos/dmarquez-dev/dm-auth/rulesets --input .github/rulesets/main.json` |
| Check | `gh api repos/dmarquez-dev/dm-auth/rulesets` (lists the ruleset `main` with `enforcement` `active`) |
| Update an applied ruleset | `gh api --method PUT repos/dmarquez-dev/dm-auth/rulesets/<ruleset-id> --input .github/rulesets/main.json`, where `<ruleset-id>` is the `id` the check command lists for `main` |
| Start a run by hand | `gh workflow run ci-cd.yml --ref main` |

Apply and update need the Administration repository permission (write) — a repository admin.

## C1.7 Runbook anchors (T2 writes them; T3 cites them)

| Section | Heading text |
|---|---|
| 12 | `## 12. Deploy the API with the CI/CD workflow` |
| 13 | `## 13. Deploy the SPA with the CI/CD workflow` |
| 15 | `## 15. GitHub setup for the CI/CD workflow` |
| 15.6 | ``### 15.6 Protect `main` with the ruleset`` (new; the apply, check and update commands of C1.6) |

The contents list entries for 12, 13 and 15 carry these titles and their GitHub anchors (`#12-deploy-the-api-with-the-cicd-workflow`, `#13-deploy-the-spa-with-the-cicd-workflow`, `#15-github-setup-for-the-cicd-workflow`).

## C1.8 Behaviour and error cases

| Event | Jobs that run | Outcome |
|---|---|---|
| `pull_request` into `main` | `test` only; the four others are skipped by their `if` (`github.ref` is `refs/pull/<n>/merge`) | No job reads a secret, a variable or an OIDC token, so an empty `VITE_API_BASE_URL` or missing `production` secrets cannot fail a pull request. |
| `push` to `main` (a merged pull request) | `test`, then `package-api` → `deploy-api` and `package-spa` → `deploy-spa` | Tests run once per push. |
| `workflow_dispatch` on `main` | as for `push` | Redeploys both the API and the SPA; there is no per-target start. |
| `workflow_dispatch` on another branch | `test` only | Package and deploy jobs are skipped. |
| `test` fails | — | All four package and deploy jobs are skipped; nothing deploys. |
| `package-spa` fails (e.g. `Check the API origin against apiHostName` with an empty or wrong `VITE_API_BASE_URL`) | `package-api` / `deploy-api` unaffected | The API still deploys; `deploy-spa` is skipped; the run is red. Symmetrically for `package-api`. |
| A newer push while a deploy job runs | — | Job-level group `deploy-api` / `deploy-spa`, `cancel-in-progress: false`: the running deploy is never cancelled; the newer deploy job waits, replacing any deploy job already waiting in that group. |
| Ruleset apply without admin rights | — | `gh api` fails (HTTP 403 or 404); nothing is created. |
| Ruleset apply when `main` already exists | — | Use the update command (C1.6). Whether a second POST is refused or creates a duplicate was not measured (assumption A3). |

## Assumptions

- A1 (rung 3, external): the ruleset body shape — `name` and `enforcement` required; `deletion` and `non_fast_forward` take no `parameters`; `pull_request` requires `dismiss_stale_reviews_on_push`, `require_code_owner_review`, `require_last_push_approval`, `required_approving_review_count`, `required_review_thread_resolution`, and takes an optional `allowed_merge_methods` (values `merge`, `squash`, `rebase`); `required_status_checks` requires `required_status_checks` (items: `context` required, `integration_id` optional) and `strict_required_status_checks_policy`. Source: GitHub Docs, REST API endpoints for rules, "Create a repository ruleset" (https://docs.github.com/en/rest/repos/rules?apiVersion=2022-11-28), read 2026-12-15. Not verified against the live API (D7: nothing is applied).
- A2 (judgment): `strict_required_status_checks_policy: false` — the branch need not be up to date before merging. The push to `main` re-runs `Build and Test` on the merge commit before anything deploys, so a stale pull-request result cannot reach production; `true` would add an update-branch round-trip on every pull request for a single maintainer.
- A3 (not measured): the response to a second POST for an existing ruleset name.
- A4 (repo): the repository's own merge settings (`allow_squash_merge`, `allow_rebase_merge` true) are not changed (D7); the ruleset's `allowed_merge_methods` is what limits merges into `main` to merge commits.
