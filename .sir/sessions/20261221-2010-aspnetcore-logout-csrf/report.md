sir-sdlc 1.0.62 — Gate 3 report — Small

**Decisions needed:** none — the one escalation (E1, the package version) was answered at Gate 1 with 0.2.0, the review raised no blocking finding, and the one disposition this gate asked (the `README.md:369` contract gap) was answered fix now and is fixed in revision round 1.

This is the second render of this gate. The first rendered C1-C9 as below, H1 awaiting its result, and one contract gap, `README.md:369`: the custom-logout example mapped a bodyless `MapPost` over `IDmAuthSignOut` with no CSRF guard, right after line 366 says such an endpoint owns its own guard. You answered H1 passed and the contract gap fix it now. The implementer guarded the example (revision round 1, README.md only), the reviewer re-reviewed it, C10 was added for it, and no round-0 verdict was superseded.

## 2. Acceptance criteria

- **C1** · met · injected defect, reviewer-reproduced: `DmAuthLogoutEndpoint.cs:43-46` returns the 400 with the C1 message before `SignOutAsync` is called, and `HasRequiredHeader` (lines 58-67) requires `Count == 1` and an Ordinal match, as `RequireXRequestedWithHeaderAttribute.cs` does; with the header the 204/401 path is the base code. Three single-site injections, each reverted: `>= 1` at line 62 reddened the two-values test, `OrdinalIgnoreCase` at line 66 reddened the lowercase test, and a `SignOutAsync` call added at line 45 reddened the three signed-in 400 tests on the cookie assertion.
- **C2** · met · red step, reviewer-reproduced: the three tests (missing header, `xmlhttprequest`, two values) assert through `AssertRefusedAndSessionKeptAsync` (test file lines 283-299) the 400, the C1 message, no deleted session cookie, the session's refresh token read back unchanged, and that token exchanged at `/connect/token` with 200. With the base `DmAuthLogoutEndpoint.cs` copied in, `dotnet test tests/DMAuth.Tests.Integration/DMAuth.Tests.Integration.csproj --filter "FullyQualifiedName~DmAuthEndpointRouteBuilderExtensionsTests.Logout"` failed 4 of 7 (204 found, and 401 for the no-session test). The reviewer also showed the refresh-token read and the `/connect/token` exchange failing each on its own under the sign-out injection.
- **C3** · met · reviewer-reproduced: `PostLogoutAsync` sends the header; the three existing logout tests keep their assertions (`RevokesRefreshToken`'s exchange moved into the identical `ExchangeRefreshTokenAsync` helper); `Logout_WithoutRequestedWithHeaderWhenNotSignedIn_Returns400` pins the header-before-session order and was red at base with 401.
- **C4** · met: the class summary, method summary and `<returns>` of `DmAuthLogoutEndpoint` (lines 5-38) and the logout sentence of `MapDmAuthEndpoints` (`DmAuthEndpointRouteBuilderExtensions.cs:21-26`) state the header, the order and the 400; every description line is `///` and two tabs.
- **C5** · met: the sample's `fetch` in `HomePage.cs` sends `headers: { 'X-Requested-With': 'XMLHttpRequest' }`, and its comment gives the 400, the CSRF guard and the CORS preflight as the reason.
- **C6** · met: `README.md:364` states the header, the 400 and the order, and `README.md:366` says an app's own logout over `IDmAuthSignOut` owns its own CSRF guard; `src/DMAuth.AspNetCore/README.md:49` and `:55` say the same.
- **C7** · met: the csproj diff is one line, `<Version>0.1.0</Version>` to `0.2.0`.
- **C8** · met · reviewer-reproduced: `dotnet build src/DM-Auth.sln --no-incremental` 0 warnings, 0 errors; the AspNetCore filter run passed 54 of 54 (50 at base); `dotnet test src/DM-Auth.sln --no-build` Unit 408/408 and Integration 384/384, with no flake and no repeat.
- **C9** · applied after approval: `.sir/backlog.md`'s 20261218-0016-dotnet-client-package [security risk] row (the package logout X-Requested-With guard) is deleted, and the 20261218-2331-aspnetcore-auto-publish [release] license row is reworded to bump `<Version>` to the version after 0.2.0, in this gate's backlog edit.
- **C10** · met · reviewer-reproduced: `README.md:371-376` reads `XRequestedWith` and returns `Results.BadRequest()` before `SignOutAsync` unless there is exactly one value equal to `XMLHttpRequest` under `StringComparison.Ordinal`; `README.md:369` and `:378` still sign out at `/account/sign-out`, redirecting to `/` or answering 401. The reviewer pulled lines 369-379 into a fresh net10.0 Web project with `TreatWarningsAsErrors`, `Nullable` and `ImplicitUsings` against the built `DMAuth.AspNetCore.dll`, and `dotnet build` gave 0 warnings, 0 errors. `dotnet build src/DM-Auth.sln` gave 0 and 0 and the AspNetCore filter run passed 54 after the round; the endpoint and test files are byte-identical to round 0's.

**Human checks.** Gate 1 listed none; one is added, because the reviewer returned it as a human observation: no test runs the sample page's script.

H1, this session's: sign out of the sample and see the header on the request.

1. Make sure the local database has no pending migration: `dotnet ef database update --project src/DMAuth.Infrastructure --startup-project src/DMAuth.Web`.
2. Start the API: `dotnet run --project src/DMAuth.Web --launch-profile https`, and the SPA: `npm --prefix src/DMAuth.Client run dev`.
3. Where the sample has no client yet, register a Confidential client at `/clients` with redirect URI `http://localhost:5080/signin-oidc` and scopes `openid profile email offline_access`, and set `DmAuth:ClientId` and `DmAuth:ClientSecret` with `dotnet user-secrets set ... --project samples/DMAuth.AspNetCore.Sample`, as `samples/DMAuth.AspNetCore.Sample/README.md` gives.
4. Run the sample: `dotnet run --project samples/DMAuth.AspNetCore.Sample`, open `http://localhost:5080`, sign in, open the browser's network tab, and choose **Sign out**. Pass: the `POST /auth/logout` request carries `X-Requested-With: XMLHttpRequest`, gets 204, and the page reloads to `Signed out`. Fail: the request has no header, gets 400, or the page stays signed in.

These commands were read from `samples/DMAuth.AspNetCore.Sample/README.md`, not run here, because they start the API, a Vite dev server and the sample on your machine. On this track the main checkout is the session branch `fix/aspnetcore-logout-csrf` until the pull request merges; after the merge the same commands run from the main checkout at `main`. Stop all three when you are done.

H1 result: passed, as you reported at this gate.

Still open in `.sir/backlog.md`, each made from the main checkout at `main` by the steps its own row gives:

- 20261210-1908-azure-infra-bicep: the rest of the runbook walkthrough after a redeploy re-runs both Run Commands.
- 20261214-1744-vm-deploy-cicd: the GitHub and Azure setup in `docs/deployment.md` section 15 and the 21 observations of the `CI/CD` workflow, the ruleset and vm-shared.
- 20261215-2015-ci-cd-migrations: the migrations steps of the first `CI/CD` push run after its merge, the `__EFMigrationsHistory` listing on vm-shared, and `setup.ps1`'s tool-restore banner.
- 20261216-1651-user-self-service: the computed version in the `CI/CD` run, `GET /api/version`, and the version in the deployed SPA.
- 20261218-2331-aspnetcore-auto-publish: the first re-run of a `Publish DMAuth.AspNetCore` run.

## 3. What ran

- **T1** · sir-backend-engineer (dispatched twice), then sir-reviewer (dispatched twice) · backend · opus / opus · 2 reviews · 1 round · uncommitted
- Revision round 1 was the Gate 3 fix-now of the `README.md:369` contract gap: the implementer changed `README.md` lines 369-370 into 369-379 and nothing else, and the re-review passed it against C10.
- `src/DMAuth.AspNetCore/DmAuthEndpointRouteBuilderExtensions.cs` was not on the Gate 1 surface; it was added to the implementer's list for C4, because its `MapDmAuthEndpoints` summary describes the logout responses. It changes XML documentation only.
- Change surface, against `HEAD` (10ee85f): `git diff --stat HEAD -- README.md samples/DMAuth.AspNetCore.Sample/HomePage.cs src/DMAuth.AspNetCore/DMAuth.AspNetCore.csproj src/DMAuth.AspNetCore/DmAuthEndpointRouteBuilderExtensions.cs src/DMAuth.AspNetCore/Endpoints/DmAuthLogoutEndpoint.cs src/DMAuth.AspNetCore/README.md tests/DMAuth.Tests.Integration/AspNetCore/Endpoints/DmAuthEndpointRouteBuilderExtensionsTests.cs` reports 7 files changed, 214 insertions, 27 deletions (the first render, before revision round 1, read 204 and 26). `git status --short` over the same paths shows them modified and no new file. The full diff is `git diff HEAD --` over the same paths.
- Nothing is committed yet: the one commit comes after approval, on `fix/aspnetcore-logout-csrf`. Under PR mode GitHub performs the merge, so there is no local merged-tree comparison.

## 4. Advisory findings

- cosmetics: 4
  - `README.md:378`: the guarded example still answers success with `Results.Redirect("/")`; under the guard only script can call it, and a `fetch` follows the 302 without navigating, so a 204 and a script reload, as the package endpoint does, would show the pattern more accurately (raised by the revision round's re-review).
  - `src/DMAuth.AspNetCore/Endpoints/DmAuthLogoutEndpoint.cs`: the working copy has LF line endings where `.editorconfig:11` sets CRLF; `core.autocrlf=true` normalises it on commit, so the committed blob is unaffected.
  - `src/DMAuth.AspNetCore/Endpoints/DmAuthLogoutEndpoint.cs:35`: the XML doc quotes the body as `{"message": "..."}` with a space, while the wire JSON has none, copying `RequireXRequestedWithHeaderAttribute.cs`.
  - `README.md:395` (`:386` before revision round 1): keeps `0.1.0` in an example error message; it is illustrative, not stale.
