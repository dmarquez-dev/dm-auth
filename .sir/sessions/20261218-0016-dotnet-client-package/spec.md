# DMAuth.AspNetCore client package

Ship `DMAuth.AspNetCore`, a NuGet package that gives a confidential ASP.NET Core app DM Auth sign-in, token refresh and sign-out from one registration call, tested in this repository against the real DM Auth host in-process.

## Context

DM Fitness is the reference integrator. It is already a confidential client that keeps its session on the server. It hand-writes its DM Auth client in 946 lines (`dm-fitness/src/DMFitness.Web/Common/Authentication/*.cs` and `Features/Auth/AuthEndpoints.cs`, `wc -l` at dm-fitness `62cb5a5`), and that copy has already drifted: `DmAuthTokenClient.RevokeAsync` posts no client credentials, so DM Auth answers `invalid_client` (`src/DMAuth.Application/Features/Auth/RevokeToken/RevokeTokenHandler.cs:51-55` at `80fedb4`) and every DM Fitness sign-out leaves its refresh token live. A package tested here against the server it speaks to moves that protocol code into one place, where a server change that breaks it fails this repository's CI. Decisions D1 to D14 in `discussion.md` set the scope. DM Auth has no end_session endpoint, so sign-out ends the app's session and revokes the refresh token, and the user's DM Auth session survives (D12).

## Definition of done

- [ ] DoD1. `src/DMAuth.AspNetCore/DMAuth.AspNetCore.csproj` exists, targets `net10.0`, has package id and root namespace `DMAuth.AspNetCore` and version `0.1.0`, and is in `src/DM-Auth.sln`.
- [ ] DoD2. `dotnet pack src/DMAuth.AspNetCore/DMAuth.AspNetCore.csproj -c Release` produces `DMAuth.AspNetCore.0.1.0.nupkg`. The package carries a description, authors, a repository URL and a package readme, declares no license (Gate 2, E2), and its only dependencies are framework references and the OpenID Connect handler package.
- [ ] DoD3. One registration call on `IServiceCollection`, given DM Auth's authority, a client id and a client secret, registers cookie authentication as the default scheme and the OpenID Connect handler as the challenge scheme with these settings: authorization code flow, PKCE S256, `ResponseMode = Query`, client_secret_post, `SaveTokens = true`, `MapInboundClaims = false`, `GetClaimsFromUserInfoEndpoint = false`, name claim `name`, scopes `openid profile email offline_access`, and a backchannel named `HttpClient` with a 10 s timeout. Tests assert each value: those `OpenIdConnectOptions` holds by reading the resolved options, and client_secret_post and PKCE S256, which the options type does not hold as values, on the wire (the token request's form fields and the authorize request's query).
- [ ] DoD4. Missing or empty authority, client id or client secret fails at startup with a message naming the missing setting. A test shows it.
- [ ] DoD5. A test signs in end to end against DM Auth's host in-process: the app challenges, the test browser signs in and grants consent at DM Auth, the callback exchanges the code, and the app's session cookie authenticates a request whose user carries DM Auth's `sub` and `name`. The access, refresh and ID tokens are saved in the session.
- [ ] DoD6. A test shows a request whose saved access token has expired refreshes it with the refresh_token grant, saves the rotated refresh token and the new access token and expiry, and reissues the session cookie. The request still authenticates.
- [ ] DoD7. A test shows that when the refresh fails (here, the refresh token was revoked at DM Auth), the request is unauthenticated and the session cookie is deleted.
- [ ] DoD8. Sign-out through the package deletes the session cookie and revokes the saved refresh token at DM Auth, authenticated with the client's id and secret. A test shows that the old refresh token then gets `invalid_grant` from DM Auth's token endpoint. A failed revocation still signs out.
- [ ] DoD9. Opt-in endpoints, mapped by one call: a login endpoint that challenges (or redirects at once when already signed in) and honours only a local return URL, falling back to `/`; and a POST logout endpoint that performs DoD8 and answers 204, or 401 when nobody is signed in. Tests cover each outcome, including a non-local return URL being replaced by `/`.
- [ ] DoD10. The package's tests run in `dotnet test src/DM-Auth.sln -c Release --no-build`, the command the `Build and Test` CI job runs, and pass on the final tree.
- [ ] DoD11. `samples/DMAuth.AspNetCore.Sample/` is an ASP.NET Core app that references the package project, registers it with one call, maps the opt-in endpoints, and serves a page showing the signed-in user's name with sign-in and sign-out controls. It is in `src/DM-Auth.sln` and builds with it. Its README says how to register its client at a local DM Auth and run it.
- [ ] DoD12. The `Build and Test` CI job packs the package on every run (pull request and main).
- [ ] DoD13. A workflow publishes the package to nuget.org only on a pushed tag `aspnetcore-v<version>`, with the API key from the repository secret `NUGET_API_KEY`. It refuses a tag whose version differs from the project's version, and it never runs on a pull request or a push to `main`. The ci-cd.yml package and deploy jobs do not run on such a tag.
- [ ] DoD14. `README.md` gains a section on installing and configuring `DMAuth.AspNetCore`: the package reference, the registration call, the opt-in endpoints, the client registration the app needs at DM Auth (redirect URI `<app origin>/signin-oidc`), and how a release is published (bump the version, push the tag).
- [ ] DoD15. Human check at Gate 3: in a browser, through the sample app against a local DM Auth stack, sign in (DM Auth's login and consent pages appear, then the sample shows the user's name), stay signed in past the access token's expiry (after more than a minute, reloading still shows the name), and sign out (the sample shows `Signed out`, and signing in again goes back to DM Auth). Setup: the user applies any pending migration to `localhost\Dev` (`.sir/lessons.md:51`); the API runs on `https://localhost:7259` with `--Jwt:AccessTokenExpiryMinutes=1`, which makes the expiry reachable in a minute (the setting's minimum is 1, `src/DMAuth.Infrastructure/DependencyInjection.cs:96`; its default is 15, `src/DMAuth.Web/appsettings.json:15`); the SPA dev server runs; a Confidential client is registered with redirect URI `http://localhost:5080/signin-oidc`; and the sample's client id and secret are set with `dotnet user-secrets`.
- [ ] DoD16. `.sir/backlog.md` gains one row for the first nuget.org publish (create the `NUGET_API_KEY` secret, push `aspnetcore-v0.1.0`) and DM Fitness adopting the package, which also fixes its unauthenticated revocation.

