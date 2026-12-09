# Integration test flakes

Make `tests/DMAuth.Tests.Integration` deterministic, so a later session can make it a CI test gate.

## Context

Two open backlog rows describe intermittent integration failures: the row from 20261205-0132-client-registration-consistency (`RateLimitingSettingsTests.Startup_WithRateLimitingValueOfZero_ThrowsOptionsValidationException` throwing `ObjectDisposedException` from `factory.CreateClient()`), and the row from 20261202-1809-token-client-auth (an intermittent 500 or missing `access_token` from `POST /connect/token` when JwksTests or UserInfoTests share a run with ExchangeTokenTests).

At spec setup (base `9be3d56`), three full runs of `dotnet test tests/DMAuth.Tests.Integration/DMAuth.Tests.Integration.csproj --no-build` (240 tests) failed 1, 2 and 1. All four failures were `ObjectDisposedException` (`Object name: 'IServiceProvider'`) thrown from `Microsoft.AspNetCore.Mvc.Testing.DeferredHostBuilder.DeferredHost.StartAsync` under `factory.CreateClient()`. Three were cases of the rate-limiting theory. The fourth was `ProgramTests.Startup_WithMalformedClientBaseUrl_ThrowsOptionsValidationException`, a test neither backlog row names. So the class is 11 tests: the theory's 10 cases plus that one. The token-endpoint flake did not occur in those runs, or in one run of its three classes together (37 of 37 passed).

Behaviour change: none, unless T2 finds a production cause. That route stops on an escalation, and then the spec gains a backend task.

## Definition of done

- [ ] DoD1: The cause of the start-failure `ObjectDisposedException` flake is recorded with evidence beyond the stack trace: a forcing experiment that confirms or refutes the DeferredHost race in Assumptions.
- [ ] DoD2: The start-failure fix lives in the test fixture. The `// Assert` sections of the 11 affected tests are unchanged from base. With startup validation passing, the fixture does not throw `OptionsValidationException`: replacing the theory's `"0"` with `"1"` makes its 10 cases fail.
- [ ] DoD3: A regression test forces the race deterministically, with no sleeps. It is red in 20 of 20 runs with the fix reverted and green in 20 of 20 with the fix. The start-failure classes pass 20 consecutive filtered runs with no `ObjectDisposedException`.
- [ ] DoD4: The token-endpoint flake gets a bounded reproduction attempt: 10 full runs, 30 runs of JwksTests, UserInfoTests and ExchangeTokenTests together, and a forcing experiment on the shared-signing-key candidate. It ends one of two ways:
  - The cause is found and a regression test pins it (20 of 20 red before the fix, 20 of 20 green after). The fix goes where the cause is, and a production cause escalates.
  - The report says the flake was not reproduced and lists the run counts and each candidate examined, with no tracked file changed.
- [ ] DoD5: After one `dotnet build src/DM-Auth.sln`, the first 10 consecutive runs of `dotnet test tests/DMAuth.Tests.Integration/DMAuth.Tests.Integration.csproj --no-build` each report `Failed:     0`, and `grep -c "ObjectDisposedException"` over each run's output prints 0.
- [ ] DoD6: At Gate 3 the backlog rows from 20261205-0132-client-registration-consistency and 20261202-1809-token-client-auth are handled as Gate 2 D3 decided. The 20261205-0132-client-registration-consistency row is removed once T3 passes. The 20261202-1809-token-client-auth row is removed only if T2 found and fixed a cause; otherwise it is rewritten with this session's run counts and the candidates T2 examined. T3's run summaries and T2's outcome are the evidence.

## Scope

T1 (start-failure race), T2 (token-endpoint reproduction and, if found, fix), and T3 (the proof runs), in that order, in `tests/DMAuth.Tests.Integration` only.

### Not in scope

- Adding the CI test gate itself (the audit's RP-003 and RP-004 backlog rows), deferred to a later session (D5 of discussion).
- Any production file, unless T2's escalation adds a task for one.
- Upgrading Microsoft.AspNetCore.Mvc.Testing: `main`'s `DeferredHost.StartAsync` has the same shape, so an upgrade does not remove the race.

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| What causes the start-failure flake? | `DeferredHost.StartAsync` resolves `IHostApplicationLifetime` from a host the entry point has already disposed. This happens after `app.Run()` fails in start through `ValidateOnStart`, so `OptionsValidationException` is replaced by `ObjectDisposedException`. T1 confirms or refutes it by forcing. | repo + external | Setup stacks (4 of 4); `src/DMAuth.Web/Program.cs:105`, `:127`, `:269`; aspnetcore `src/Mvc/Mvc.Testing/src/DeferredHostBuilder.cs` (release/10.0, main) |
| Is the backlog row's suspected cause (the `using` disposal order) right? | No. The exception is thrown inside `CreateClient`, before any `using` disposes anything. | repo | Setup stack traces |
| Can ProgramTests' two `InvalidOperationException` tests hit the race? | No. They throw at `Program.cs:33`, before `builder.Build()` at `Program.cs:253`, so no host exists. | repo | `src/DMAuth.Web/Program.cs:33`, `:253` |
| Where does the start-failure fix go? | In a T1-owned `StartupFailure*.cs` fixture file, never in an assertion (D3). The regression test also goes in a new `StartupFailure*.cs` file (Gate 2 D1). | judgment | discussion.md D3; Gate 2 D1 |
| What is the token-flake candidate? | All factories share one static key. Microsoft.IdentityModel caches signature providers process-wide by key thumbprint. `CreateExpiredAccessToken` disposes its RSA after signing with that key, so a cached provider may hold a disposed RSA. This is unverified, and T2 criterion 2 tests it. | repo + external | `IntegrationTestFactory.cs:39`, `:117`, `:137`; `UserInfoTests.cs:85`; `TokenService.cs:35-41` |
| Is there a production cause for the token flake? | Not presumed. `TokenService` never disposes its RSA, so production does not reach the disposed-key path. If T2 finds a production cause, it escalates. | repo | `src/DMAuth.Infrastructure/Services/TokenService.cs:31-42` |
| Can two tasks build concurrently? | No. T1 and T2 build the same project and share its `obj/` and `bin/`, so the tasks run in order T1, T2, T3. | repo | `tests/DMAuth.Tests.Integration/DMAuth.Tests.Integration.csproj` |
| Does the injected-defect schedule need ordering? | Nothing beyond the chain. Each injection goes into a file the injecting task owns. | repo | manifest owns sets |
| Which reading does the suite-passes criterion take? | Every one of the 10 runs, with none discarded. | repo | `.sir/lessons.md` (20261209-0041-email-canonical-key) |

## Contracts

None. No task calls an interface another task declares.

## Open questions

None.
