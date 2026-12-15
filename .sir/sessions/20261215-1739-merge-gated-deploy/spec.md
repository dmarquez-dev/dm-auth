# Merge-gated deploy

Make a merged pull request into `main` the only thing that tests and deploys DM Auth: one CI/CD workflow tests every pull request and, on a merge, tests once and deploys the API and the SPA; a ruleset file, applied by the operator, keeps everything else off `main`.

## Context

At `ef270d1` three workflows exist: `ci.yml` (`CI`, job `Build and Test`, on pull requests into `main`), and `deploy-api.yml` and `deploy-spa.yml` (`Deploy API`, `Deploy SPA`, on push to `main` and `workflow_dispatch`), each of which builds and tests on its own before its deploy job. A merge therefore runs the .NET and client tests again in two separate workflows, and nothing protects `main`: there is no branch protection and no ruleset, so a direct push would deploy too.

Both deploy workflows failed on PR #49's merge before deploying, because runbook section 15's GitHub setup (the `production` secrets and the `VITE_API_BASE_URL` variable) has not been done. That setup stays the operator's (D7). **This session's own merge will be red the same way**: its push run fails at `Sign in to Azure` in `Deploy the API to vm-shared` and at `Check the API origin against apiHostName` in `Package the SPA`, until section 15 is done. That is expected and not a regression. The pull request itself stays green, because no job a pull request runs reads a secret or that variable.

GitHub records the pull-request check under the job's `name:`: the check runs on PR #49's head commit `cd723f8` are `Build and Test`, app id 15368 (`github-actions`). Keeping that job name keeps one check name across the old and new workflows and the ruleset.

## Definition of done

1. `.github/workflows/` holds only `ci-cd.yml`, which parses as YAML; `ci.yml`, `deploy-api.yml` and `deploy-spa.yml` are deleted.
2. The workflow `CI/CD` runs on `pull_request` into `main`, `push` to `main` and `workflow_dispatch`, with no path filter.
3. Its job `test`, named `Build and Test`, is identical to `ci.yml`'s job and runs on every trigger.
4. No job a pull request runs reads a secret, a variable or an OIDC token; workflow permissions are `contents: read` and there is no workflow-level concurrency.
5. The API is packaged after `Build and Test` without re-running the tests, and deployed only for `refs/heads/main`, in `production`, with OIDC and the job-level concurrency group `deploy-api`; the deploy steps are those of `deploy-api.yml`'s deploy job, unchanged.
6. The SPA likewise, with group `deploy-spa`, and `Check the API origin against apiHostName` runs only in `Package the SPA`.
7. Every pinned action keeps its SHA and version comment, and no `${{ }}` expression appears inside a `run:` script.
8. `.github/rulesets/main.json` holds contract C1.5's ruleset: `main` branch, active, a pull request with 0 approvals, merge commits only, the `Build and Test` check required, deletion and force pushes blocked, no bypass actors.
9. The ruleset's one required context equals `jobs.test.name` of `ci-cd.yml`.
10. The header comments of `.github/scripts/check-api-origin.mjs` and `infra/scripts/deploy-dmauth.ps1` name the new workflow; both scripts are otherwise unchanged, still parse, and the `.ps1` stays ASCII.
11. `docs/deployment.md` describes the one workflow: no old workflow or job name, sections 12, 13 and 15 retitled with working contents anchors, the pull-request, merge and by-hand paths, independent API and SPA targets, the deploy concurrency groups, where `VITE_API_BASE_URL` is read, and the sections that name no workflow unchanged.
12. The runbook has section 15.6, which applies, checks and updates the ruleset with `gh api`, names the rights it needs and what it enforces; section 16's day-to-day bullet says every merged pull request tests and deploys, and a direct push is refused once the ruleset is applied.
13. ADR-012 names the one workflow, says a pull request runs `Build and Test` and cannot deploy, records the ruleset, and carries no stale plural; ADR-001 to ADR-011 are unchanged.
14. The vm-deploy-cicd human-check row in `.sir/backlog.md` is rewritten in place for `CI/CD`, its five jobs and the ruleset step, carrying its other observations with their wording.
15. The audit's RP-004 human-check row ("Make the pull request workflow a required status check on `main`") is folded into that row as one observation and deleted (Gate 2 D1).
16. The vm-deploy-cicd migrations feature row ("Apply database migrations from the `Deploy API` workflow…") names `ci-cd.yml` and its `Package the API` and `Deploy the API to vm-shared` jobs (Gate 2 D2).
17. Nothing is changed in GitHub or Azure: no ruleset is applied, no secret, variable, environment or role is touched. Evidence (Gate 2 D4): T1's criterion, and at Gate 3 the orchestrator's `gh api repos/dmarquez-dev/dm-auth/rulesets` printing `[]` and `gh api repos/dmarquez-dev/dm-auth/environments/production --jq .deployment_branch_policy` printing `null`, recorded in `coverage.md`.

## Scope

T1 writes `.github/workflows/ci-cd.yml` and `.github/rulesets/main.json`, deletes the three old workflows, and retargets the two script comments. T2 rewrites the runbook and ADR-012, including the runbook sections beyond the four the discussion listed that also name the old workflows (sections 1, 2, 3.2, 5, 7 and 11) and ADR-012's two further plurals. T3 rewrites the backlog rows. No task runs `gh` or `az` against the live repository or Azure.

