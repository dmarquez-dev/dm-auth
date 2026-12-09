# Integration test flakes

Make `tests/DMAuth.Tests.Integration` deterministic, so it can become a CI test gate before external clients integrate with DM Auth.

## Context

PR mode · gh ready · no CLAUDE.md or auto-memory line overrides the PR closeout (preflight at 9be3d56).

Two open backlog rows describe intermittent integration failures:

- `.sir/backlog.md:128` (from 20261202-1809-token-client-auth): an intermittent 500 or missing `access_token` from `POST /connect/token` when JwksTests or UserInfoTests run in the same run as ExchangeTokenTests. Full runs at 229f014 failed 3, 1 and 1 of 137, in `JwksTests.Jwks_KeyId_MatchesKidHeaderInIssuedAccessTokens`, `UserInfoTests.UserInfo_ScopeFiltering_IncludesOnlyGrantedClaimGroups(openid)` and `ExchangeTokenTests.ExchangeToken_WithValidRequest_ReturnsNoStoreCacheHeaders`; each passes alone (figures recorded by 20261202-1809-token-client-auth, not re-measured here). Its Verify: 5 consecutive full runs of the integration project pass.
- `.sir/backlog.md:138` (from 20261205-0132-client-registration-consistency): `RateLimitingSettingsTests.Startup_WithRateLimitingValueOfZero_ThrowsOptionsValidationException` intermittently throws `ObjectDisposedException` from `factory.CreateClient()` instead of `OptionsValidationException`; suspected causes are the `using` disposal order of `baseFactory` and the `WithWebHostBuilder` factory, or a host shared across the theory's cases. Seen again in 20261209-0041-email-canonical-key (a review run failed 3 of 240, per `.sir/lessons.md:31`). Its Verify: 10 runs in a row of the integration project with no `ObjectDisposedException`.

This flakiness is what keeps the suite from being a CI gate (backlog rows 14, RP-003, and 106, RP-004), and the token-endpoint flake may hide a real intermittent 500 on the endpoint external clients call.

## Decisions

- D1 Track: Standard (Gate 1, confirmed by the user).
- D2 Both backlog rows (`.sir/backlog.md:128` and `:138`) are in scope in this one session.
- D3 Each flake is root-caused before it is fixed; the fix goes in the test fixture or the production code where the cause is, never in the assertion. If the token-endpoint cause is in production token-issuance code, it is fixed there (behaviour change then becomes yes, and the spec says so).
- D4 Proof bar: 10 consecutive full runs of `tests/DMAuth.Tests.Integration` with no failures and no `ObjectDisposedException` in the output (the stricter of the two rows' Verify lines).
- D5 Out of scope: adding the CI test gate itself (RP-003 / RP-004, rows 14 and 106), kept for a later session.
- D6 Branch `fix/integration-test-flakes`, branch type `fix`.
- D7 Dispatch models: implementers and reviewer on opus, sir-git on haiku (`.sir/config.json`).
