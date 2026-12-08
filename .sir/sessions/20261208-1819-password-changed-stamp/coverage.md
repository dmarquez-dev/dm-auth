# Coverage

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| 1. `User.PasswordChangedAt`: null on construction, set by `ChangePassword` from the `UpdatedAt` reading, written by nothing else | T1 (criteria 1–5); T3 (criterion 1, over HTTP) | covered | met (T1 criteria 1–5 met; T3 criterion 1 met) |
| 2. Mapping and one generated, reversible migration; no released migration edited; no pending model changes | T1 (criteria 6–10) | covered | met (T1 criteria 6–10 met) |
| 3. Exchange rejects a code created strictly before the stamp, with the O3 message, no side effects; at/after and null accepted | T2 (criteria 1–4, 10); T3 (criteria 2, 3, 6) | covered | met (T2 criteria 1–4, 10 met; T3 criteria 2, 3, 6 met) |
| 4. Rotation rejects a token created strictly before the stamp, with the O4 message, no family revocation; at/after and null accepted | T2 (criteria 5–8, 10); T3 (criteria 4, 5, 7) | covered | met (T2 criteria 5–8, 10 met; T3 criteria 4, 5, 7 met) |
| 5. At `POST /connect/token`: DB-set stamp with nothing revoked, equality boundary, real change flow held mid-flight | T3 (criteria 2–7) | covered | met (T3 criteria 2–7 met) |
| 6. Ten existing `ChangeUserPasswordTests` unchanged and passing; `ChangeUserPasswordHandler` unchanged | T3 (criterion 8); no task owns `ChangeUserPasswordHandler.cs` | covered | met (T3 criterion 8 met; `git diff --name-only e97a8ec..2471e77` does not list `ChangeUserPasswordHandler.cs`) |
| 7. Build 0 warnings 0 errors; `dotnet test src/DM-Auth.sln` Failed: 0 | T1, T2, T3 (build and test criteria) | covered | met (T1 criteria 12–14, T2 criteria 13–15, T3 criteria 10–11 met; T3's reviewer run: unit Failed 0 Passed 356, integration Failed 0 Passed 225) |
| 8. The backlog row this session implements is removed from `.sir/backlog.md` in the records commit | orchestrator — no task has git or `.sir/` | uncovered; Gate 2 D1: the orchestrator's, filled at Gate 3 from the `.sir/backlog.md` diff in the records commit, the row named by its session (20261202-1809-token-client-auth) and words | met (orchestrator's row, settled after approval: the row "Add a `PasswordChangedAt` (security stamp) on the user…", 20261202-1809-token-client-auth, removed in the Gate 3 backlog edit; `grep -c 'Add a .PasswordChangedAt. (security stamp)' .sir/backlog.md` prints 0) |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| C1 O1 `User.PasswordChangedAt` | T1 (definition `src/DMAuth.Domain/Entities/User/User.cs:46`) | T2 (handlers read it); T3 (sets it in the database) | covered; predicted called | called: `ExchangeTokenHandler.cs:131`, `RotateTokenHandler.cs:101` (at 2471e77; absent at e97a8ec); prediction confirmed |
| C1 O2 `User.ChangePassword` sets the stamp | T1 (definition `src/DMAuth.Domain/Entities/User/UserMethods.cs:16`) | existing call in `ChangeUserPasswordHandler`, exercised by T3 | covered; predicted called | called (pre-existing): `src/DMAuth.Application/Features/Users/ChangePassword/ChangeUserPasswordHandler.cs:48`, found by the whole-repository search at 2471e77 and present at e97a8ec; prediction confirmed |
| C1 O3 exchange rejection | T2 (`ExchangeTokenHandler.cs`) | `AuthController` token-grant error mapping (existing); T3 | covered | applied: the stamp branch at `ExchangeTokenHandler.cs:131` (at 2471e77), inside the existing `Handle` the token endpoint reaches |
| C1 O4 rotation rejection | T2 (`RotateTokenHandler.cs`) | `AuthController` token-grant error mapping (existing); T3 | covered | applied: the stamp branch at `RotateTokenHandler.cs:101` (at 2471e77), inside the existing `Handle` the token endpoint reaches |
