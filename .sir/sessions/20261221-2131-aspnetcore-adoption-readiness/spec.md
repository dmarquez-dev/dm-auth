# AspNetCore adoption readiness

Release DMAuth.AspNetCore 0.3.0 with everything DM Fitness's hand-written DM Auth sign-in does that DM
Fitness cannot configure on the package today, so DM Fitness can adopt it.

## Context

- DM Auth at `ec9216a` (main). DM Fitness (`../dm-fitness`) at `e94d894` is the only app that signs in
  through DM Auth; its backlog row 27 lists what the package lacks and row 28 asks that an unreachable DM
  Auth during a refresh keep the session.
- The package at 0.2.0 (`src/DMAuth.AspNetCore/DMAuth.AspNetCore.csproj:16`):
  - refreshes per request with the request's own `RequestAborted` (`Internal/DmAuthCookieEvents.cs:62-66`),
    so two concurrent requests redeem one refresh token and DM Auth's reuse detection revokes the family;
  - leaves a session whose `expires_at` is absent or unreadable unrefreshed (`:44-52`) and drops
    `expires_at` when the refresh response has no `expires_in` (`:115-126`);
  - ends the session on every failed refresh, whether DM Auth refused the grant or could not be reached:
    `DmAuthTokenClient` returns null for discovery failure, `HttpRequestException`, a timeout, any non-2xx
    status and a malformed body alike (`Internal/DmAuthTokenClient.cs:163-174, :200-209, :212-221,
    :240-261`);
  - fixes the cookie name (`DmAuthServiceCollectionExtensions.cs:78`), uses `SameAsRequest` for its three
    cookies (`:118-123`), sets no OpenID Connect events (`:82-105`), always challenges with OpenID Connect
    (`:74`), and binds its cookie events through `EventsType` to an internal sealed class (`:80`), so an
    app cannot change the 401/403 answers;
  - carries no license; the root has no `LICENSE`.
- DM Fitness's `SharedTokenRefresher`, `SessionCookieEvents` and `SignInEvents`
  (`src/DMFitness.Web/Common/Authentication/` at `e94d894`) are the behavioural reference.

## Definition of done

Shared refresh (work item 1):
1. Two concurrent requests carrying one expired session make exactly one `refresh_token` grant and both answer 200.
2. A request carrying the pre-refresh cookie 29 seconds after the refresh answers 200 with no second grant.
3. The same request at 30 seconds makes a new grant.
4. A waiting request that is aborted does not end the shared refresh: the other request answers 200, one grant.
5. An unavailable shared refresh reaches every waiting request: all answer 503, one grant.
6. A refused refresh is not held: a later request with the pre-refresh cookie makes its own grant.
7. No log entry carries the refresh token or the client secret.
8. The shared refresh is keyed by the uppercase hex SHA-256 of the token, and a held entry keeps no token (read in code).

`expires_at` (work item 2):
9. A session with no `expires_at` refreshes and stays authenticated.
10. A session with an unparsable `expires_at` refreshes and stays authenticated.
11. A refresh answered without `expires_in` saves `expires_at` exactly 5 minutes ahead.

Refused against unavailable (E1):
12. DM Auth unreachable, default options: 503 ProblemDetails, no redirect, cookie kept.
13. DM Auth unreachable, API mode: 503 ProblemDetails, cookie kept.
14. Backchannel timeout: 503, cookie kept.
15. Any other status (500): 503, cookie kept.
16. A malformed 200 body (non-JSON, or no `access_token`): 503, cookie kept.
17. After an unavailable refresh, the next request refreshes again and answers 200.
18. A grant refused with 401 ends the session.
19. A grant refused with 400 still ends the session (existing tests kept).
20. A grant refused in API mode answers 401 ProblemDetails and deletes the cookie.
21. An anonymous endpoint during an unavailable refresh runs unauthenticated and the cookie is kept.

API mode (work item 3):
22. API mode, not signed in: a protected endpoint answers 401 ProblemDetails, no redirect.
23. API mode, forbidden: 403 ProblemDetails, no redirect.
24. API mode: `/auth/login` still signs in through DM Auth.
25. API mode is off by default (existing tests kept).

Settings DM Fitness keeps (work item 4):
26. `SessionCookieName` renames the session cookie.
27. A null or empty `SessionCookieName` keeps `DMAuth.AspNetCore.Session`.
28. An invalid `SessionCookieName` fails startup naming the setting.
29. `RequireSecureCookies`: the correlation and nonce cookies are Secure over http.
30. `RequireSecureCookies`: the session cookie's policy is `Always`.
31. A denied sign-in redirects to a configured absolute URI.
32. A failed sign-in (unreadable state) redirects to a configured local path.
33. Without the setting a failed sign-in is not redirected.
34. An invalid `SignInFailureRedirectUri` fails startup naming the setting.