## Scope

The package project, its tests, the sample app, CI pack and tag-triggered publish, and the README section. The package covers the protocol: registration, refresh, revocation at sign-out, and the opt-in login and logout endpoints.

### Not in scope

- A fallback authorization policy, a current-user service, CORS, a cross-origin return-URL policy, and a `/me` endpoint: these stay the app's (D6).
- An end_session or front-channel logout: DM Auth has none (D12).
- A React or TypeScript package, or a backlog row for one (D10).
- Any change to DM Fitness (D11).
- Publishing a version to nuget.org in this session: the first tag is pushed by the user after the merge (D3).
- Any change to DM Auth's server behaviour. The tests use the server as it is at `80fedb4`. No task owns a file under `src/DMAuth.Domain`, `src/DMAuth.Application`, `src/DMAuth.Infrastructure` or `src/DMAuth.Web`, so no task commit can carry one.
- Two requests that arrive together after the access token expires both refresh with the same refresh token, and DM Auth's rotation may reject the second or end the session (not measured). DM Fitness behaves the same way today. Deferred: carried to `.sir/backlog.md` at Gate 3.

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| How does the package get version 0.1.0 when `Directory.Build.props` sets `Version` for every project? | The package project sets `<Version>0.1.0</Version>` itself. A project file is evaluated after `Directory.Build.props`, so its value wins. | 1 | `Directory.Build.props:19` (`<Version>$(DmAuthMajorMinorVersion).0-dev</Version>`) |
| What does the release tag look like? | `aspnetcore-v<version>`, for example `aspnetcore-v0.1.0`. The repository has no tags yet, so no scheme exists to follow. | 4 | `git tag` prints nothing at `80fedb4` |
| Where does publishing run? | A separate workflow triggered only by `push: tags: ['aspnetcore-v*']`. `ci-cd.yml` triggers on pull requests, pushes to `main` and `workflow_dispatch`, so a tag never starts its deploy jobs. | 1 | `.github/workflows/ci-cd.yml:19-26` |
| What is the API key secret called? | `NUGET_API_KEY`. The user creates it before pushing the first tag. | 4 | No secret is referenced for NuGet anywhere in `.github/` at `80fedb4` |
| What return URLs does the login endpoint honour? | Only a local one (a path on the app's own origin). Anything else falls back to `/`. An app that needs a cross-origin return, as DM Fitness does for its SPA, maps its own login endpoint, since return-URL policy stays the app's (D6). | 4 | `discussion.md` D6; `dm-fitness/src/DMFitness.Web/Features/Auth/AuthEndpoints.cs:76-101` at `62cb5a5` |
| What does logout do when revocation fails? | It still deletes the session cookie and answers 204, as DM Fitness does. | 1 | `dm-fitness/src/DMFitness.Web/Features/Auth/AuthEndpoints.cs:143-169` at `62cb5a5` |
| When does the session refresh, and what happens when the refresh fails? | When the saved `expires_at` is at or before now. On failure the principal is rejected and the session cookie is deleted. | 1 | `dm-fitness/src/DMFitness.Web/Common/Authentication/SessionCookieEvents.cs:49-86` at `62cb5a5` |
| How does revocation authenticate? | client_secret_post: `client_id` and `client_secret` in the form body beside `token`. DM Auth answers a confidential client without its secret with `invalid_client`. | 1 | `src/DMAuth.Web/Discovery/DiscoveryController.cs:41`; `RevokeTokenHandler.cs:51-55` at `80fedb4` |
| Which version of `Microsoft.AspNetCore.Authentication.OpenIdConnect` does the package depend on? | Exactly `10.0.3`. 10.0.15 and 10.0.16 reach `Microsoft.Bcl.Cryptography` 10.0.2 through IdentityModel 8.19.2, which restore reports as NU1903 high severity (GHSA-jhxf-6qff-p2jg). 10.0.3 depends on IdentityModel 8.0.1, has no vulnerable package in its graph, and matches `DMAuth.Web`'s JwtBearer 10.0.3. | 1 | The architect's scratch restore and `dotnet list package --include-transitive --vulnerable`, recorded in T1 criterion 4 |
| Where do the package's tests live? | In `tests/DMAuth.Tests.Integration/AspNetCore/`, reusing `IntegrationTestFactory` as the DM Auth host. A client-app host on a `TestServer` routes the package's named client to the DM Auth host, and a test browser carries cookies between the two. The architect ran this flow end to end in a scratch probe test, and it passed. | 1 | `tests/DMAuth.Tests.Integration/Common/IntegrationTestFactory.cs`; the architect's scratch `probe-e2e/ProbeTests.cs` |
| How does a test reach an expired access token? | A `TimeProvider` registered in the client-app host, which the cookie and OIDC handlers both read, frozen at the real start time and moved only by the test. The test host's token lifetime is 900 s. | 1 | `IntegrationTestFactory.cs:109`; `src/DMAuth.Infrastructure/Services/TokenService.cs:35-36`; the architect's probe (one refresh, rotated token) |
| Can two tasks build the solution at once? | No. Two concurrent `dotnet build src/DM-Auth.sln -c Release` runs on a tree that needs recompiling failed with CS2012 (the output DLL is held by another process). Every task that builds, tests or packs is in one chain, T1 → T2 → T3 → T4, and T5 runs no build. | 1 | The architect's scratch `buildC.log` and `buildD.log` |
| Does an injected defect need ordering against a peer? | No. T1 and T2 inject only into their own files, and the only task that can run beside them is T5, which reads none of those files. | 1 | `manifest.json` `owns` and `dependsOn` |
| Session cookie name and attributes? | `DMAuth.AspNetCore.Session`, HttpOnly, SameSite Lax, SecurePolicy SameAsRequest, as DM Fitness sets them. The name differs from DM Auth's `dm_auth_session`, because cookies on `localhost` are shared across ports. | 1 | `dm-fitness/.../AuthenticationServiceCollectionExtensions.cs:59-62` at `62cb5a5`; `src/DMAuth.Web/Program.cs:70` |
| Must the authority be https? | Yes. The OIDC handler requires https metadata by default, and the package rejects a non-https `Authority` at registration. | 4 | `contracts/C1-package-api.md` O3 |
| What origin does the sample run on? | `http://localhost:5080`, where DM Fitness signed in against a local DM Auth. `RedirectUriPolicy` admits http for localhost. | 1 | `discussion.md` Context (session 20261202-2051-consent-client-name); `src/DMAuth.Domain/Policies/RedirectUriPolicy.cs` |
| Where does the tag check live? | In `.github/scripts/check-package-tag.mjs`, beside `compute-version.mjs`, so it can be tested locally with plain arguments. | 1 | `.github/scripts/compute-version.mjs` |

## Contracts

- [`contracts/C1-package-api.md`](contracts/C1-package-api.md): the public API, `DmAuthOptions`, `DmAuthDefaults`, `AddDmAuth`, `IDmAuthSignOut` and `MapDmAuthEndpoints`.
- [`contracts/C2-client-app-test-harness.md`](contracts/C2-client-app-test-harness.md): the test harness T1 builds and T2 uses.
- [`contracts/C3-package-release.md`](contracts/C3-package-release.md): the version source, the release tag and the publish workflow.

## Open questions

None. The package's license metadata was settled at Gate 2 (E2): the package declares none, matching a repository with no LICENSE file.
