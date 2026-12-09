# email-canonical-key

Give one account one per-account login rate-limit key: an email variant carrying a character SQL Server's collation ignores (such as U+200B zero-width space) must not reach the same user row under a fresh `LoginAccountRateLimitFilter` partition. Closes `.sir/backlog.md:142` (20261208-2002-login-hardening, automated security review S1 on 17a6f12, flagged HIGH, plausible but not demonstrated).

## Context

- The user asked to keep clearing backlog items to get DM Auth ready for external integration, and to take the next unit of work.
- PR mode · gh ready (preflight at 4fcc9cc); no `CLAUDE.md` or auto-memory line overrides the PR closeout.
- At base 4fcc9cc:
  - `src/DMAuth.Domain/Policies/EmailPolicy.cs:19-41` checks only empty/white space, length ≤ 256, and the presence of `@`.
  - `src/DMAuth.Domain/ValueObjects/Email.cs:35` stores `value.ToLowerInvariant()`, with no trim and no Unicode normalization.
  - `src/DMAuth.Web/Common/RateLimiting/LoginAccountRateLimitFilter.cs:62-64` keys the partition on `loginRequest.Email.Trim().ToLowerInvariant()`, a canonical form computed separately from `Email`.
  - `src/DMAuth.Application/Features/Users/Login/LoginUserHandler.cs:27-28` looks the user up with `new Email(request.Email)`; `LoginUserValidator.cs:17-19` applies FluentValidation's `.EmailAddress()`.
  - `src/DMAuth.Infrastructure/Persistence/Configurations/UserConfiguration.cs:27-32` maps `Email` through a converter that calls `new Email(value)` on every read, max length 256, no collation set; `:71-72` gives it a unique index.
  - Integration tests run on the EF Core in-memory provider (`tests/DMAuth.Tests.Integration/Common/IntegrationTestFactory.cs:82`), which does not reproduce SQL Server collation; `tests/DMAuth.Tests.Integration/Persistence/PersistenceTestDatabase.cs:77` offers SQLite.

## Decisions

- D1. Track Standard (Gate 1). The result carries several separate judgments, which the spec settles and records.
- D2. Branch `fix/email-canonical-key`, type `fix`.
- D3. Scope: `EmailPolicy.Validate` rejects Unicode format characters (category Cf) and other characters the `Email` column's collation ignores; `Email` canonicalizes its value (trim, Unicode normalization, lower-case) in one place; `LoginAccountRateLimitFilter` derives its partition key from that same canonical form instead of its own `Trim().ToLowerInvariant()`.
- D4. Evidence: unit tests on `EmailPolicy` and `Email`, and an integration test (account limit 2) where a zero-width-space variant of a registered email is rejected with 400 or counted in the same window, per the row's Verify.
- D5. Left to the spec: which character classes count as "collation-ignored" beyond Cf, which normalization form (the row suggests NFKC), how the filter reaches the canonical form when the raw email is invalid (an invalid email must still not open a fresh partition), what a stored email that fails the stricter policy does when the converter reads it (no migration unless that check finds one needed), and how the collation claim is evidenced without SQL Server in tests.
- D6. Out of scope: production `RemoteIpAddress` (`.sir/backlog.md:136`) and scale-out counters (`:137`), both needing the deployed host.
- D7. No human checks expected.