### Not in scope

- Applying the ruleset, the section 15 secrets and variable, and the `production` environment's `main`-only branch rule (D7): operator steps, observed after the merge through the rewritten vm-deploy-cicd human-check row.
- The repository's own merge settings (`allow_squash_merge`, `allow_rebase_merge`): unchanged; the ruleset's `allowed_merge_methods` limits `main` to merge commits.
- Applying migrations from the pipeline (the vm-deploy-cicd migrations feature row) and extracting the shared infrastructure (the vm-deploy-cicd shared-infrastructure row) (D10).
- `.sir/lessons.md`, whose 20261209-2014-ci-test-gate lessons cite `ci.yml` and `Build and Test` as history; lessons are re-checked by `/sir:sir-tend`, not edited by a session.
- Closed session records under `.sir/sessions/` that name the old workflows.
- Whether the session pull request's `Build and Test` check passes (Gate 2 D3): no task can observe it, because the pull request opens only after Gate 3; the closeout's wait reports it at the merge.

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| Under what name does a pull request's check appear, for the ruleset to require? | The job's `name:`, `Build and Test`, from app id 15368 | 1 | `gh api repos/dmarquez-dev/dm-auth/commits/cd723f8/check-runs` printed the name `Build and Test`, app id `15368`, slug `github-actions`; `gh pr checks 49` printed `Build and Test` `pass` |
| What shape does the ruleset body take? | Contract C1.5: `name`, `target`, `enforcement`, `conditions.ref_name`, `bypass_actors`, rules `deletion`, `non_fast_forward`, `pull_request` (five required booleans plus `allowed_merge_methods`), `required_status_checks` | 3 | https://docs.github.com/en/rest/repos/rules?apiVersion=2022-11-28 (Create a repository ruleset); not tested against the live API (D7) |
| Must a branch be up to date before merging? | No: `strict_required_status_checks_policy: false` | 4 | The push to `main` re-runs `Build and Test` on the merge commit before any deploy; `true` would add an update-branch step to every PR for a single maintainer (contract C1 A2) |
| What does a second POST of the ruleset do when `main` already exists? | Not measured; the runbook gives the PUT update path with the listed id | 4 | Contract C1 A3 |
| Are the repository's merge settings changed? | No; the ruleset enforces merge commits only | 2 | Discussion D7; CLAUDE.md (merge commits only) |
| What are the workflow file, its name and its job names? | `.github/workflows/ci-cd.yml`, `CI/CD`; `test`/`Build and Test`, `package-api`/`Package the API`, `deploy-api`/`Deploy the API to vm-shared`, `package-spa`/`Package the SPA`, `deploy-spa`/`Deploy the SPA to vm-shared` | 4 | The four new names are distinct (both old deploy jobs were `Deploy to vm-shared`) and contain none of the old names (contract C1.3) |
| Are packaging and deploying separate jobs? | Yes, as at `ef270d1`; the package jobs run outside `production` and the deploy jobs inside it | 1 | `.github/workflows/deploy-spa.yml` (build and deploy jobs); `docs/deployment.md` section 15.4 (`VITE_API_BASE_URL` is a repository variable because the build job runs outside `production`) |
| Workflow-level or job-level concurrency? | Job-level on the two deploy jobs, `cancel-in-progress: false` | 4 | A workflow-level group would queue pull-request test runs behind deploys (contract C1.2) |
| Which runbook sections change? | Sections 1, 2, 3.2, 5, 7, 11, 12, 13, 15 and 16 and the contents list; sections 3.3-4, 8-10 and 14 stay byte-identical | 1 | `grep -n` over `docs/deployment.md` at `ef270d1`: the old names on 19 lines and the plural "workflows" on 10 |
| Which ADR-012 lines change? | Lines 334 and 344 (D9), and also the plurals at 347 and 349; its Context (history) stays | 1 | `grep -n -E 'Two workflows\|two workflows\|the workflows do not' docs/architecture-decisions.md` at `ef270d1` |
| Does the rewritten human-check row carry `Where (at <sha>)`? | No: `Where:` with paths and no line numbers, since `ci-cd.yml` exists at no commit before this session's merge | 1 | `.sir/lessons.md`, 20261203-1803-token-single-use lesson (the label is for line citations) |
| Does any task build, and can T2 and T3 run together? | No task builds or tests; T2 and T3 run in parallel after T1 (disjoint files; T2's repo census excludes `.sir/`) | 1 | `manifest.json` owns sets; the verification record (dotnet and npm cannot run in the worktree anyway) |
| Does any criterion inject a defect into a production file? | No; T1's must-fail controls run on scratch copies | 4 | `manifest.json` T1 criteria |
| What checks YAML structure without actionlint? | PyYAML 6.0.3 bundled with the Azure CLI's Python, run with `-I` | 1 | `"C:/Program Files/Microsoft SDKs/Azure/CLI2/python.exe"`; the actionlint probe printed `command not found` |

## Contracts

- [C1 — The CI/CD workflow and the `main` ruleset](contracts/C1-ci-cd-workflow-and-ruleset.md)

## Open questions

None. Gate 2's four decisions are applied above.