Quality:
35. `dotnet build src/DM-Auth.sln -c Release`: 0 warnings, 0 errors.
36. `dotnet test src/DM-Auth.sln -c Release --no-build` exits 0, and every existing package test is kept.
37. The package's comments and XML docs describe 0.3.0, with no 0.2.0 behaviour claim left.
38. Package code and tests follow the project conventions (lambda names, no environment branch, no blocking wait, no sleeping, FluentAssertions, test layout, no session path).
39. The public surface changes only as C1 says (four `DmAuthOptions` properties).

Release (E2, version):
40. The root `LICENSE` holds the MIT text.
41. It carries the copyright line `Copyright (c) 2026 <holder>`.
42. The package project sets `<PackageLicenseExpression>MIT</PackageLicenseExpression>` and its comment no longer says the package declares no license.
43. The packed `.nuspec` holds `<license type="expression">MIT</license>`.
44. The package version is 0.3.0.
45. 0.3.0 is not yet on nuget.org when the release task runs.

Documentation:
46. The root README package section documents `SessionCookieName`.
47. It documents `RequireSecureCookies`.
48. It documents `SignInFailureRedirectUri`.
49. It documents `ApiMode`.
50. It documents the shared refresh.
51. It documents the `expires_at` rules.
52. It documents refused against unavailable.
53. The package README no longer says every failed refresh deletes the cookie.
54. The package README's settings table lists the four new settings with their defaults.
55. The package README states the refused and unavailable outcomes.
56. The package README states the shared refresh and the `expires_at` rules.

Gate 3:
57. Human check: the sample (`samples/DMAuth.AspNetCore.Sample`) stays signed in after its access token expires, against a local DM Auth started with `Jwt:AccessTokenExpiryMinutes=1`.
58. In `.sir/backlog.md`, the concurrent-refresh row (`[correctness risk] Add an integration test that sends two requests together`, from `20261218-0016-dotnet-client-package`) and the license row (`[release] Give the DMAuth.AspNetCore package a license`, from `20261218-2331-aspnetcore-auto-publish`) are removed, and the DM Fitness adoption row (`[release] Move DM Fitness's hand-written DM Auth client onto the DMAuth.AspNetCore package`) names 0.3.0 and the settings DM Fitness now sets.

Sign-out during an outage (Gate 2 D2):
59. A sign-out while the refresh is unavailable deletes the session cookie, attempts revocation, and `POST /auth/logout` answers 204.

## Scope

T1 changes the package source and its integration tests; T2 adds `LICENSE` and changes the package
project; T3 changes the root README's package section and the package README. Contract C1 is the boundary.

### Not in scope

