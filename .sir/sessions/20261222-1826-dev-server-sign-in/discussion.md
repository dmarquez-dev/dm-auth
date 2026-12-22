# Dev server sign-in

One sign-in from a relying party returns to it when DM Auth's client runs behind the Vite proxy (Part A), and an app whose front end runs on another origin can use the DMAuth.AspNetCore package's `GET /auth/login` through a new `AllowedReturnOrigins` option, released as 0.4.0 (Part B).

## Context

All citations are at 5ca6e04, the base.

The request is a brief written from DM Fitness's use of DMAuth.AspNetCore 0.3.0. DM Fitness ran the DM Auth API on `https://localhost:7259`, DM Auth's client on Vite at `http://localhost:5174` (proxying `/api`, `/connect` and `/.well-known` to 7259, `VITE_API_BASE_URL` unset), its own API on `:5080` and its SPA on `:5173`. With no DM Auth session, the first sign-in ended on DM Auth's `/dashboard`; a second one, with a session, returned to DM Fitness.

Part A, cause, checked in the code:

- `src/DMAuth.Web/Auth/AuthController.cs:115` builds `returnUrl` from `Request.GetDisplayUrl()`, an absolute URL on the API's origin, and redirects to `{Client:BaseUrl}/login`.
- `src/DMAuth.Client/src/pages/LoginPage.tsx:42` resumes the authorization only when `isApiAuthorizeUrl` (`src/DMAuth.Client/src/api/client.ts:19`) is true. That needs an absolute URL whose origin equals the API base's origin, which is the client's own origin when `VITE_API_BASE_URL` is unset. Otherwise the page goes to `/dashboard`.
- Production works because `VITE_API_BASE_URL` there is the API's absolute origin.
- `src/DMAuth.Client/src/api/client.test.ts:106` pins that the relative `/connect/authorize` is rejected, so that row changes.
- `isAppRelativePath` in `LoginPage.tsx` checks only for a single leading slash not followed by `/` or `\`. The brief says control characters are refused today; they are not.
- The client's router has no `/connect/authorize` route and no catch-all (`src/DMAuth.Client/src/App.tsx`), so a client that hands the relative URL to the router shows a blank page.
- `src/DMAuth.Web` has no `UsePathBase` call, so the API is at the root of its origin.
- `AuthorizeTests.cs` asserts only the `/login?returnUrl=` prefix of the redirect, with and without `Client:BaseUrl`.

Part B, gap, checked in the code:

- `GET /auth/login` resolves `returnUrl` through `DmAuthReturnUrl.Resolve` (`src/DMAuth.AspNetCore/Endpoints/DmAuthLoginEndpoint.cs:35`), which keeps only a local URL. An app with its front end on another origin must write its own login endpoint; DM Fitness does.
- `AddDmAuth` builds one `DmAuthOptions` inside the call, validates it there and passes values on by closure. The options are not registered in the container, and `DmAuthLoginEndpoint.HandleAsync` is static and takes only the `HttpContext` and `returnUrl`, so the allowed origins need a way to reach it.
- `DmAuthOptionsValidator` messages name the setting and never carry its value.
- `DmAuthReturnUrl` avoids parsing a rooted path as a `Uri`, because Linux reads it as a `file:` URI; CI runs on Linux.
- "Only a local return URL" is stated in `DmAuthReturnUrl`, `DmAuthLoginEndpoint`, the `MapDmAuthEndpoints` summary, `src/DMAuth.AspNetCore/README.md:62` and the root `README.md:414`. The root README's Optional Settings section also says "Four more options".
- nuget.org lists 0.1.0, 0.2.0 and 0.3.0 of the package. The csproj `<Version>` is 0.3.0.

The sample app (`samples/DMAuth.AspNetCore.Sample`, `http://localhost:5080`) is a relying party that uses the package, so it can reproduce Part A.

## Decisions

Track and delivery:

- Standard track, branch type `feat`, one session and one pull request for both parts (Gate 1).
- Merging deploys the API and the client and publishes 0.4.0 to nuget.org, where a version can be unlisted but never deleted.
- The API and the client deploy in separate jobs. If the API goes first, a sign-in started on the old client in that gap ends on a blank page. That gap is accepted. The other order is safe, because the new client takes both forms.

