# Coverage

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| DoD1 triggers | T2 (1, 2) | covered | met: T2 criteria 1, 2 met (T2 26/26) |
| DoD2 build job | T2 (4, 6, 7, 8, 9, 10); T1 supplies the decider | covered | met: T2 criteria 4, 6-10 met (T2 26/26); T1 20/20 |
| DoD3 publish job gating, environment, permissions, concurrency | T2 (3, 5, 11, 12, 13) | covered | met: T2 criteria 3, 5, 11-13 met |
| DoD4 Trusted Publishing login and push, no stored key | T2 (14, 15, 16, 17); T4 (3) | covered | met: T2 criteria 14-17 met; T4 criterion 3 met (T4 21/21) |
| DoD5 release after the push | T2 (18, 19, 20) | covered | met: T2 criteria 18-20 met |
| DoD6 version script behaviour | T1 (2-17) | covered | met: T1 criteria 2-17 met (T1 20/20) |
| DoD7 tag script deleted, no reference | T1 (19); T2 (23) | covered | met: T1 criterion 19 and T2 criterion 23 met |
| DoD8 PR check in Build and Test | T3 (1-13) | covered | met: T3 criteria 1-13 met (T3 16/16) |
| DoD9 README Releasing section | T4 (1-11) | covered | met: T4 criteria 1-11 met |
| DoD10 ADR-013 | T4 (12-21) | covered | met: T4 criteria 12-21 met (criterion 20 not met in round 1, met after revision round 1; all re-judged met after the Gate 3 revision round 2) |
| DoD11 workflow comments current | T2 (24, 25); T3 (14, 15) | covered | met: T2 criteria 24, 25 (re-judged after the Gate 3 header fix, revision round 1) and T3 criteria 14, 15 met |
| DoD12 no package, application or test source change | orchestrator: a property of the whole commit range, which no task can see | uncovered: orchestrator, filled at Gate 3 from `git diff --name-only <base>..<tip> -- src tests samples Directory.Build.props global.json` printing nothing, recorded in this cell (Gate 2 D4) | met: orchestrator's own row, run at Gate 3 in the main checkout: `git diff --name-only b53592b..694a20e -- src tests samples Directory.Build.props global.json` printed nothing, exit 0, and after the Gate 3 fixes `git diff --name-only b53592b..0271f66 -- src tests samples Directory.Build.props global.json` printed nothing, exit 0; control `git diff --name-only 33d8b20^..33d8b20 -- src tests samples Directory.Build.props global.json` printed the sample's files |
| DoD13 backlog rows removed and rewritten | orchestrator: a Gate 3 edit to `.sir/backlog.md`, which no task owns | uncovered: orchestrator, filled at Gate 3 from the records commit's diff of `.sir/backlog.md`, recorded in this cell (Gate 2 D4) | met, applied after approval: `git diff --stat -- .sir/backlog.md .sir/lessons.md` in the main checkout printed `.sir/backlog.md \| 4 ++--`; the 20261218-0016-dotnet-client-package `[security risk]` row on hardening `publish-aspnetcore.yml` is gone (`grep -c` for its opening prints 0), its `[release]` row is rewritten to the first automatic publish of 0.1.0 and the DM Fitness move, and one `[human check]` row on re-runs is appended |
| DoD14 operator setup made before the merge | human check at Gate 3 | uncovered: human check, routed by Gate 1 D10 | met: human checks H1 and H2 at Gate 3. H1: the user quoted the saved nuget.org policy as Active, owner dmarquez-dev, repository dm-auth, workflow publish-aspnetcore.yml, environment nuget, scope Push new packages and package versions, glob DMAuth.AspNetCore. H2: `gh api repos/dmarquez-dev/dm-auth/environments/nuget --jq '{name: .name, policy: .deployment_branch_policy, rules: [.protection_rules[].type]}'` printed custom branch policies and only `branch_policy` (no required reviewer), `gh api repos/dmarquez-dev/dm-auth/environments/nuget/deployment-branch-policies` listed only `main` (type branch), and `gh secret list --env nuget --repo dmarquez-dev/dm-auth` listed `NUGET_USER`; the secret's value rests on the user's answer |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| C1 O1 invocation | T1 | T2 (7), T3 (10) | covered | called: `.github/workflows/publish-aspnetcore.yml:64`, `.github/workflows/ci-cd.yml:98` at 0271f66 (`:60` at 694a20e, before the header fix added 4 comment lines; absent at b53592b) |
| C1 O2 request | T1 | T2 (7), T3 (10) | covered | called: same call sites as O1 |
| C1 O3 absent, exit 0 | T1 | T2 (8), T3 (11) | covered | called: same call sites as O1 |
| C1 O4 present, exit 2 | T1 | T2 (8), T3 (11) | covered | called: same call sites as O1 |
| C1 O5 refusal, exit 1 | T1 | T2 (8), T3 (11) | covered | called: same call sites as O1 |
| C2 O1 workflow identity | T2 | T4 (5, 8) | covered | applied: `.github/workflows/publish-aspnetcore.yml` |
| C2 O2 triggers and runs | T2 | T4 (5, 7, 14) | covered | applied: `.github/workflows/publish-aspnetcore.yml` |
| C2 O3 jobs and permissions | T2 | T4 (15) | covered | applied: `.github/workflows/publish-aspnetcore.yml` |
| C2 O4 environment and concurrency | T2 | T4 (9, 16) | covered | applied: `.github/workflows/publish-aspnetcore.yml` |
| C2 O5 Trusted Publishing | T2 | T4 (8, 9, 15) | covered | applied: `.github/workflows/publish-aspnetcore.yml` |
| C2 O6 release record | T2 | T4 (6, 7, 10, 14) | covered | applied: `.github/workflows/publish-aspnetcore.yml` |
| C2 O7 PR check | T3 | T4 (4) | covered | applied: `.github/workflows/ci-cd.yml` |

C1 rows: the search was `git grep -n -w 'check-package-version.mjs' 694a20e -- .github README.md docs`, re-run after the Gate 3 fixes as `git grep -n -w 'check-package-version.mjs' 0271f66 -- .github/workflows`; the definition site is `.github/scripts/check-package-version.mjs` (T1), and the README and ADR hits are documentation, not calls. At `b53592b` the same search under `.github` printed nothing. Control: `git grep -n -w 'check-api-origin.mjs' 694a20e -- .github/workflows` found its known consumer at `ci-cd.yml:296`. C2 declares workflow rules rather than callable operations, so each row is `applied`, naming the file that applies it.
