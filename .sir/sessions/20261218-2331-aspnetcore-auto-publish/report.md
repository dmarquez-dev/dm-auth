sir-sdlc 1.0.62 — Gate 3 report — 20261218-2331-aspnetcore-auto-publish

**Decisions needed:** none open. E1 was resolved at Gate 1 with no deferred action, T4's blocking finding B1 was closed in revision round 1, and this gate's dispositions are answered:

- T3 A2 (the `HEAD^1` premise): dropped; this pull request's own `Build and Test` runs it on a real runner.
- T4 A1 (README and ADR-013 put the nuget.org check after packing): fixed in T4 revision round 2.
- First seen at this gate, the README's One-Time Setup naming no policy scope or glob: fixed in T4 revision round 2.
- First seen at this gate, the publish workflow's header comment stating the same wrong order as T4 A1: fixed in T2 revision round 1.
- T4 A3 (README:400's "only builds, tests and packs" for a run off `main`), raised by T4's re-review: dropped.

## 2. Acceptance criteria

83 criteria across 4 tasks, 83 met (`validate.mjs criteria` on `manifest.json`). T2's 26 and T4's 21 were re-judged on the files after this gate's fixes.

- **T1** · backend · 20 criteria · 20 met
- **T2** · backend · 26 criteria · 26 met
- **T3** · backend · 16 criteria · 16 met
- **T4** · backend · 21 criteria · 21 met (criterion 20 was not met in round 1's review and met after revision round 1)

Criteria resting on a demonstration: 9 rows, 9 criteria, 9 demonstrations.

- **T1-5** · met · injected defect: removing `.toLowerCase()` at line 107 made it "not on nuget.org", exit 0
- **T1-6** · met · injected defect: removing the lowercasing at line 98 gave the mixed-case URL
- **T1-10** · met · injected defect, reviewer-reproduced: the catch at line 56 replaced with `return { status: 404, body: null }` on a scratch copy printed "is not on nuget.org", exit 0
- **T1-11** · met · injected defect: dropping `signal` at line 48 ended with exit 13 after 45 s
- **T2-1** · met · reviewer-reproduced: own zip hash matches the manifest; own actionlint.exe printed nothing, exit 0; must-fail control (`needs: biuld`, `steps.logn.outputs`) gave 4 errors ([job-needs] 94:3, [expression] 97:44, 125:36, 134:32), exit 1
- **T3-1** · met · reviewer-reproduced: actionlint from the worktree root printed nothing, exit 0; must-fail control (`if:`→`iff:`) gave a syntax-check error at 85:9, exit 1
- **T3-7** · met · injected defect, reviewer-reproduced: `HEAD^1`→`HEAD^2` re-run in reviewer scratch gave failures=11 incl. `later-main-commit`
- **T3-8** · met · injected defect: implementer variants C and D (single site each) failed 1 each
- **T3-11** · met · injected defect, reviewer-reproduced: removing `|| status=$?` gave failures=6, every status-2 case lost the `::error::` line

Every row: `reviews/T1.md`, `reviews/T2.md`, `reviews/T3.md`, `reviews/T4.md`.

**Coverage**, as mapped at Gate 2 and checked at Gate 3 (no amendment changed a contract): DoD1-DoD11 met by their tasks' criteria, and C1 O1-O5 `called` from `.github/workflows/publish-aspnetcore.yml:64` and `.github/workflows/ci-cd.yml:98` at 0271f66, neither present at `b53592b`; C2 O1-O7 declare workflow rules and are `applied` in the two workflow files. The exceptions, all three `uncovered` at Gate 2:

- **DoD12** no package, application or test source change · uncovered at Gate 2, orchestrator's row (Gate 2 D4) · met: `git diff --name-only b53592b..0271f66 -- src tests samples Directory.Build.props global.json` printed nothing, exit 0
- **DoD13** backlog rows removed and rewritten · uncovered at Gate 2, orchestrator's row (Gate 2 D4) · applied after approval: the edit to `.sir/backlog.md` is made after this gate
- **DoD14** operator setup made before the merge · uncovered at Gate 2, routed to a Gate 3 human check by Gate 1 D10 · met by human checks H1 and H2

**Limits:**

- `npm --prefix src/DMAuth.Client run lint` · not runnable: re-probed at 694a20e in the worktree: 'eslint' is not recognized as an internal or external command, exit=1 (the worktree has no src/DMAuth.Client/node_modules)
- `npm --prefix src/DMAuth.Client test` · not runnable: re-probed at 694a20e in the worktree: 'vitest' is not recognized as an internal or external command, exit=1 (the worktree has no src/DMAuth.Client/node_modules)

**Human checks.** Gate 1 listed two (D10), and these are those two; Gate 2 D1 added the `NUGET_USER` secret to the second. Both are settings on nuget.org and GitHub, so nothing was launched.

- **H1** nuget.org Trusted Publishing policy · pass: the user quoted the saved policy as Active, Repository Owner `dmarquez-dev`, Repository `dm-auth`, Workflow `publish-aspnetcore.yml`, Environment `nuget`, scope Push new packages and package versions, glob `DMAuth.AspNetCore`. The first answer asked which scopes to select, and the check was re-asked with that answer.
- **H2** GitHub environment `nuget` and its secret · pass: `gh api repos/dmarquez-dev/dm-auth/environments/nuget` showed custom branch policies and only a `branch_policy` rule (no required reviewer), its `deployment-branch-policies` listed only `main`, and `gh secret list --env nuget --repo dmarquez-dev/dm-auth` listed `NUGET_USER`. The secret's value rests on the user's answer.

The reviewers returned four observations more, and none can be made at this gate, because each needs this session's pull request open or merged:

- T3's observation (this pull request's `Build and Test` log, step `Check the DMAuth.AspNetCore version is not on nuget.org`, prints "No package input changed" and passes) is made by the closeout's wait: a red check on the pull request wakes the session, and the merge reports CI.
- T2's first (the first publish run downloads `aspnetcore-package` and creates tag `aspnetcore-v<version>` at the run's commit) goes into the rewritten `[release]` row of DoD13.
- T2's second and third (after a failed release step, **Re-run failed jobs** still downloads the first attempt's artifact and the push reports the duplicate as skipped; after **Re-run all jobs**, the build job's upload succeeds although the earlier attempt uploaded `aspnetcore-package`) become one new backlog row, observed the first time a run is re-run.

