# Coverage

**Definition of done**

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| 1. The authorize redirect carries the path and query, with and without `Client:BaseUrl` | T2 | covered | met (T2 5/5 met) |
| 2. The login page resumes the relative form, base URL unset and set | T1 | covered | met (T1 10/10 met) |
| 3. The absolute form on the API origin still resumes | T1 | covered | met (T1 10/10 met) |
| 4. The three non-matching URLs end on `/dashboard` with no assign | T1 | covered | met (T1 10/10 met) |
| 5. A control character ends on `/dashboard` | T1 | covered | met (T1 10/10 met) |
| 6. The `/\example.org` test | T1 | covered | met (T1 10/10 met) |
| 7. The option exists, is empty by default and binds | T3 | covered | met (T3 18/18 met) |
| 8. A listed origin is honoured, signed in and after the callback; local URLs still work | T3 | covered | met (T3 18/18 met) |
| 9. Near-miss origins go to `/` | T3 | covered | met (T3 18/18 met) |
| 10. Userinfo, backslash, whitespace or a control character goes to `/` | T3 | covered | met (T3 18/18 met) |
| 11. A bad entry fails startup, naming the setting and not the value | T3 | covered | met (T3 18/18 met) |
| 12. The existing endpoint tests pass unchanged | T3 | covered | met (T3 18/18 met) |
| 13. XML docs | T3 | covered | met (T3 18/18 met) |
| 14. Version 0.4.0 | T3 | covered | met (T3 18/18 met) |
| 15. README table rows and login endpoint text | T4 | covered | met (T4 10/10 met) |
| 16. README front-end example | T4 | covered | met (T4 10/10 met) |
| 17. README CORS note and same-site limits | T4 | covered | met (T4 10/10 met) |
| 18. .NET build and suite | T3 | covered | met (T3 18/18 met) |
| 19. Client tests, build and lint | T1 | covered | met (T1 10/10 met) |
| 20. One sign-in from the sample returns to it | human check at Gate 3 | uncovered: no task can observe a browser sign-in; the user's observation at Gate 3, decided at Gate 1, recorded in `report.md` | met by human check H1: passed by the user at e49e6fb, with the API (`dotnet run --project <worktree>/src/DMAuth.Web --launch-profile https`), the client (`npm --prefix <worktree>/src/DMAuth.Client run dev -- --port 5173 --strictPort`, `VITE_API_BASE_URL` unset) and the sample run from the session worktree; the one later commit, f8b5a66, changes only the READMEs |
| 21. The DM Fitness backlog row mentions the option | orchestrator | uncovered: a task does not edit `.sir/`; evidence is `git diff` of `.sir/backlog.md` at Gate 3, decided at Gate 1 | met, applied after approval: `git diff` of `.sir/backlog.md` shows the DM Fitness row naming `AllowedReturnOrigins` and 0.4.0 |
| 22. The `VITE_API_BASE_URL` lesson is updated | orchestrator | uncovered: a task does not edit `.sir/`; evidence is `git diff` of `.sir/lessons.md` in the review phase, decided at Gate 1 | met, applied after approval: `git diff` of `.sir/lessons.md` shows the lesson saying a local sign-in check works with the variable set or unset |
| 23. A non-ASCII local return URL is redirected to percent-encoded | T3 | covered: added by Gate 2 D2 | met (T3 18/18 met) |

**Contract operations**

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| C1 O1: login redirect of an unauthenticated authorize request | T2 | T1 | covered | called (pre-existing): `src/DMAuth.Client/src/pages/LoginPage.tsx:30` reads the `returnUrl` that `src/DMAuth.Web/Auth/AuthController.cs:117` sends, and `:43-45` resumes it; the same reader is in that file at the base |
