# Coverage

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| DoD1 project identity and solution entry | T1 c1, T3 c1 | covered | met (T1 c1, T3 c1 met) |
| DoD2 pack, metadata, dependencies | T1 c2-c5 | covered | met (T1 c2-c5 met) |
| DoD3 registration settings | T1 c7-c10, c15, c31 | uncovered in part (PKCE S256 checked by no criterion); Gate 2 D2: added to T1 c15 | met (T1 c7-c10, c15, c31 met) |
| DoD4 missing settings fail at startup | T1 c11, c12 | covered | met (T1 c11, c12 met) |
| DoD5 sign-in end to end | T1 c13, c14 | covered | met (T1 c13, c14 met) |
| DoD6 refresh on expiry | T1 c16-c19 | covered | met (T1 c16-c19 met) |
| DoD7 failed refresh signs out | T1 c20, c21 | covered | met (T1 c20, c21 met) |
| DoD8 sign-out revokes with client credentials | T1 c22-c27, T2 c7 | covered | met (T1 c22-c27, T2 c7 met) |
| DoD9 opt-in login and logout endpoints | T2 c1-c8 | covered | met (T2 c1-c8 met in the round-2 review, against C1 O5 as amended by A1) |
| DoD10 package tests in the CI test command | T3 c12, c13 | covered | met (T3 c12, c13 met) |
| DoD11 sample app | T3 c2-c11 | covered | met (T3 c2-c11 met) |
| DoD12 CI packs every run | T4 c1, c2 | covered | met (T4 c1, c2 met) |
| DoD13 tag-only publish workflow | T4 c3-c14 | covered | met (T4 c3-c14 met) |
| DoD14 README section | T5 c1-c9 | covered | met (T5 c1-c9 met) |
| DoD15 browser human check | Gate 3 human check | uncovered; Gate 2 D3: a Gate 3 human check, with the setup DoD15 names (the user applies any pending `localhost\Dev` migration; the orchestrator stages the rest) | met (human check H1: all steps passed in the browser at `http://localhost:5080/`, the stack run from the session worktree at `bc99db8` with the SPA restarted as `VITE_API_BASE_URL=https://localhost:7259 npm --prefix <worktree>/src/DMAuth.Client run dev -- --port 5174 --strictPort`) |
| DoD16 backlog row for first publish and DM Fitness adoption | orchestrator | uncovered; Gate 2 D4: the orchestrator's, appended in Gate 3's `.sir/backlog.md` edit; evidence is the row's text read from the records commit (`git show <records commit> -- .sir/backlog.md`), recorded in this cell's End state | applied after approval |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| C1 O1 `DmAuthOptions` | T1 | T3 | covered | applied: the options type is bound by `samples/DMAuth.AspNetCore.Sample/Program.cs:6-9` through `AddDmAuth`'s `Action<DmAuthOptions>` delegate, whose parameter type is inferred, so the whole-word search at `bc99db8` finds no hit outside T1's files and the tests |
| C1 O2 `DmAuthDefaults` | T1 | T2, T3 | covered | called: `src/DMAuth.AspNetCore/DmAuthEndpointRouteBuilderExtensions.cs` (T2) and `samples/DMAuth.AspNetCore.Sample/HomePage.cs` (T3) |
| C1 O3 `AddDmAuth` | T1 | T3 | covered | called: `samples/DMAuth.AspNetCore.Sample/Program.cs` |
| C1 O4 `IDmAuthSignOut` | T1 | T2 | covered | called: `src/DMAuth.AspNetCore/Endpoints/DmAuthLogoutEndpoint.cs` |
| C1 O5 `MapDmAuthEndpoints` | T2 | T3 | covered | called: `samples/DMAuth.AspNetCore.Sample/Program.cs` |
| C2 O1 `DmAuthTestAccount` | T1 | T2 | covered | called (test seam): `tests/DMAuth.Tests.Integration/AspNetCore/Endpoints/DmAuthEndpointRouteBuilderExtensionsTests.cs` |
| C2 O2 `ClientAppHost` | T1 | T2 | covered | called (test seam): `tests/DMAuth.Tests.Integration/AspNetCore/Endpoints/DmAuthEndpointRouteBuilderExtensionsTests.cs` |
| C3 O1 version source | T1 | T4 | covered | applied: read by `.github/workflows/publish-aspnetcore.yml` (`dotnet msbuild ... -getProperty:Version`) |
| C3 O2 release tag | T4 | T5 | covered | applied: `.github/workflows/publish-aspnetcore.yml` trigger `aspnetcore-v*` and `.github/scripts/check-package-tag.mjs` |
| C3 O3 publish workflow | T4 | T5 | covered | applied: `.github/workflows/publish-aspnetcore.yml` |
