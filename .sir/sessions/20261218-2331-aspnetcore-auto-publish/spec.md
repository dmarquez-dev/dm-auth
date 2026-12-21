# Publish DMAuth.AspNetCore automatically from main

Every merge to `main` that gives DMAuth.AspNetCore a version nuget.org does not have publishes it, through nuget.org Trusted Publishing, and the manual `aspnetcore-v<version>` tag route and the `NUGET_API_KEY` secret go away.

## Context

At b53592b, `.github/workflows/publish-aspnetcore.yml` runs only on a pushed `aspnetcore-v*` tag (lines 11-14). It checks the tag against the csproj `<Version>` with `.github/scripts/check-package-tag.mjs` (line 40), builds and tests `src/DM-Auth.sln` in Release, packs the package, and pushes it with `secrets.NUGET_API_KEY` (lines 53-54), without `--skip-duplicate`. The secret was never created, and the package has never been published: nuget.org's flat container answers 404 for `dmauth.aspnetcore` (measured 2026-12-18). The version is the project's own `<Version>0.1.0</Version>` (`src/DMAuth.AspNetCore/DMAuth.AspNetCore.csproj:16`). `CI/CD`'s `Build and Test` job, the one check the `main` ruleset requires (`.github/rulesets/main.json:36`), already packs the package on every run (`ci-cd.yml:49-52`).

Gate 1 settled the model (discussion D2-D13). The version stays the csproj `<Version>`, bumped by hand in a PR. A pull-request check refuses a changed package at a version nuget.org already has. A push to `main` that touches the package's inputs publishes whatever version nuget.org lacks, authenticated by Trusted Publishing in a GitHub environment `nuget` that only `main` may deploy to. After the push, the workflow records the release as the tag `aspnetcore-v<version>` and a GitHub release. Backlog rows `.sir/backlog.md:132` `[release]` and `:133` `[security risk]` are settled by this work.

## Definition of done

