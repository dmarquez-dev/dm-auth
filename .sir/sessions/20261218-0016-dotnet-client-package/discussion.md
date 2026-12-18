# dotnet-client-package

Ship `DMAuth.AspNetCore`, a NuGet package that gives a confidential ASP.NET Core app (DM Fitness
first) DM Auth sign-in, token refresh and sign-out from one registration call. This repository's
tests run the package against the real DM Auth host in-process.

## Context

- The user is preparing DM Auth for external integration, and DM Fitness is the reference
  integrator. The user asked whether a .NET package, a React or other TypeScript package, or
  neither should come first. They lean towards a confidential client with server-side requests,
  which keeps login and redirect logic out of the browser, and want a NuGet package with a
  "just reference it" developer experience.
- Checked at dm-auth `80fedb4` and dm-fitness `62cb5a5`: DM Fitness is already a confidential
  client and keeps the session on the server. In
  `dm-fitness/src/DMFitness.Web/Common/Authentication/AuthenticationServiceCollectionExtensions.cs:55-74`,
  cookie authentication is the default scheme, and the OpenID Connect handler saves the tokens
  into the encrypted, HttpOnly `DMFitness.Session` cookie at the callback. The user's belief that
  DM Fitness stores the login cookie from the server at redirect time is correct.
- DM Fitness's settings are code flow, PKCE S256, `ResponseMode = Query`, client_secret_post (the
  handler's default), `SaveTokens = true`, `MapInboundClaims = false`,
  `GetClaimsFromUserInfoEndpoint = false`, name claim `name`, and scopes `openid profile email
  offline_access`. Its correlation and nonce cookies are Lax, HttpOnly and SameAsRequest. The
  backchannel is a named `HttpClient` with a 10 s timeout. Session 20261202-2051-consent-client-name
  records a successful sign-in with these settings against a local DM Auth, with callback
  `http://localhost:5080/signin-oidc`.
- DM Fitness hand-writes its DM Auth client: 946 lines across `src/DMFitness.Web/Common/Authentication/*.cs`
  and `Features/Auth/AuthEndpoints.cs` (`wc -l`, at 62cb5a5). That covers refresh on expiry
  (`SessionCookieEvents.cs`) and revocation at sign-out (`DmAuthTokenClient.cs`).
- **The drift a shared package prevents is already live.** `DmAuthTokenClient.RevokeAsync` posts
  only `token` (`DmAuthTokenClient.cs:136-139`, dm-fitness 62cb5a5), with no `client_id` and no
  `client_secret`. DM Auth's `RevokeTokenHandler` answers a missing client, an inactive client,
  or a confidential client without its secret with `invalid_client` before it looks the token up
  (`src/DMAuth.Application/Features/Auth/RevokeToken/RevokeTokenHandler.cs:51-55`, at 80fedb4).
  So every DM Fitness sign-out leaves its refresh token live and logs only a warning.
- DM Auth has no end_session endpoint: `end_session|EndSession` matches nothing under `src/`
  (Grep, at 80fedb4). Its discovery document publishes `revocation_endpoint`,
  `token_endpoint_auth_methods_supported` and `revocation_endpoint_auth_methods_supported`
  (`src/DMAuth.Web/Discovery/Documents/DiscoveryDocument.cs:44`, `:80` and `:86`).
- Both repositories target `net10.0` (`Directory.Build.props:3` here,
  `dm-fitness/Directory.Build.props:4`). The solution is `src/DM-Auth.sln`, and CI is
  `.github/workflows/ci-cd.yml`. There is no `Directory.Packages.props`.
- Backlog census at 80fedb4 (`grep -cE '^[0-9]{4}-[0-9]{2}-[0-9]{2} ' .sir/backlog.md` gives 129):
  70 convention drift, 35 hygiene, 16 correctness/security risk, 4 human check, 1 feature,
  1 test gap, and 2 untagged (lines 3 and 4). No backlog row covers a client package. No row
  blocks a confidential client's sign-in. The nearest are line 117 (measure `RemoteIpAddress` on
  vm-shared before external clients integrate) and line 124 (e-mail verification, since
  `email_verified` is false for every user), and neither changes the protocol the package speaks.
- PR mode · gh ready. `preflight` found no CLAUDE.md or auto-memory overrides of the closeout.

## Decisions

- D1. Track: Standard (Gate 1, user confirmed).
- D2. This session's work item is the .NET package. It is not deferred to the backlog (Gate 1).
- D3. E1, the publication feed (escalation raised and answered at Gate 1, reason
  `expensive-to-reverse`, because a nuget.org version can be unlisted but never deleted). The
  answer is **nuget.org**. A tag-triggered CI job publishes with an API key held as a repository
  secret, and the user pushes the first tag after the merge. Options as presented, ranked:
  1. nuget.org, tag-triggered CI job with an API key secret, first tag pushed by the user after
     the merge. The only feed a consumer restores from with no nuget.config and no token.
     (Chosen.)
  2. GitHub Packages, from the same CI job with GITHUB_TOKEN. Every consumer would need a
     nuget.config feed and a PAT with read:packages, even for a public repository.
  3. Pack only: CI uploads the .nupkg as a run artifact and publishing is decided later.
- D4. Package id and root namespace `DMAuth.AspNetCore`, project `src/DMAuth.AspNetCore/`,
  `net10.0`, in this repository, so its tests run against the server it speaks to (Gate 1
  default, accepted).
- D5. The package has its own SemVer, starting at 0.1.0 and set in the project file. It does not
  reuse the server's `1.0.N` version from `.github/scripts/compute-version.mjs` (Gate 1 default,
  accepted).
- D6. The package covers the protocol, not the app. It provides a single registration call that
  wires cookie and OpenID Connect against DM Auth with the settings in Context, refresh of the
  access token on expiry, and revocation of the refresh token at sign-out, authenticated with the
  client's credentials. It also offers opt-in login and logout endpoints. It sets no fallback
  authorization policy, current-user service, CORS or return-URL policy, and `/me` stays the
  app's (Gate 1 default, accepted).
- D7. Tests drive the package against DM Auth's own host in-process: sign-in, code exchange,
  refresh and revocation. A server change that breaks the package then fails this repository's
  CI (Gate 1 work item 4).
- D8. A minimal sample app under `samples/` references the project. It hosts the human check and
  is the README's example (Gate 1 default, accepted).
- D9. CI packs the package on every run. Publishing to nuget.org runs only on a tag, per D3. The
  README gains an install and configure section (Gate 1 work item 5).
- D10. No React or TypeScript package, and no backlog row for one until a public client exists
  (Gate 1 default, accepted).
- D11. DM Fitness is not modified in this session. Adopting the package there, which also fixes
  its unauthenticated revocation, is a dm-fitness session after the first publish (Gate 1
  default, accepted).
- D12. Sign-out ends the app's session and revokes the refresh token only. With no end_session
  endpoint on DM Auth, the user's DM Auth session survives sign-out (Gate 1 default, accepted).
- D13. Human checks. One is expected at Gate 3: a browser sign-in, refresh and sign-out through
  the sample app against a local DM Auth stack. That needs `localhost\Dev` migrated with the
  user's say-so (`.sir/lessons.md:51`), the API on `https://localhost:7259` and the SPA dev server.
  The first nuget.org publish follows the merge, so it becomes a backlog row rather than a Gate 3
  check (`.sir/lessons.md:34`).
- D14. Dispatch models: architect, implementers and reviewer on opus, and sir-git on haiku
  (`.sir/config.json` tiers).
