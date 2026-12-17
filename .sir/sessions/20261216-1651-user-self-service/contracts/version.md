<!-- frozen: 20261216-1651-user-self-service, Gate 2 -->

# Build version (session contract)

Markdown fallback: the boundary is an environment variable and a string format, which have no
language-level interface form.

## Operations crossing a task boundary

| # | Name | Produced by | Consumed by | Declaration |
|---|---|---|---|---|
| V1 | Vite build variable `VITE_APP_VERSION` | T5: `.github/workflows/ci-cd.yml`, job `package-spa`, step `Build client`, `env:` | T9: `src/DMAuth.Client/src/components/AppVersion.tsx` reads `import.meta.env.VITE_APP_VERSION` | The value is the version string V2. Typed by `vite/client` (`src/DMAuth.Client/tsconfig.app.json:7`), as `VITE_API_BASE_URL` is; no new `.d.ts`. |
| V2 | The version string | T5 | T9 (displays it verbatim) | `<MAJOR>.<MINOR>.<PATCH>+<sha7>` in CI, e.g. `1.0.57+4902a3a`; exactly `1.0.0-dev` on any build that is given no version. |

V1 rules the consumer relies on:

- When `VITE_APP_VERSION` is undefined or the empty string, the SPA shows `1.0.0-dev`. The
  fallback literal lives in `AppVersion.tsx` (T9); nothing else declares it on the SPA side.
- The SPA reads the variable at render time, not at module load, so a test can stub it per case
  with `vi.stubEnv`, as `client.ts` reads `VITE_API_BASE_URL` per call (`src/DMAuth.Client/src/api/client.ts:3-5`).
- The value contains only `[0-9A-Za-z.+-]` and is shown as text, never parsed by the SPA.

## Names internal to T5 (recorded for the reader; no other task consumes them)

- `Directory.Build.props` property `DmAuthMajorMinorVersion`, value `1.0` (D8): the only place
  MAJOR.MINOR is declared. `Version` defaults to `$(DmAuthMajorMinorVersion).0-dev`.
- `Directory.Build.props` sets `IncludeSourceRevisionInInformationalVersion` to `false`. Reason:
  the .NET SDK otherwise appends `+<SourceRevisionId>` (or `.<SourceRevisionId>` when the value
  already holds a `+`) to `InformationalVersion` (installed SDK 10.0.403,
  `Sdks/Microsoft.NET.Sdk/targets/Microsoft.NET.GenerateAssemblyInfo.targets:39` defaults the
  switch to true; `:62-73`, target `AddSourceRevisionToInformationalVersion`, appends), so neither
  `1.0.0-dev` nor the CI value would survive the build.
- `.github/scripts/compute-version.mjs`, usage
  `node .github/scripts/compute-version.mjs <props file> <first-parent commit count> <commit sha>`:
  prints exactly the V2 string and a newline and exits 0; on any invalid input prints nothing on
  stdout, one line starting `compute-version: ` on stderr, and exits 1. Valid input: exactly three
  arguments; a readable props file (LF or CRLF) holding exactly one
  `<DmAuthMajorMinorVersion>` element whose value matches `^[0-9]+\.[0-9]+$`; a count matching
  `^[0-9]+$`; a sha matching `^[0-9a-f]{7,40}$`, of which the first 7 characters are used.
- Workflow job `version` (name `Compute the version`), on `refs/heads/main` only, checks out with
  `fetch-depth: 0` (full history), runs the script once in a step with id `compute`, and exposes
  job output `version`. `package-api` and `package-spa` both `needs` it. `package-api` passes
  the value to `dotnet publish` as `-p:InformationalVersion=<value>`; `package-spa` passes it as
  V1. Values reach scripts through `env:`, never through `${{ }}` inside `run:`.
- PATCH is `git rev-list --count --first-parent HEAD` at the built commit (57 at base 4902a3a,
  measured at Gate 1); it does not reset when MAJOR.MINOR is bumped.
