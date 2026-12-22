# Dev server sign-in

One sign-in from a relying party returns to it when DM Auth's client runs behind the Vite proxy (Part A), and `GET /auth/login` in DMAuth.AspNetCore can return to a front end on another origin through a new `AllowedReturnOrigins` option, released as 0.4.0 (Part B).

## Context

All citations are at 5ca6e04, the base.

- **Part A.** `AuthController.cs:115` sends the login page an absolute return URL on the API's origin. `LoginPage.tsx:42` resumes it only when that origin is the client's API base (`client.ts:19`). Behind the Vite proxy, with `VITE_API_BASE_URL` unset, the two differ, so the first sign-in ends on DM Auth's `/dashboard`.
- **Part B.** The package's login endpoint keeps only a local return URL (`DmAuthLoginEndpoint.cs:35`), so an app whose front end is on another origin has to write its own login endpoint. DM Fitness does.
- nuget.org has 0.1.0, 0.2.0 and 0.3.0 of the package.

## Definition of done

Part A:

1. An unauthenticated `GET /connect/authorize` redirects to the login page with `returnUrl=%2Fconnect%2Fauthorize%3F...`, with and without `Client:BaseUrl`.
2. The login page resumes `/connect/authorize?...` on the API base, with `VITE_API_BASE_URL` unset and set.
3. The login page still resumes the absolute form on the API's own origin.
4. `/connect/authorizex`, `//evil/connect/authorize` and `https://evil/connect/authorize` each end on `/dashboard`, and `window.location.assign` is never called.
5. A return URL holding a control character ends on `/dashboard`.
6. A LoginPage test pins that `/\example.org` ends on `/dashboard` (the row at `.sir/backlog.md:108`).

Part B:

7. `DmAuthOptions.AllowedReturnOrigins` exists, is empty by default and binds from configuration.
8. A return URL on a listed origin is honoured, for a signed-in user and after the sign-in callback. Local return URLs still work.
9. With `http://localhost:5173` listed, another port, another scheme, `http://localhost:5173@evil`, `http://localhost:5173.evil.com` and `//localhost:5173` each go to `/`.
10. An absolute return URL holding userinfo, a backslash, whitespace or a control character goes to `/`, even on a listed origin.
11. An entry that is not a bare `http` or `https` origin fails startup, a trailing slash and an empty entry included. The message names the setting and not the value.
12. With an empty list, the existing endpoint tests pass unchanged.
13. The package's XML docs describe the new behaviour.
14. The package version is 0.4.0.
15. Both READMEs have the option's table row and updated login endpoint text.
16. Both READMEs have a front-end example that binds the option from configuration, with `http://localhost:5173` for Vite and `http://localhost:4200` for Angular.
17. Both READMEs carry the CORS note for `POST /auth/logout` and say which separate origins work.

Checks and follow-ups:

18. The .NET solution builds with 0 warnings and its whole test suite passes.
19. The client's tests and build pass, and lint reports 0 errors.
20. Human check: signed out of DM Auth, one sign-in from the sample app at `http://localhost:5080` ends back on the sample's page, showing the user's name and a **Sign out** button. DM Auth's dashboard never appears.
21. The DM Fitness row at `.sir/backlog.md:132` mentions the new option.
22. The lesson at `.sir/lessons.md:11` no longer says a local sign-in check needs `VITE_API_BASE_URL` set.

Added at Gate 2 (D2):

23. A local return URL holding a non-ASCII character, such as `/café`, is redirected to in its percent-encoded form instead of answering 500.

## Scope

The authorize redirect in the API, the client's login page, the DMAuth.AspNetCore login endpoint and its options, both READMEs, and the tests of each.

### Not in scope

- An `http` authority, and any change to cookies, refresh or sign-out.
- A CORS policy registered by the package.
- Moving DM Fitness onto the package's login endpoint.
- An authorize request whose path is written in another letter case, such as `/Connect/Authorize`. DM Auth's discovery document gives the lowercase path. Such a request does not resume today either.

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| Where does `/connect/authorizex` go? | To `/dashboard`. The login page never hands a path under `/connect/` to the router, which has no such route. This meets the brief's check as written. | 1 | `src/DMAuth.Client/src/App.tsx` (no `/connect` route), `src/DMAuth.Client/vite.config.ts:15` |
| What does the client navigate to when it resumes? | The API base joined with the path and query, through the existing `apiUrl` helper. | 1 | `src/DMAuth.Client/src/api/client.ts:11` |
| How are origins compared? | By scheme, host and port after URI parsing, so letter case and an explicit default port do not matter. | 4 | Judgment; the raw-prefix alternative accepts `http://localhost:5173.evil.com` |
| What type is the option? | `IList<string>`, empty by default. An array, an absent key and an empty-string entry all bind as intended. | 1 | Measured by the architect in a scratch project |
| What does a null list mean? | The same as an empty one. A null entry fails like an empty entry. | 1 | `README.md:371` (null or empty counts as unset) |
| What does an empty userinfo mean, as in `http://@localhost:5173/`? | It counts as no userinfo. The browser still lands on the listed origin. | 4 | Judgment; behaviour measured by the architect |
| What is sent for an accepted URL with non-ASCII characters, local or absolute? | The percent-encoded path and query, and the punycode host of an absolute one, because Kestrel answers 500 for a non-ASCII `Location`. | 1 | Measured on Kestrel, by the architect and again by the orchestrator |
| How do the origins reach the static login endpoint? | Through an internal singleton that the handler takes with `[FromServices]`. No other public API changes. | 1 | `src/DMAuth.AspNetCore/DmAuthServiceCollectionExtensions.cs`; measured in a scratch app |
| Can the .NET tasks build at the same time? | No. They share one build tree and one integration test project, so T2, T3 and T4 run in order. T1 uses only npm and runs beside them. | 1 | `src/DM-Auth.sln` |
| Does an injected defect reach another running task? | No. T1 injects only in client files and T3 only in package files, and nothing that reads either runs beside it. | 1 | `manifest.json` ownership and `dependsOn` |

## Contracts

- [C1: the return URL on the authorize login redirect](contracts/C1-authorize-return-url.md), implemented by T2 and consumed by T1.

Part B needs no contract: T4 runs after T3 and reads its source.

## Open questions

None. Gate 2 decided to install the client packages in the worktree with `npm ci --legacy-peer-deps` when implementation starts (D1), and to fix the non-ASCII local return URL in T3 (D2).
