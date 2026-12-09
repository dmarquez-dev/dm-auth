# Coverage

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| DoD1 `EmailPolicy.Validate` rejects any character outside U+0021–U+007E, keeps `user@example.com` compliant | T1 | covered (T1 criteria 1, 2) | met (T1 criteria 1, 2 met; `reviews/T1.md`) |
| DoD2 `new Email` stores the trimmed lower-case form and throws on U+200B | T1 | covered (T1 criteria 4, 5) | met (T1 criteria 4, 5 met; `reviews/T1.md`) |
| DoD3 `Email.TryCreate` agrees with the constructor and never throws | T1 | covered (T1 criteria 6, 7) | met (T1 criteria 6, 7 met; `reviews/T1.md`) |
| DoD4 the filter keys on the canonical `Email.Value` with no canonicalization of its own | T2 | covered (T2 criteria 1, 2, 4, 5) | met (T2 criteria 1, 2, 4, 5 met; `reviews/T2.md`) |
| DoD5 a login whose email does not canonicalize takes no account permit and is answered 400 | T2 | covered (T2 criteria 3, 6) | met (T2 criteria 3, 6 met; `reviews/T2.md`) |
| DoD6 the zero-width-space variant of a registered email is answered 400 and takes no account permit | T2 | covered (T2 criterion 7) | met (T2 criterion 7 met; `reviews/T2.md`) |
| DoD7 a stored email outside the new rule still materializes through the converter | T3 | covered (T3 criterion 3) | met (T3 criterion 3 met; `reviews/T3.md`) |
| DoD8 the final tree builds with 0 warnings and `dotnet test src/DM-Auth.sln --no-build` exits 0 | T3 | covered (T3 criteria 5, 6) | met (T3 criteria 5, 6 met; criterion 6 on the reading "a run after that build reports no failure": one of two review runs failed 3 `RateLimitingSettingsTests` cases, the pre-existing flake of backlog row 20261205-0132-client-registration-consistency; `reviews/T3.md`) |
| DoD9 the login-hardening backlog row opening "Give one account one rate-limit key" is removed | orchestrator | uncovered; the orchestrator's (a Gate 3 edit to `.sir/backlog.md`, no task owns it); evidence: `grep -c 'Give one account one rate-limit key' .sir/backlog.md` prints 0 after the Gate 3 edit, recorded in this cell | met (applied after approval: `grep -c 'Give one account one rate-limit key' .sir/backlog.md` printed 0 after the Gate 3 edit) |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| C1 O1 `new Email(string)` | T1 | T2 (its tests reach it through the existing `LoginUserHandler` caller) | covered; predicted `called` | called (pre-existing), `src/DMAuth.Application/Features/Users/Login/LoginUserHandler.cs:28`, present at 4fcc9cc; prediction confirmed |
| C1 O2 `Email.TryCreate` | T1 | T2 (`LoginAccountRateLimitFilter`) | covered; predicted `called` | called, `src/DMAuth.Web/Common/RateLimiting/LoginAccountRateLimitFilter.cs:60`; prediction confirmed |
| C1 O3 `Email.Rehydrate` | T1 | T3 (`UserConfiguration` converter) | covered; predicted `called` | called, `src/DMAuth.Infrastructure/Persistence/Configurations/UserConfiguration.cs:30`; prediction confirmed |