- [ ] **DoD1** `.github/workflows/publish-aspnetcore.yml`'s `on` holds exactly two triggers: `push` to branch `main` with a `paths` filter listing `src/DMAuth.AspNetCore/**`, `Directory.Build.props`, `.github/workflows/publish-aspnetcore.yml` and `.github/scripts/check-package-version.mjs`; and `workflow_dispatch`. No `tags` trigger and no `pull_request` trigger remain.
- [ ] **DoD2** The workflow's build job runs with no permission beyond `contents: read`. It builds and tests `src/DM-Auth.sln` in Release and packs DMAuth.AspNetCore, as the tag workflow did. It uploads the `.nupkg` as a run artifact and exposes two job outputs: the csproj `<Version>`, and whether nuget.org already has that version (decided by the DoD6 script).
- [ ] **DoD3** A separate publish job `needs` the build job and runs only when `github.ref` is `refs/heads/main` and the build job reported the version absent from nuget.org. It runs in `environment: nuget`, under a job-level concurrency group with `cancel-in-progress: false`. Its job-level `permissions` are exactly `id-token: write` and `contents: write`, and no other job in the workflow holds either.
- [ ] **DoD4** The publish job gets its API key from `NuGet/login@8d196754b4036150537f80ac539e15c2f1028841 # v1.2.0`, with the `user` input `${{ secrets.NUGET_USER }}`, a secret of the environment `nuget` (Gate 2 D1). It pushes the downloaded `.nupkg` to `https://api.nuget.org/v3/index.json` with the login step's `NUGET_API_KEY` output and `--skip-duplicate`. At the tip, every match of `git grep -n NUGET_API_KEY -- .github` is a reference to the login step's `outputs.NUGET_API_KEY`, and `git grep -n secrets.NUGET_API_KEY` prints nothing outside `.sir/`.
- [ ] **DoD5** After its push, the publish job creates the GitHub release `aspnetcore-v<version>` with `gh release create`, targeting `$GITHUB_SHA`, with generated notes; the tag comes from that command. A run whose build job finds the version already on nuget.org creates neither a tag nor a release (Gate 2 D3; Re-run failed jobs after a failed release step creates the release at the run's own commit, per C2 O2).
- [ ] **DoD6** `.github/scripts/check-package-version.mjs` exists and imports only Node built-ins. Given `<package id> <version>`, it reports whether nuget.org's flat container lists that version: `DMAuth.AspNetCore 0.1.0` reports absent (404 today), and `Newtonsoft.Json 13.0.3` reports present. It refuses a wrong argument count, a version that is not `MAJOR.MINOR.PATCH[-prerelease]`, and any response other than 200 or 404 (a network failure included), each with a one-line reason and an exit status distinct from both reports.
- [ ] **DoD7** `.github/scripts/check-package-tag.mjs` is deleted, and `git grep -n check-package-tag` at the tip prints nothing outside `.sir/`.
- [ ] **DoD8** `.github/workflows/ci-cd.yml`'s `Build and Test` job gains a check that runs only on `pull_request`. It fails when the pull request changes a package input (`src/DMAuth.AspNetCore/**` or `Directory.Build.props`) and the csproj `<Version>` at the pull request's head is already on nuget.org, with an error that names the version and says to bump `<Version>`. It passes when no package input changed or when the version is not on nuget.org. It never runs on `push` or `workflow_dispatch`.
- [ ] **DoD9** The root README's DMAuth.AspNetCore `### Releasing` section describes the new model:
  - bump `<Version>` in a PR, which the DoD8 check guards
  - merge, and the workflow publishes automatically through Trusted Publishing in environment `nuget`
  - the tag and release are recorded after the push
  - what a re-run or a manual run does
  - the one-time operator setup: the nuget.org Trusted Publishing policy's four fields, the GitHub environment `nuget` with deployment branches limited to `main`, and the environment secret `NUGET_USER` holding the nuget.org profile name
  - that a published version can be unlisted but never deleted

  The section no longer tells the reader to push a tag to release, and names no `NUGET_API_KEY`.
- [ ] **DoD10** `docs/architecture-decisions.md` gains ADR-013, in ADR-012's shape (Status, Context, Decision, Consequences, Alternatives Considered). It records the release model, Trusted Publishing and the `nuget` environment. Its rejected alternatives include E1's release-please and commit-count options and the stored API key.
- [ ] **DoD11** Every comment in the two workflow files that describes publishing states the new behaviour: `publish-aspnetcore.yml`'s header, and `ci-cd.yml`'s pack-step comment (lines 49-50) and the new check's comment.
- [ ] **DoD12** No package, application or test source changes: `git diff --name-only <base>..<tip> -- src tests samples Directory.Build.props global.json` prints nothing.
- [ ] **DoD13** `.sir/backlog.md` at Gate 3: the 20261218-0016-dotnet-client-package `[security risk]` row on hardening `publish-aspnetcore.yml` is removed. That session's `[release]` row is rewritten to keep only what remains: confirm the first automatic publish of 0.1.0 after the merge, then move DM Fitness onto the package.
- [ ] **DoD14** Before this session's PR merges, the user has made the one-time setup C2 O4 and O5 name:
  - on nuget.org, signed in as the package's owner, a Trusted Publishing policy with repository owner `dmarquez-dev`, repository `dm-auth`, workflow file `publish-aspnetcore.yml` and environment `nuget`;
  - on GitHub, the environment `nuget`, with deployment branches limited to `main` and the secret `NUGET_USER` holding the owner's nuget.org profile name (Gate 2 D1).

  This is a Gate 3 human check, per Gate 1 D10. The state it needs is the user signed in to nuget.org and to the repository's GitHub settings; the action that produces it is creating the two.

## Scope

The two workflow files, one new and one deleted script under `.github/scripts/`, the README's Releasing section, and a new ADR. The two operator setups, the nuget.org policy and the GitHub environment `nuget`, are made by the user before this session's PR merges. They are Gate 3 human checks per Gate 1 D10, because the merge itself is the first trigger.

### Not in scope

- Symbol packages (`.snupkg`), SourceLink, `ContinuousIntegrationBuild`, and package signing; `EnableSourceControlManagerQueries=false` stays (Gate 1 D13).
- Any change to package source, its version, or the API/SPA build version scheme (`compute-version.mjs`).
- Observing the first publish (0.1.0 on nuget.org, the tag, the release). It happens only after the merge, so it is routed to the rewritten backlog row :132 (DoD13) and never to a Gate 3 check (`.sir/lessons.md:34`).
- A required reviewer on the `nuget` environment (Gate 1 D5).
- A change to the `main` ruleset: the DoD8 check rides inside the already-required `Build and Test` check.
- Refusing a version with a leading zero (`01.0.0`). The inherited version rule accepts it, and nuget.org normalizes it to `1.0.0`, so the check would miss a published `1.0.0`. No version in this repository has one (architect's advisory).

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| Which files are the package's inputs, for the PR check and the publish trigger? | `src/DMAuth.AspNetCore/**` (the project, its sources and the packed README) and `Directory.Build.props` (which sets the package's `Nullable` and `ImplicitUsings`). `global.json` is excluded: its `rollForward: latestFeature` means it does not pin the SDK that builds the package, so a change to it is not a change to the package. The publish trigger adds the workflow file and the version script, so a change to the publish route re-runs it, which publishes nothing when the version is already out. | 1 | `src/DMAuth.AspNetCore/DMAuth.AspNetCore.csproj:13-37`; `Directory.Build.props:2-6`; `global.json:3-4` |
| Where does the PR check run so that it blocks a merge? | As a step in `CI/CD`'s `Build and Test` job, limited to `pull_request`, because `Build and Test` is the only required check; a separate job or workflow would not block without a ruleset change. | 1 | `.github/rulesets/main.json:31-38` |
| How is "already on nuget.org" decided? | By `GET https://api.nuget.org/v3-flatcontainer/<lowercased id>/index.json`: a 404 means the id has never been published, and a 200 lists the lowercased versions. Unlisted versions stay listed there, which is right, because nuget.org refuses to push an existing version either way. | 1 | Measured this session: 404 for `dmauth.aspnetcore`, 200 for `newtonsoft.json` listing `13.0.3` |
| Retire or repurpose `check-package-tag.mjs` (Gate 1 D8)? | Retire it and add `check-package-version.mjs`. Its only caller is the tag check this session removes, and the new question (is this version on nuget.org) shares only its version-format rule, which the new script keeps. | 4 | `.github/workflows/publish-aspnetcore.yml:35-40`; `git grep -l check-package-tag` outside `.sir/` (2 files: the script itself and `publish-aspnetcore.yml`) |
| Build and publish in one job or two? | Two jobs: build/test/pack with `contents: read`, and publish with `id-token: write` and `contents: write` only. Elevated permissions then never reach the step that builds and runs the repository's code, mirroring `CI/CD`, which grants `id-token: write` only to its deploy jobs. | 1 | discussion D4, D6; `.github/workflows/ci-cd.yml:152-161` |
| Which `NuGet/login` to pin? | `v1.2.0` at commit `8d196754b4036150537f80ac539e15c2f1028841`, the action's only release (2026-04-24). Its required input is `user` (the nuget.org profile name), and its output is `NUGET_API_KEY`. | 3 | `gh api repos/NuGet/login/releases`; `repos/NuGet/login/contents/action.yml`; Microsoft Learn, "Trusted Publishing on nuget.org" |
| What if the push succeeds and creating the release fails? | The run fails. **Re-run failed jobs** reruns only the publish job, with the build job's outputs and `GITHUB_SHA` from the first attempt. Its push is a no-op (`--skip-duplicate`), and its release step creates the release at the run's own commit; that is the recovery. **Re-run all jobs** re-asks nuget.org, finds the version, and skips the publish job. A new run of a later commit never creates a release for an already-published version, because its build job finds the version present. After the 30-day re-run window, the fallback is `gh release create` by hand (C2 O2). | 3 | GitHub Docs, "Re-running workflows and jobs": jobs not re-run "keep their outputs from the previous attempt", and the re-run uses "the same `GITHUB_SHA`"; discussion D6, D7 |
| Can two tasks build at once, and do injected defects need ordering? | Yes, and no. No criterion runs `dotnet` or `npm`. Criteria run only `node` (the script and the js-yaml reader), actionlint and grep/awk, and no task's injection target is read by a peer's criterion. All four tasks have `dependsOn: []`. | 1 | `manifest.json` criteria text (architect's report) |
| Which commit's files and version does the PR check read? | The checked-out commit. On `pull_request` that is the merge of the PR into `main`, so its version is what the publish workflow will see after the merge. The changed files are that commit's difference from its first parent, so later commits on `main` are never counted against the PR. | 4 | GitHub Docs, "Events that trigger workflows", `pull_request`: `GITHUB_SHA` is the last merge commit (not re-fetched this session) |
| Which YAML reader do criteria use? | js-yaml 4.1.1, already installed in the main checkout's `src/DMAuth.Client/node_modules` (untracked, outlives every phase), called through one `node -e` form named in T2 and T3 criterion 1. | 1 | `src/DMAuth.Client/node_modules/js-yaml/package.json` (`"version": "4.1.1"`) |
| Why also `if: github.ref == 'refs/heads/main'` when the environment already limits branches? | Defence in depth, matching `CI/CD`'s deploy jobs, and it holds even if the environment were deleted and auto-recreated without a branch rule. | 1 | `.github/workflows/ci-cd.yml:155-157` |
| Concurrency for the publish job? | A job-level group `publish-aspnetcore` with `cancel-in-progress: false`, as the deploy jobs use. | 1 | `.github/workflows/ci-cd.yml:162-164` |
| Can row :132 be removed rather than rewritten (Gate 1 D12)? | No. Under PR mode the records commit, and with it the backlog edit, lands before the PR opens, so no observation of the post-merge publish can reach it. The row is rewritten to carry that observation. | 1 | `.sir/config.json:31`; discussion D10, D12 |

## Contracts

- [C1 — `check-package-version.mjs` command line](contracts/C1-check-package-version.md): invocation, request, the absent, present and refusal reports, and the consumer rule. Defined by T1; called by T2 and T3.
- [C2 — the publish route](contracts/C2-publish-workflow.md): workflow identity, triggers and re-run behaviour, jobs and permissions, environment and concurrency, Trusted Publishing, the release record, and the PR check. O1-O6 defined by T2, O7 by T3; documented by T4.

## Open questions

None. The questions Gate 2 asks are in its section 1.
