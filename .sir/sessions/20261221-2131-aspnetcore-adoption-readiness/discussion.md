# AspNetCore adoption readiness

Release DMAuth.AspNetCore 0.3.0 that does everything DM Fitness's hand-written DM Auth sign-in does
that DM Fitness cannot configure itself. DM Fitness can then delete `DmAuthTokenClient`,
`SessionCookieEvents` and `SharedTokenRefresher` and adopt the package.

## Context

- Request: "We are improving external DM Auth integration (especially with NuGet packages). Let's use a
  recent DM Fitness session, which flagged a potential need to revise the NuGet package before adopting
  the .NET integration. Check the backlog + any scan of current DM Auth usage to gauge what could be
  enhanced before DM Fitness commits to using the NuGet package."
- DM Auth is read at `ec9216a` (main, after preflight). DM Fitness (`../dm-fitness`) is read at `e94d894`.
- The DM Fitness session is `20261221-1928-session-refresh-reliability`. Its E1 chose to fix the refresh
  in DM Fitness first, then rewrote DM Fitness backlog row 27 (`.sir/backlog.md:27` at `e94d894`) to list
  what the package lacks. The package cannot replace DM Fitness's code until it has two refresh fixes:
  - one shared refresh for concurrent requests carrying the same refresh token, with its result reused
    for 30 seconds;
  - a refresh for a session whose `expires_at` is missing or unparsable, storing a 5-minute `expires_at`
    when the response has no `expires_in`.

  The row also lists what DM Fitness keeps after adoption: the default-deny fallback policy, 401 and 403
  ProblemDetails instead of a redirect, `ICurrentUser`, the cookie name `DMFitness.Session`, cookies that
  are always Secure outside Development, its own `/api/auth` endpoints (because the package's login
  accepts only local return URLs), and the failed-sign-in redirect in `SignInEvents.RemoteFailure`.
  DM Fitness row 28 (`.sir/backlog.md:28`) asks that an unreachable DM Auth during a refresh keep the
  session.
- Usage scan: DM Fitness is the only app that signs in through DM Auth. A Grep of the sibling
  repositories for `DMAuth\.AspNetCore|dm-auth|DmAuth`, excluding `dm-auth` and `dm-fitness`, matched
  13 files. Nine are dir-ect plugin docs, three are in the portfolio site `dmarquez-dev.github.io`, and
  one is `orcastrate/docs/first-run.md`. None is an app referencing the package.
- The package at `ec9216a`, measured in this session:
  - `src/DMAuth.AspNetCore/Internal/DmAuthCookieEvents.cs:44-52` returns early, without refreshing, when
    `expires_at` is absent or unreadable.
  - `:62-66` refreshes per request with the request's own `RequestAborted`. Two concurrent requests
    therefore redeem the same refresh token, and DM Auth's reuse detection revokes the family.
  - `:115-126` drops `expires_at` when the refresh response has no `expires_in`.
  - `src/DMAuth.AspNetCore/DmAuthServiceCollectionExtensions.cs:74` makes OpenID Connect the default
    challenge scheme.
  - `:78` fixes the cookie name to `DMAuth.AspNetCore.Session`.
  - `:80` sets the cookie `EventsType` to the internal sealed `DmAuthCookieEvents`, so an app cannot
    override `RedirectToLogin` or `RedirectToAccessDenied` without losing the refresh.
  - `:82-105` sets no OpenID Connect events.
  - `:118-123` uses `CookieSecurePolicy.SameAsRequest` for the session, correlation and nonce cookies.
  - `src/DMAuth.AspNetCore/Internal/DmAuthTokenClient.cs:200-209` returns null for an
    `HttpRequestException` or a timeout, the same result as a refused grant, so an outage ends the
    session.
  - `src/DMAuth.AspNetCore/DMAuth.AspNetCore.csproj:16` is `<Version>0.2.0</Version>`.
  - The package has no `DmAuthOptions` beyond `Authority`, `ClientId` and `ClientSecret`
    (`DmAuthOptions.cs`).
- DM Fitness's reference implementation (`src/DMFitness.Web/Common/Authentication/` at `e94d894`):
  - `SharedTokenRefresher.cs` keys the shared refresh by the SHA-256 of the refresh token, holds the
    result only, never the token, for `SharingTime` (30 s, `:30`), runs the refresh with
    `CancellationToken.None` so an aborted request does not end it for others, and shares a refused or
    thrown refresh only with requests already waiting.
  - `SessionCookieEvents.cs` gives the 401 and 403 ProblemDetails answers (`:138-154`).
  - `SignInEvents.cs` gives the `RemoteFailure` redirect.
  - `AuthenticationServiceCollectionExtensions.cs:51-53` sets `CookieSecurePolicy.Always` outside
    Development.
  - Its integration tests in `tests/DMFitness.Tests.Integration/Auth/` (`RefreshTests.cs`,
    `SharedTokenRefresherTests.cs`, `CallbackTests.cs`, `SecureCookieTests.cs` and others) are a
    reference for the behaviour, not files to copy.
- Related DM Auth backlog rows (`.sir/backlog.md` at `ec9216a`):
  - `:132` is the DM Fitness adoption row and names 0.2.0.
  - `:133` asks for a concurrent-refresh test and a serialised refresh in `DmAuthCookieEvents`.
  - `:135` asks for a license and a version bump.
  - `:117` (`RemoteIpAddress` before external clients integrate) and `:129` (concurrent signing through
    one `RSA`) are server-side and out of scope.
