sir-sdlc 1.0.62 — Gate 3 report — 20261218-0016-dotnet-client-package

**Decisions needed:** none open — all four escalations (E1–E4) resolved and no blocking finding was raised. Gate 3's dispositions are answered: fix now for the README authorization note (contract gaps 1) and the first-seen README return-URL rule, both landed as T5's revision round 1 (`d67ddf2`); carry for the logout CSRF guard, the publish-workflow hardening and the spec-routed concurrent refresh; drop for the nuspec `commit` attribute, `--skip-duplicate` and T1 criterion 2's procedure.

## 2. Acceptance criteria

79 of 79 criteria met across 5 tasks (`node validate.mjs criteria manifest.json`: T1 31, T2 10, T3 15, T4 14, T5 9).

- **T1** · backend · 31 criteria · 31 met
- **T2** · backend · 10 criteria · 10 met (round-2 review, against C1 O5 as amended by A1 and the manifest as amended by A2)
- **T3** · backend · 15 criteria · 15 met
- **T4** · backend · 14 criteria · 14 met
- **T5** · backend · 9 criteria · 9 met (round-2 review, after Gate 3's fix-now revision round 1)

Criteria resting on a demonstration (13 criteria, one row each), in the review files' words:

- **T1 c6** · met · injected defect: implementer deleted the summary above `LogoutPath` (`DmAuthDefaults.cs:28-30`): `DmAuthDefaults.cs(28,22): warning CS1591`; reverted and read back.
- **T1 c17** · met · injected defect: implementer injected `Value = properties.GetTokenValue(AccessTokenName),` for `Value = refreshed.AccessToken,` at `DmAuthCookieEvents.cs:97`: `Expected string not to be "eyJhbGciOiJSUzI1NiIsImtpZCI6Ilp5NThURk1x…"`; reverted.
- **T1 c18** · met · injected defect: implementer injected `context.ShouldRenew = false;` at `DmAuthCookieEvents.cs:80`: `Expected response.StatusCode to be HttpStatusCode.OK {value: 200}, but found HttpStatusCode.Found {value: 302}`; reverted.
- **T1 c23** · met · reviewer-reproduced: removed `client_id` and `client_secret` from the revocation form only (`DmAuthTokenClient.cs:143-144`): `Expected refresh.StatusCode to be HttpStatusCode.BadRequest {value: 400}, but found HttpStatusCode.OK {value: 200}`; reverted, hash matches the pre-injection file.
- **T2 c1** · met · red step: answered 404 under the stub; passed in the reviewer's 50/50 run.
- **T2 c3** · met · injected defect, reviewer-reproduced: `IsLocal(returnUrl)` → `!string.IsNullOrEmpty(returnUrl)` at `DmAuthReturnUrl.cs:32`: `Failed: 1`, actual `"https://evil.example/"`; reverted, `cmp` IDENTICAL.
- **T2 c5** · met · amended (A2: 8 cases, adding `/` + TAB + `/evil.example`) · red step, reviewer-reproduced: reviewer narrowed `ContainsAnyInRange('\u0000', '\u001F')` to end at `'\u0008'`: theory `Passed: 7, Failed: 1` on `(returnUrl: "/\t/evil.example")`; reverted, `cmp` IDENTICAL.
- **T2 c7** · met · injected defect, reviewer-reproduced: the logout handler's sign-out replaced with a cookie-only `SignOutAsync`: criterion 6's test passed, `Logout_WhenSignedIn_RevokesRefreshToken` failed `Expected refresh.StatusCode to be ... BadRequest {value: 400}, but found ... OK {value: 200}`; restored, `cmp` IDENTICAL.
- **T2 c8** · met · injected defect: implementer deleted `group.AllowAnonymous();` at `DmAuthEndpointRouteBuilderExtensions.cs:48`: `Expected ... Unauthorized {value: 401}, but found ... Found {value: 302}`; reverted.
- **T3 c9** · met · reviewer-reproduced, injected defect: name claim `<img src=x onerror=alert(1)>` and a markup `expires_at` found both encoded, exit 0; `WebUtility.HtmlEncode(` → `(` at `HomePage.cs:39` made it fail (exit 1); reverted, `cmp` exit 0.
- **T4 c11** · met · reviewer-reproduced: `aspnetcore-v0.2.0 0.1.0` exits 1; with `check-package-tag.mjs:37` replaced by a prefix-only `!tag.startsWith(tagPrefix)`, it exited 0.
- **T4 c12** · met · reviewer-reproduced: `aspnetcore-v0.1.0-rc.1 0.1.0` exits 1; with line 37 as `!tag.startsWith(expectedTag)`, it exited 0.
- **T4 c13** · met · reviewer-reproduced: `v0.1.0 0.1.0` exits 1; with line 37 as `!tag.endsWith(packageVersion)`, it exited 0.

Criteria an amendment changed (besides T2 c5 above):

- **T2 c10** · met · amended (A2: at least 50 tests): filtered run `Passed: 50, Skipped: 0, Total: 50`.
- **T3 c13** · met · amended (A2: Integration at least 380): Unit 408 of 408, Integration 380 of 380.

Every row lives in `reviews/T1.md` to `reviews/T5.md`.

**Coverage** (as mapped at Gate 2, amended where an amendment changed a contract, and checked at Gate 3): DoD1–DoD14 met by their covering tasks' verdicts; every contract operation reached (`called` for C1 O2–O5, `called (test seam)` for C2 O1–O2, `applied` for C1 O1 and C3 O1–O3). Exceptions:

- **DoD3** · uncovered in part at Gate 2 (PKCE S256), Gate 2 D2 added it to T1 c15 · met.
- **DoD15** · uncovered at Gate 2, Gate 2 D3 made it a Gate 3 human check · met (human check H1, all steps passed).
- **DoD16** · uncovered at Gate 2, Gate 2 D4 made it the orchestrator's backlog row · applied after approval.

**Limits:** none — every verification command ran in the worktree (the client tests after `npm ci --legacy-peer-deps` there: 198 of 198).

**Human checks.** Gate 1 (D13) expected one, and this is the one. T4's two observations are not Gate 3 checks: the first nuget.org publish is the DoD16 backlog row, and the pull request's pack step is reported by the closeout's wait as CI at the merge.

**H1 — browser sign-in, refresh and sign-out through the sample (DoD15): passed.** The user reported every step passed on the second run; the first run fell back to the SPA's `/dashboard` after login because the SPA had been started without `VITE_API_BASE_URL`, a staging error corrected in step 2. The orchestrator staged the stack from the session worktree and stopped it after the check:

1. Data touched: the real local database `localhost\Dev` (all 7 migrations already applied, `dotnet ef migrations list` printed none pending). The orchestrator registered a test user, `sir-gate3-0016@example.test` (display name `Gate Three Tester`; the password is given beside this card and recorded nowhere), and a Confidential client `DMAuth.AspNetCore Sample (Gate 3)` with redirect URI `http://localhost:5080/signin-oidc`. Sign-in adds consent, code and token rows for them. The sample's client id and secret are in its user secrets.
2. Running: the API (`dotnet run --project <worktree>/src/DMAuth.Web --launch-profile https -- --Jwt:AccessTokenExpiryMinutes=1 --Client:BaseUrl=http://localhost:5174 --Cors:AllowedOrigins:0=http://localhost:5174`), the SPA dev server (`VITE_API_BASE_URL=https://localhost:7259 npm --prefix <worktree>/src/DMAuth.Client run dev -- --port 5174 --strictPort`, on port 5174 because port 5173 is held by another project's dev server; `VITE_API_BASE_URL` names the API origin because the SPA follows an absolute `/connect/authorize` return URL after login only on that origin and otherwise falls back to `/dashboard`, as `LoginPage.test.tsx` pins), and the sample (`dotnet run --project <worktree>/samples/DMAuth.AspNetCore.Sample`, on `http://localhost:5080`). `<worktree>` is `C:/Users/dmarq/Development/Repos/dm-auth/.claude-worktrees/20261218-0016-dotnet-client-package`.
3. Open `http://localhost:5080/`, typing the `http://` in full. Pass: the page reads `Signed out` with a `Sign in` link.
4. Choose **Sign in**. Pass: DM Auth's login page appears (on `localhost:5174`), then after signing in as the test user, its consent page; after **Allow**, the sample shows `Signed in as Gate Three Tester` and an access-token expiry about one minute ahead.
5. Wait more than a minute and reload. Pass: the name still shows and the expiry has moved later.
6. Choose **Sign out**. Pass: the page reloads to `Signed out`; in devtools Network, `POST /auth/logout` answered `204`. Choose **Sign in** again. Pass: it goes back to DM Auth, which may skip the password prompt.
7. Fail: any pass condition not met.

The orchestrator stopped the processes it started before the approval question (no process runs from the worktree now), so nothing holds the worktree when it is removed. After the merge, the same check runs from the main checkout with the commands above, with the main repository root in place of `<worktree>`.

Human checks still open in `.sir/backlog.md`, each made from the main checkout at `main` with the steps its row gives:

- 20261210-1908-azure-infra-bicep: the rest of the vm-shared runbook walkthrough after a redeploy re-runs both Run Commands (shared bootstrap re-run, SNI bindings kept, the scheduled certificate renewal, the key-ring failure check).
- 20261214-1744-vm-deploy-cicd: the GitHub and Azure setup in `docs/deployment.md` section 15, then the `CI/CD` run's 21 observations on GitHub and on vm-shared.
- 20261215-2015-ci-cd-migrations: the first `CI/CD` push run generating and applying the migrations script, and `setup.ps1` restoring the local tools.
- 20261216-1651-user-self-service: the computed version in the first `CI/CD` push run, at `/api/version`, and in the deployed SPA.

## 3. What ran

- **T1** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · 7d8305c (the implementer stopped on E3 and was continued after the SDK reinstall; not a crash)
- **T2** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 2 reviews (the second after amendments A1 and A2, uncharged) · 0 rounds · 0 redispatches · e6c4937
- **T3** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 1 redispatch (the agent died on an API rate limit) · 33d8b20
- **T4** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · bc99db8
- **T5** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 2 reviews · 1 round (Gate 3 fix-now revision round 1, over `ac517e2`) · 0 redispatches · d67ddf2

Also dispatched: sir-architect (decomposition, opus) and sir-git (init-session and six task commits, the sixth T5's revision, haiku).

Change surface: `80fedb4..d67ddf2` (`git merge-base main feat/dotnet-client-package` to the branch tip), 6 commits, 47 files changed, 3733 insertions, 0 deletions. `git diff 80fedb4..d67ddf2` shows it in full. GitHub performs the merge after this gate, under PR mode, so there is no local merged tree to compare.

Amendments (2), both authorised by E4:

- **A1** · `contracts/C1-package-api.md` · O5's local return URL now also contains no control character (U+0000–U+001F or U+007F); `/<TAB>/host` resolves to `/`.
- **A2** · `manifest.json` · T2 c5 gains the tab case (8 cases); T2 c10's minimum becomes 50 tests; T3 c13's Integration minimum becomes 380.

## 4. Advisory findings

Contract gaps: 3

- `README.md:318-323` at `bc99db8` (T1 A; fixed in `d67ddf2`): `AddDmAuth` registers no authorization services, as C1 O3 says; an app using `UseAuthorization` or `RequireAuthorization` must call `AddAuthorization()` itself, which the package README and the sample show and the root README's registration example does not.
- `src/DMAuth.AspNetCore/DMAuth.AspNetCore.csproj:23` (T1 B): `EnableSourceControlManagerQueries` false makes criterion 3's literal `<repository … />` hold, at the cost of no `commit` attribute in the nuspec.
- `.github/workflows/publish-aspnetcore.yml:54` (T4): no `--skip-duplicate`, so a re-run after a successful push fails at the push step; C3 O3 and criterion 7 are silent.

Correctness risks: 2

- `src/DMAuth.AspNetCore/Endpoints/DmAuthLogoutEndpoint.cs:29` (T2): `POST /auth/logout` has no CSRF guard beyond the session cookie's `SameSite=Lax`, where DM Auth's own logout requires an `X-Requested-With` header; C1 O5 asks for none.
- `.github/workflows/publish-aspnetcore.yml:20-22, 53` (T4, and the harness's automated security review, rated HIGH): any `aspnetcore-v*` tag push publishes, from any commit, with a repository secret and no `environment:` protection; matches C3 O3 as frozen.

Session conduct: 1

- T1 criterion 2 (T1 D): until T3 added the package to the solution, `pack --no-build` after the solution build packed whatever `bin/Release` a direct build last left, so it would have failed on a clean checkout at T1's commit; resolved when T3 c1 landed.

Test and CI concerns: 1, in `reviews/T1.md`.

**First seen at this gate:** `README.md:360` at `bc99db8` states the local return-URL rule without the control-character clause amendment A1 added, so it calls `/<TAB>/host` local where the code resolves it to `/`. T5 committed the README (`ac517e2`) before A1; this session caused it, and fixed it in `d67ddf2`.

**Spec routing:** `spec.md` *Not in scope* routes to the backlog: two requests that arrive together after the access token expires both refresh with the same refresh token, and DM Auth's rotation may reject the second or end the session (not measured).

## 5. Metrics

- **userInteractions** · 5 (Gate 1, Gate 2, the E3 and E4 escalations, Gate 3; the closeout question rides in Gate 3's approval dialog and adds nothing)
- **escalationsRaised** · 4 (E1 at Gate 1, E2 at Gate 2, E3 and E4 in implement)
- **reviewRounds** · 1 (T5's Gate 3 fix-now revision round 1; T2's second review was amendment-caused and is excluded)
