# Coverage

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| DoD1 encryptor with the switch on | T1, T2 | covered | met (T1 20/20 met, T2 25/25 met) |
| DoD2 key-identifier error case | T1, T2 | covered | met (T1 20/20 met, T2 25/25 met) |
| DoD3 application name `DMAuth` | T1, T2 | covered | met (T1 20/20 met, T2 25/25 met) |
| DoD4 no encryptor with the switch off | T1, T2 | covered | met (T1 20/20 met, T2 25/25 met) |
| DoD5 stored keys not rewritten | T2 | covered | met (T2 25/25 met) |
| DoD6 JWT settings fail startup | T1, T2 | covered | met (T1 20/20 met, T2 25/25 met) |
| DoD7 OAuth prefix fails startup | T1, T2 | covered | met (T1 20/20 met, T2 25/25 met) |
| DoD8 hosts independent of user secrets; suite exits 0 in CI reading | T1, T2 | covered | met (T1 20/20 met, T2 25/25 met) |
| DoD9 README | T3 | covered | met (T3 6/6 met) |
| DoD10 packages and clean build | T2 | covered | met (T2 25/25 met) |
| DoD11 production log has no "No XML encryptor configured" (after deploy) | none | uncovered: routed to a backlog human-check row at Gate 3, decided at Gate 1 (D8); needs the deployed API, made by reading the App Service log stream after the deploy | out of scope |
| DoD12 pre-deploy session asked to sign in once (after deploy) | none | uncovered: routed to a backlog human-check row at Gate 3, decided at Gate 1 (D8); needs a browser signed in before the merge, made by reloading the dashboard after the deploy | out of scope |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| C1 O1 `AddInfrastructure` Data Protection behaviour and error case | T2 | T1 (`DependencyInjectionTests`, test seam); production call at `src/DMAuth.Web/Program.cs:58` is pre-existing | covered · predicted called | called (pre-existing), `src/DMAuth.Web/Program.cs:58` (present at 0ec43cb; found by the repo-wide second search) · prediction confirmed |
| C1 O2 `JwtSettings` validation | T2 | T1 (`JwtSettingsTests`, through host startup) | covered | applied, by `AddOptions<JwtSettings>()` … `.ValidateOnStart()` at `src/DMAuth.Infrastructure/DependencyInjection.cs:77-99` (at 194e383) |
| C1 O3 `OAuthSettings` validation | T2 | T1 (`OAuthSettingsTests`, through host startup) | covered | applied, by `AddOptions<OAuthSettings>()` … `.ValidateOnStart()` at `src/DMAuth.Infrastructure/DependencyInjection.cs:103-109` (at 194e383) |
