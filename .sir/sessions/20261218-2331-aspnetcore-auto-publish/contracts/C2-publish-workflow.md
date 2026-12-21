<!-- frozen: 20261218-2331-aspnetcore-auto-publish, Gate 2 -->

# C2 — the publish route: workflow, environment, release record and pull-request check

O1-O6 defined by T2 (`.github/workflows/publish-aspnetcore.yml`); O7 defined by T3 (`.github/workflows/ci-cd.yml`). Documented by T4 in the README's DMAuth.AspNetCore `### Releasing` section and in ADR-013; the operator reads O1, O4 and O5 to make the one-time setup.
Markdown fallback: workflow names, environment and secret names have no interface-file form.

## O1. Workflow identity

- File: `.github/workflows/publish-aspnetcore.yml`. The nuget.org Trusted Publishing policy names it by file name only: `publish-aspnetcore.yml`.
- Workflow `name`: `Publish DMAuth.AspNetCore`.

## O2. When it runs, and what a run does

- Triggers, exactly: `push` to branch `main` with `paths` `src/DMAuth.AspNetCore/**`, `Directory.Build.props`, `.github/workflows/publish-aspnetcore.yml`, `.github/scripts/check-package-version.mjs`; and `workflow_dispatch` with no inputs. No `tags`, `pull_request` or other trigger.
- Every run: the build job (O3) builds and tests `src/DM-Auth.sln` in Release, packs DMAuth.AspNetCore, uploads the `.nupkg`, and asks C1 whether nuget.org has the csproj `<Version>`.
- The publish job (O3) runs only when `github.ref` is `refs/heads/main` and the build job found the version absent (C1 exit 0). A C1 refusal fails the build job, so nothing publishes.
- `workflow_dispatch` on `main` behaves as a push. On any other ref it builds, tests and packs, and the publish job is skipped.
- A run whose version is already on nuget.org pushes nothing and creates no tag and no release.
- **Re-run failed jobs** of a run whose push succeeded but whose release step failed reruns the publish job with that run's build outputs: the push is a no-op through `--skip-duplicate`, and the release is created at that run's own commit (`$GITHUB_SHA` is the run's commit). This is the recovery for a failed release step.
- **Re-run all jobs** re-asks C1: once nuget.org lists the version, the publish job is skipped and nothing is created; before it lists it, the publish job runs, its push is a no-op, and its release step fails if the release already exists.
- Fallback when the run can no longer be re-run: `gh release create aspnetcore-v<version> --target <the run's commit SHA> --generate-notes`, by hand.

## O3. Jobs

| Job id | `name` | Token permissions | Runs |
|---|---|---|---|
| `build` | `Build, test and pack DMAuth.AspNetCore` | `contents: read` only | every run |
| `publish` | `Publish DMAuth.AspNetCore to nuget.org` | exactly `id-token: write` and `contents: write`, declared on the job | `needs: build`, per O2 |

No other job exists; nothing outside the `publish` job holds `id-token` or `contents: write`.

## O4. Environment and concurrency

- The `publish` job runs in the GitHub environment `nuget`. The operator creates it with deployment branches limited to `main` and no required reviewer (Gate 1 D5).
- The `publish` job has the job-level concurrency group `publish-aspnetcore` with `cancel-in-progress: false`.

## O5. Trusted Publishing

- Login step: `NuGet/login@8d196754b4036150537f80ac539e15c2f1028841 # v1.2.0`, its input `user` set to `${{ secrets.NUGET_USER }}`.
- `NUGET_USER` is a secret of the environment `nuget` holding the nuget.org profile name (username, not e-mail) of the package's owner (Gate 2 D1).
- The temporary key is the login step's output `NUGET_API_KEY`; no repository or environment secret named `NUGET_API_KEY` exists or is read.
- nuget.org policy, made by the operator on nuget.org: repository owner `dmarquez-dev`, repository `dm-auth`, workflow file `publish-aspnetcore.yml`, environment `nuget`.
- Push: `dotnet nuget push` of the build job's `.nupkg` to `https://api.nuget.org/v3/index.json` with that key and `--skip-duplicate`.

## O6. Release record

- After the push step succeeds, the publish job runs `gh release create aspnetcore-v<version> --target "$GITHUB_SHA" --generate-notes`, `<version>` the build job's version output. The command creates the tag `aspnetcore-v<version>` at the run's commit and the GitHub release with generated notes.
- Tags record what shipped and trigger nothing.
- A published nuget.org version can be unlisted but never deleted.

## O7. Pull-request check (in `CI/CD`'s `Build and Test` job)

- Step `name`: `Check the DMAuth.AspNetCore version is not on nuget.org`.
- Runs only when `github.event_name` is `pull_request`; never on `push` or `workflow_dispatch`.
- Package inputs: any path under `src/DMAuth.AspNetCore/`, and the root `Directory.Build.props`.
- No package input changed: passes without asking nuget.org.
- A package input changed: asks C1 for `DMAuth.AspNetCore` and the csproj `<Version>` of the checked-out pull-request commit. C1 exit 0 passes. C1 exit 2 fails the step after printing exactly this line on stdout:
  `::error::DMAuth.AspNetCore <version> is already on nuget.org: bump <Version> in src/DMAuth.AspNetCore/DMAuth.AspNetCore.csproj`
  where `<version>` (lower case) is replaced by the version, and `<Version>` (capital V) is literal text, the csproj element's name. For 0.1.0 the line reads `::error::DMAuth.AspNetCore 0.1.0 is already on nuget.org: bump <Version> in src/DMAuth.AspNetCore/DMAuth.AspNetCore.csproj`.
  Any other status fails the step with C1's own reason line.