Part A:

- The server sends the authorize return URL as an app-relative path and query, `/connect/authorize?...`, not the display URL.
- The client resumes a return URL whose path is exactly `/connect/authorize` at that path and query on the API base: through the proxy when `VITE_API_BASE_URL` is unset, on that origin when it is set.
- For a transition period the client also accepts the absolute form on the API's own origin.
- Every other return URL is app-relative only: never `//host`, `/\host` or another origin. The client also refuses a control character, which is a new check.
- Client tests: `/connect/authorize?client_id=x` is assigned on the API base with `VITE_API_BASE_URL` unset and with it set. `/connect/authorizex`, `//evil/connect/authorize` and `https://evil/connect/authorize` never call `window.location.assign` for the API. The brief says all three go to `/dashboard`; see the open point below for the first.
- The backlog row at `.sir/backlog.md:108` is delivered here: a LoginPage test that `/\example.org` goes to `/dashboard`.
- Server test: an unauthenticated authorize redirects to `/login?returnUrl=%2Fconnect%2Fauthorize%3F...`.

Part B:

- New option `DmAuthOptions.AllowedReturnOrigins`: a list of absolute origins, empty by default, bindable from configuration.
- The login endpoint honours an absolute return URL only when its scheme, host and port exactly equal a listed origin. Local URLs work as now. Anything else goes to `/`.
- An absolute return URL holding userinfo, a backslash, whitespace or a control character goes to `/`, even when its origin looks listed.
- Each entry must be an absolute `http` or `https` origin with no path, query, fragment or userinfo. A trailing slash counts as a path and fails startup; an empty entry fails too. The message names the setting and does not carry the value.
- Tests: a listed origin is honoured. The same host on another port, another scheme, `http://localhost:5173@evil`, `http://localhost:5173.evil.com` and `//localhost:5173` each go to `/`. With an empty list the existing endpoint tests pass unchanged.
- Both READMEs get an options-table row and updated login endpoint text. They also get a front-end example that binds `AllowedReturnOrigins` from configuration (`http://localhost:5173` for Vite, `http://localhost:4200` for Angular), and a note that the package registers no CORS policy, so the app must allow the front end's origin with credentials for `POST /auth/logout`, including its `X-Requested-With` header.
- The READMEs say which separate origins work. The session cookie stays SameSite Lax, so script calls carry it only when the front end and the app are on the same site: `localhost` on different ports with the same scheme, or subdomains of one domain. A front end on an unrelated domain can return from sign-in, but its script calls would not be signed in.
- The XML docs that say only a local return URL is honoured are updated with the code.
- `<Version>` becomes 0.4.0.

Checks and follow-ups:

- One human check, for Part A: signed out of DM Auth, sign in once from the sample app at `http://localhost:5080` and land back on it. It needs the local database migrated (a pending migration is applied only with the user's say-so), the API on its `https` launch profile, the client on Vite with `VITE_API_BASE_URL` unset, and the sample registered as a Confidential client with redirect URI `http://localhost:5080/signin-oidc`. If port 5173 is taken, the lesson from 20261218-0016-dotnet-client-package gives the port 5174 commands.
- At Gate 3, add the login endpoint option to the existing DM Fitness row at `.sir/backlog.md:132`: after 0.4.0, DM Fitness could drop its own `/api/auth/login`, a separate decision because its logout guard is `X-CSRF: 1` and the package's is `X-Requested-With`.
- The lesson from 20261202-0008-consent-flow-hardening and 20261218-0016-dotnet-client-package that a local sign-in check needs `VITE_API_BASE_URL` set stops being true for sign-in once Part A lands. The review phase updates it.

Out of scope: an `http` authority, and any change to cookies, refresh or sign-out.

Open for the spec phase:

- `/connect/authorizex` is an app-relative path, so today's rules hand it to the router, which has no such route, rather than to `/dashboard` as the brief's check expects. The spec phase settles how the check is met.