- Package tests live in `tests/DMAuth.Tests.Integration/AspNetCore/` (`DmAuthServiceCollectionExtensionsTests.cs`,
  `DmAuthSessionRefreshTests.cs`, `DmAuthSignInTests.cs`, `DmAuthSignOutTests.cs`,
  `Endpoints/DmAuthEndpointRouteBuilderExtensionsTests.cs`). A sample app is at `samples/DMAuth.AspNetCore.Sample`.
- Closeout: PR mode, `gh` ready, no `CLAUDE.md` or auto-memory override.

## Decisions

- Track: Standard. Branch: `feat/aspnetcore-adoption-readiness`. Confirmed at Gate 1.
- Work item 1, shared refresh: concurrent requests that carry one refresh token share a single refresh at
  DM Auth. A request that arrives within 30 seconds after the refresh, still carrying the old cookie,
  reuses the result instead of redeeming the spent token. The refresh belongs to no request, so an aborted
  request does not end it for the others. The refresh is held in process memory, keyed so that no refresh
  token is kept in memory beyond the refresh itself or written to a log. This closes DM Auth backlog row 133.
- Work item 2, `expires_at`: a session whose `expires_at` is missing or unparsable counts as expired and
  refreshes. A refresh whose response has no `expires_in` stores an `expires_at` 5 minutes ahead.
- Work item 3, API mode: an opt-in setting makes an unauthenticated request to a protected endpoint answer
  401 ProblemDetails and a forbidden one answer 403 ProblemDetails, never a redirect. It is off by
  default, so existing apps keep today's OpenID Connect challenge.
- Work item 4, settings DM Fitness keeps: the session cookie name, Secure cookies outside Development, and
  a redirect target for a denied or failed sign-in (`RemoteFailure`). The spec decides whether each one is
  a `DmAuthOptions` property or a documented hook, with a test either way. The defaults keep today's
  behaviour.
- **E1, asked at Gate 1 (reason: ambiguous).** DM Fitness row 28 asks that an unreachable DM Auth during a
  refresh keep the session and fail only that request, but the package ends the session in that case
  (`DmAuthTokenClient.cs:200-209`). Should this release include that? Options, in rank order:
  1. Include it (recommended): otherwise DM Fitness builds it in code the adoption deletes, and the shared
     refresher is where the two outcomes split. Evidence: repo, `../dm-fitness/.sir/backlog.md`,
     `src/DMAuth.AspNetCore/Internal/DmAuthTokenClient.cs`.
  2. Defer to a backlog row: a smaller release, but DM Fitness adopts with a session that ends during an
     outage. Evidence: judgment.

  Answer: include it. A refresh that fails because DM Auth is unreachable, slow or returns a malformed
  response is a separate outcome from a refused grant. It keeps the session cookie and fails only that
  request, and the next request refreshes again. The spec sets the status: row 28 proposes 503
  ProblemDetails, and the package must also choose an answer outside API mode. A refused grant still ends
  the session, as today.
- **E2, asked at Gate 1 (reason: expensive-to-reverse).** Which license should the package carry (backlog
  row 135)? Options, in rank order:
  1. MIT (recommended): permissive, and the common choice for an OIDC client library. Evidence: repo,
     `.sir/backlog.md`.
  2. Apache-2.0: adds an explicit patent grant. Evidence: judgment.
  3. No license in this release: row 135 stays open. Evidence: judgment.

  Answer: MIT. Add a `LICENSE` file at the repository root and
  `<PackageLicenseExpression>MIT</PackageLicenseExpression>` in `DMAuth.AspNetCore.csproj`. Check it as
  row 135 does: `dotnet pack` produces a `.nuspec` holding `<license type="expression">`.
- Version: 0.3.0 in `DMAuth.AspNetCore.csproj`, so the merge publishes it through the
  `Publish DMAuth.AspNetCore` workflow.
- Tests: one or more integration tests per work item and per E1 outcome in
  `tests/DMAuth.Tests.Integration/AspNetCore/`, over the existing DM Auth stubs there. Include a concurrent
  test: two requests with an expired token make one `refresh_token` call and both answer 200. The README
  package section documents every new setting and behaviour.
- Out of scope: any change to DM Fitness. Server-side rows 117 and 129. Absolute return URLs on
  `/auth/login`, because DM Fitness keeps its `/api/auth` endpoints over `IDmAuthSignOut`, as its row 27
  plans.
- At Gate 3: close DM Auth rows 133 and 135, and reword row 132 to name 0.3.0 and the settings DM Fitness
  now sets. DM Fitness rows 27 and 28 stay open for its adoption session.
- Human check, 1: the sample (`samples/DMAuth.AspNetCore.Sample`) stays signed in after its access token
  expires, against a local DM Auth started with `Jwt:AccessTokenExpiryMinutes=1`. It needs the API on
  `--launch-profile https` (lesson at `.sir/lessons.md:63`), pending migrations applied with the user's
  say-so (`:51`), and the sample's client registered.
- Dispatch: sir-architect, engineers and reviewers on opus, sir-git on haiku.
