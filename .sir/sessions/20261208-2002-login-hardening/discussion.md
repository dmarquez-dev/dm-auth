# Login hardening

Harden `POST /api/users/login` against online account attacks before external clients
integrate: make an unknown email cost the same password-hash verification as a known one, and
add a per-account login limit keyed by the normalized email, alongside the existing per-IP limit.

## Context

- Backlog row 5 (`.sir/backlog.md:5`, audit DA-005): `LoginUserHandler` short-circuits on
  `user is null` at `src/DMAuth.Application/Features/Users/Login/LoginUserHandler.cs:29` (at
  f0ff5f8) and returns without hashing, so response time distinguishes a registered email from
  an unregistered one although the message is identical. Its Verify: a LoginUserHandler unit
  test with an unknown email asserts `IPasswordHasher.Verify` was called once.
- Backlog row 139 (`.sir/backlog.md:139`, from 20261204-2140-rate-limiting, T1 advisory A6):
  login is limited per client IP only, through the `Login` policy registered by
  `AddIpFixedWindowPolicy` at `src/DMAuth.Web/Program.cs:133-135` (at f0ff5f8) and applied by
  `[EnableRateLimiting(RateLimitingPolicyNames.Login)]` at
  `src/DMAuth.Web/Users/UserController.cs:73`. A brute force spread across many addresses
  against one account is not bounded. Its Verify: an integration test sends logins for one
  email from three addresses set by `RemoteAddressStartupFilter`
  (`tests/DMAuth.Tests.Integration/RateLimiting/RemoteAddressStartupFilter.cs`), with a
  per-account limit of 2, and the third is 429.
- The login request body is JSON (`[FromBody] LoginRequest`), so the rate-limiter middleware,
  which runs before model binding, does not have the email without reading the body itself.
- Not picked: rows 137 (production `RemoteIpAddress`) and 138 (scale-out counters), because each
  starts with a reading from the deployed App Service that only the user can take.
- PR mode · gh ready. No CLAUDE.md or auto-memory line overrides the PR closeout.

## Decisions

- Track: Standard, confirmed at Gate 1. Branch type `fix`, proposed branch `fix/login-hardening`.
- Scope: backlog rows 5 and 139, nothing else.
- Default: the per-account limit is applied after model binding, in the login path, not by
  reading the request body inside the rate-limiter middleware; the spec settles exactly where.
- Default: every login attempt for an email counts against that email's window, as the per-IP
  policy counts every request. This accepts that an attacker can lock one account out for one
  window. The limit and window are configuration: a new entry in the `RateLimiting` settings,
  validated on start as the existing four are. The 429 carries the same `Retry-After` handling.
- Default: the unknown-email branch verifies against a dummy hash computed once with the same
  hasher and work factor as stored passwords, so both branches cost one real verification.
- Default: no human checks are expected; unit and integration tests observe both behaviours.