- Any change to DM Fitness; its rows 27 and 28 stay open for its adoption session.
- Server-side DM Auth backlog rows 117 (`RemoteIpAddress`) and 129 (concurrent signing through one `RSA`).
- Absolute return URLs on `/auth/login`: DM Fitness keeps its own `/api/auth` endpoints over `IDmAuthSignOut`.
- Sharing one refresh across several instances of an app: the shared refresh lives in one process's memory, which the README states (T3 criterion 5).
- Making the 30-second window, the 5-minute fallback or the ProblemDetails titles configurable: C1 fixes them and T1's criteria pin them.
- Any change to the sample app: no task owns `samples/`, and the human check runs it unchanged.
- The post-merge publish of 0.3.0: the `Publish DMAuth.AspNetCore` workflow runs after the merge, outside this session; T2 criterion 8 checks 0.3.0 is not yet on nuget.org.

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| What does an unavailable refresh answer? | 503 ProblemDetails titled `The session could not be refreshed.`, with or without API mode, on any challenge in that request; an anonymous endpoint runs unauthenticated; the cookie is untouched and the next request refreshes again | 1 repo | `../dm-fitness/.sir/backlog.md:28` at `e94d894` proposes 503 ProblemDetails; E1's answer leaves the status to the spec |
| How does the cookie handler fail only that request without signing out? | T1's choice within C1 O8 ("Not in this contract"). The architect's candidate: reject the principal without `SignOutAsync`, mark the request, and route a marked request's challenge to a 503 (for example through the OpenID Connect options' `ForwardDefaultSelector`), keeping OpenID Connect as the default challenge scheme | 3 external, 4 judgment | Microsoft Learn, `AuthenticationSchemeOptions.ForwardDefaultSelector`; `DmAuthServiceCollectionExtensionsTests.cs:51-64` pins the default challenge scheme |
| How is a refused grant told from an outage? | Refused: the token endpoint answered 400 or 401, or the session has no refresh token. Unavailable: everything else (discovery failure, `HttpRequestException`, timeout, any other status including 429 and 5xx, a malformed body) | 1 repo, 3 external | `src/DMAuth.Web/Auth/AuthController.cs:531-532` (400 grant failure, 401 client failure); `:326` rate limiting (429 transient); RFC 6749 §5.2 |
| Cookie name: option or hook? | `DmAuthOptions.SessionCookieName`; null or `""` keeps the default; otherwise an RFC 6265 token | 1 repo | `DMAuth.AspNetCore.csproj:18` promises one registration call |
| Secure cookies outside Development? | `RequireSecureCookies` (default false) applies `Always` to the session, correlation and nonce cookies; the app sets it from its own environment check and the package reads no environment | 1 repo | composed backend discipline `disciplines/backend.md:42` ("Behavior differing by environment is a declared configuration value"); DM Fitness `AuthenticationServiceCollectionExtensions.cs:51-53` |
| Sign-in failure redirect? | `SignInFailureRedirectUri`: an absolute http/https URI or a local path, validated at startup, attached as `OpenIdConnectOptions.Events.OnRemoteFailure` only, so apps can still add events | 1 repo | DM Fitness `SignInEvents.cs:37-41` redirects to an absolute origin; `DmAuthServiceCollectionExtensions.cs:82-105` sets no events |
| Can apps override the cookie's redirect events? | No; `EventsType` stays the internal sealed `DmAuthCookieEvents`, and `ApiMode` is the supported route | 3 external | Microsoft Learn, `AuthenticationSchemeOptions.EventsType`; `DmAuthServiceCollectionExtensions.cs:80` |
| Shared-refresh key, window, failures? | Key: uppercase hex SHA-256 of the token's UTF-8 bytes. A refreshed outcome is reused 30 s from completion on the registered `TimeProvider`; the DM Auth call runs on a token no request can cancel, bounded by the 10 s client timeout; refused and unavailable outcomes reach only requests already waiting; an unexpected exception is logged at Error, rethrown to waiters and not held | 1 repo | DM Fitness `SharedTokenRefresher.cs:30, :56, :95-122` at `e94d894`; work item 1 |
| API mode? | `ApiMode` (default false): the default challenge scheme becomes `Cookies`; 401 `Sign-in is required.`, 403 `Access is denied.`; `/auth/login` still challenges OpenID Connect explicitly | 1 repo | DM Fitness `SessionCookieEvents.cs:138-154`; `Endpoints/DmAuthLoginEndpoint.cs:42-47` (challenges `OpenIdConnectDefaults.AuthenticationScheme` explicitly) |
| `expires_at` rules? | Missing or unparsable counts as expired; with no refresh token that is refused and ends the session; no `expires_in` stores now + 5 minutes | 1 repo | work item 2; DM Fitness `SessionCookieEvents.cs:51-61` |
| New public types? | None: only four `DmAuthOptions` properties; internal types avoid the word Result | 1 repo | `.sir/disciplines/dotnet.md:54` ("never declare another result type") |
| Does `""` mean unset? | Yes, for `SessionCookieName` and `SignInFailureRedirectUri` | 1 repo | composed backend discipline `disciplines/backend.md:287` |
| Which READMEs change? | Both: the root package section and the packed package README | 1 repo | `DMAuth.AspNetCore.csproj:22, :37` pack `src/DMAuth.AspNetCore/README.md`; its `:45` states the 0.2.0 failure behaviour |
| Can two builds run at once in the worktree? | No: they share every project's `obj/` and `bin/`. T1 and T2 build; T3 builds nothing; T2 runs after T1 and T3 | 4 judgment | the solution's shared output directories |
| Which tasks inject defects? | T1 only, into its own `src/DMAuth.AspNetCore/**/*.cs`; its parallel peer T3 reads none of those files, so nothing is ordered for it | 1 repo | `manifest.json` criteria |

## Contracts

- [C1: DMAuth.AspNetCore 0.3.0 settings and session refresh](contracts/C1-package-settings-and-refresh.md)

## Open questions

None. Gate 2 decided: D1 copyright holder `dmarquez-dev`; D2 sign-out during an outage included (C1 O10, T1 c49, T3 c14, DoD 59); D3 DoD 57 is a Gate 3 human check with the stack prepared first; D4 DoD 58 is the orchestrator's at Gate 3.
