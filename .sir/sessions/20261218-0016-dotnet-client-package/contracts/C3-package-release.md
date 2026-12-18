<!-- frozen: 20261218-0016-dotnet-client-package, Gate 2 -->

# C3 — package version and release

Defined by T1 (O1) and T4 (O2, O3). Read by T4 (O1) and documented by T5 (all three, in README.md).
Markdown fallback: these are a file location, a tag format, a workflow and a secret name, which have no interface form.

## O1. Version source

The package version is the `<Version>` element of `src/DMAuth.AspNetCore/DMAuth.AspNetCore.csproj`, `0.1.0` at this session. The project file sets it itself, so the value `Directory.Build.props` gives every other project does not reach the package. `dotnet msbuild src/DMAuth.AspNetCore/DMAuth.AspNetCore.csproj -getProperty:Version` prints it.

## O2. Release tag

`aspnetcore-v<version>`, `<version>` being O1's value exactly, e.g. `aspnetcore-v0.1.0`.

## O3. Publish workflow

`.github/workflows/publish-aspnetcore.yml`, triggered only by `push: tags: ['aspnetcore-v*']` — never by a pull request, a branch push or `workflow_dispatch`. In order it:

1. refuses (fails the run) when the pushed tag is not exactly O2 for O1's value;
2. builds and tests `src/DM-Auth.sln` in Release;
3. packs `src/DMAuth.AspNetCore/DMAuth.AspNetCore.csproj` in Release;
4. pushes the `.nupkg` to `https://api.nuget.org/v3/index.json` with the API key from the repository secret `NUGET_API_KEY`.

`.github/workflows/ci-cd.yml` keeps its triggers (pull requests into `main`, pushes to `main`, `workflow_dispatch`), so a tag push never starts its package or deploy jobs. Its `Build and Test` job also packs the package on every run, so a change that breaks packing fails the pull request rather than the release.