T4's re-review asked for one more, that the nuget.org form labels the scope Push new packages and package versions and has a glob field; H1's answer quoted both.

Human checks still open in `.sir/backlog.md` from earlier sessions, each made from the main checkout at `main` as its row's steps say:

- 20261210-1908-azure-infra-bicep: the rest of the runbook walkthrough after a redeploy re-runs both Run Commands (SNI bindings, the win-acme renewal, the authorize redirect, the key-ring failure check).
- 20261214-1744-vm-deploy-cicd: the GitHub and Azure setup in `docs/deployment.md` section 15 and its 21 observations of `CI/CD` on `main` and the `main` ruleset.
- 20261215-2015-ci-cd-migrations: the first `CI/CD` push run's migrations script, its `[OK] migrations` line, the 7 migrations on vm-shared, and `setup.ps1`'s tool restore.
- 20261216-1651-user-self-service: the computed `Version: 1.0.<N>+<sha7>` in the first `CI/CD` push run, on `/api/version`, and in the deployed SPA.

## 3. What ran

- **T1** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · 5a36076
- **T2** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 2 reviews · 1 round · 0 redispatches · 0271f66
- **T3** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · df31386
- **T4** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 3 reviews · 2 rounds · 0 redispatches · 34d6477

T2's revision round 1 and T4's revision round 2 are this gate's fixes, each re-reviewed and committed. T4's revision commit was first written as `a7955b7`, whose message said the workflow had changed; that unpushed message was amended to `34d6477`, with `git diff a7955b7 HEAD` printing nothing.

Dispatches in `log.md`: sir-architect 1 (opus), implementers 7 (opus), sir-reviewer 7 (opus), sir-git 8 (haiku: init-session, six task commits and the message amend).

Change surface: `b53592b..0271f66` (`git merge-base main ci/aspnetcore-auto-publish` to the branch tip), 6 commits, 6 files changed, 310 insertions, 71 deletions. The full diff is `git diff b53592b..0271f66`. Under PR mode GitHub performs the merge after this gate, so there is no local merged tree to compare with the branch tip.

## 4. Advisory findings

Correctness risks: 3

- `.github/workflows/ci-cd.yml:36` and `:91` (T3 A2): the runner-side premise was not exercised on a real GitHub runner, that the pull_request merge ref with `fetch-depth: 2` yields `HEAD^1` as main's tip; criterion 7 rests on the spec's Assumptions row, and the local harness used `--no-ff` merges as a stand-in. Dropped.
- `README.md:390` and `docs/architecture-decisions.md:371` (T4 A1): the README's Releasing step 2 and ADR-013's Decision bullet 2 said the build job builds, tests and packs and then asks nuget.org, but `publish-aspnetcore.yml:53-76` asks nuget.org first. Fixed in T4 revision round 2.
- `README.md:400` (T4 A3): a manual run on another branch is described as one that "only builds, tests and packs", but it also asks nuget.org first and fails when nuget.org cannot be asked. Dropped.

Test and CI concerns: 1, in `reviews/T3.md`.

## 5. Metrics

- **userInteractions** · 3: Gate 1, Gate 2 and this Gate 3, the closeout question inside it; this gate's re-asked H1 check and its fix dispositions are inside it
- **escalationsRaised** · 1: E1, asked at Gate 1
- **reviewRounds** · 3: T2's revision round 1 and T4's revision rounds 1 and 2, the sum of section 3's rounds
