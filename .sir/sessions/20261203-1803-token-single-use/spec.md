# Token single use

Make authorization codes and refresh tokens single-use under concurrent requests, make user-wide and family-wide refresh-token revocation set-based, reject malformed PKCE values, and answer token-endpoint failures in the RFC 6749 §5.2 shape.

## Context

At base `f525a6f`:

- No concurrency token or set-based update exists (`grep -rnE "IsRowVersion|IsConcurrencyToken|ExecuteUpdateAsync" src/DMAuth.Infrastructure/Persistence | wc -l` prints 0). Two token requests that both read a code (`ExchangeTokenHandler.cs:91`, `:127`) or a refresh token (`RotateTokenHandler.cs:68`, `:102`) before either saves both receive tokens (audit DB-001).
- `RefreshTokenRepository.RevokeByUserAsync` (`:39-53`) and `RevokeByTokenFamilyAsync` (`:22-36`) load tracked tokens, then revoke each one. A token another request inserts between that read and the save stays live.
- `CodeChallengePolicy` accepts 43-128 characters including `.` (`CodeChallengePolicy.cs:8-9`, `:49`), and its message calls `.` a Base64url character (`:38`). `ExchangeTokenValidator` only requires `code_verifier` to be non-empty (`:40-42`) (audit DA-008).
- The integration host runs on the EF Core in-memory provider (`IntegrationTestFactory.cs:71-72`), and production runs on SQL Server with `EnableRetryOnFailure` (`DependencyInjection.cs:38-42`).

The work clears three backlog rows on the path to external application integration.

## Definition of done

- [ ] DoD1 Of two exchanges of one code that both read it before either commits, exactly one answers 200. The other answers 400 `{"error":"invalid_grant","error_description":"Authorization code has already been used."}`, and the code's refresh-token family is revoked, exactly as a sequential reuse (Gate 2 D1).
- [ ] DoD2 The same for two rotations of one refresh token ("Refresh token has already been used.").
- [ ] DoD3 Single use is enforced by the database: `.IsConcurrencyToken()` on `AuthorizationCode.UsedAt` and `RefreshToken.RevokedAt`, recorded by a new migration `AddSingleUseConcurrencyTokens` that changes no schema.
- [ ] DoD4 A `POST /connect/revoke` that races a rotation of the same token answers 200, never 500, in either commit order.
- [ ] DoD5 `RevokeByUserAsync` is set-based (`ExecuteUpdateAsync` on a relational provider) and commits in the password change's own save. A rotation that commits while the password change is in flight leaves no live token (decision D2).
- [ ] DoD6 `RevokeByTokenFamilyAsync` takes the same treatment.
- [ ] DoD7 `ChangeUserPasswordTests` keep passing, and `ChangeUserPasswordHandler.cs` is unchanged.
- [ ] DoD8 An S256 `code_challenge` is exactly 43 characters of `A-Z a-z 0-9 - _`, and no policy message calls `.` allowed.
- [ ] DoD9 `ExchangeTokenValidator` rejects a `code_verifier` that is not 43-128 characters of `A-Z a-z 0-9 - . _ ~`.
- [ ] DoD10 Each fix has a test shown failing first: red at its task's startRef or under a named injected defect.
- [ ] DoD11 The unit suite and the named integration test classes pass. No criterion rests on the full integration suite.
- [ ] DoD12 Every grant failure at `POST /connect/token` answers 400 `{"error":"invalid_grant","error_description":…}`. That covers an unknown, foreign, mismatched, expired or used code; a verifier mismatch; an unknown, foreign, expired or used refresh token; and a missing or inactive user (RFC 6749 §5.2, Gate 2 D1).
- [ ] DoD13 Every client failure there (unknown, inactive or wrong secret) answers 401 `{"error":"invalid_client"}`, with `WWW-Authenticate: Basic` when the request used a Basic header.
- [ ] DoD14 Malformed credentials or a missing `grant_type` answer 400 `{"error":"invalid_request"}`, and an unknown `grant_type` answers 400 `{"error":"unsupported_grant_type"}`.
- [ ] DoD15 `/connect/revoke` and every other endpoint keep their bodies. Validator and domain-rule failures at `/connect/token` keep the middleware's `{"message",…}` body. `ApiControllerBase.cs` and `ExceptionHandlingMiddleware.cs` are unchanged.

## Scope

Backlog rows DB-001 and DA-008 (20261123-0703-codebase-audit) and set-based `RevokeByUserAsync` (20261202-1809-token-client-auth). Gate 2 also brought the token endpoint's error responses to RFC 6749 §5.2. Server-side only: Domain, Application, Infrastructure, the token action in Web, one migration, and unit and integration tests. All three rows are removed from `.sir/backlog.md` at Gate 3.

### Not in scope

- Revoking codes and adding a security stamp on password change (20261202-1809-token-client-auth). A refresh token minted by exchanging a pre-change code after the password change commits still survives. That row stays open.
- Validator null cascades, the consent query retry, the production `Client__BaseUrl` setting, the consent revocation feature, the `ReadAsync` CancellationToken, the integration flake, and the shared `IsClientAuthenticated`. Those rows stay in the backlog.
- Any SPA change. `grep -rn "connect/token" src/DMAuth.Client/src` prints nothing, so no first-party client reads the old body.
- RFC-shaped bodies for `/connect/revoke` (RFC 7009 §2.2.1) and for validator failures at `/connect/token` (`invalid_request`). Both are carried to the backlog at Gate 3 (Gate 2 D1 follow-up).

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| Concurrency token or conditional `ExecuteUpdateAsync` for the code and rotation? | `.IsConcurrencyToken()`. `ExecuteUpdateAsync` throws on the in-memory host the integration tests run on. | repo + external | `IntegrationTestFactory.cs:71-72`; architect probe on EF Core 10.0.15; learn.microsoft.com/ef/core/saving/execute-insert-update-delete "Limitations" |
| Does the in-memory provider enforce the token? | Yes: the second of two contexts saving one row throws `DbUpdateConcurrencyException`. Its failed save is not atomic, so no criterion counts rows after an in-memory loss. | repo | architect probe (scratch) |
| Is the migration needed? | EF does not require it (`has-pending-model-changes` reports none either way), but it is kept per D3. It is generated with empty `Up`/`Down`, so a lagging dev database is not harmed. | repo | architect scratch `dotnet ef migrations add` |
| How does Application see a lost race? | A new `IUnitOfWork.TrySaveChangesAsync` returns false on a concurrency conflict. Application references no EF Core. | repo | `DMAuth.Application.csproj` references |
| Is `RevokeByTokenFamilyAsync` in the same race? | Yes: reuse detection has the same read-then-write window, and with the token on `RevokedAt` a tracked family revocation would itself start throwing. | repo | `RefreshTokenRepository.cs:22-36` |
| Where is `code_verifier` checked? | A new static `CodeVerifierPolicy`, called by `ExchangeTokenValidator`. No value object, since nothing stores a verifier. | repo | dotnet.md "Value objects and policies" |
| Do existing fixtures break under the exact-43 challenge? | Only `CodeChallengePolicyTests`. Every integration challenge is 43 characters and every verifier is 43 `v`s. | repo | T1's filtered integration run passed 43/43 at base |
| Can the race be tested reliably? | Yes: a test-only gate holds each racing request after its read, and the test releases the requests in a chosen order. No sleeps. | repo | test.md "Determinism" |
| Can builds run concurrently? | No: one worktree's obj/bin is shared, so the tasks run as a chain T1→T6. | repo | Directory.Build.props redirects nothing |
| Can an injected defect be seen by a peer? | No: T1, T4, T5 and T6 inject only inside the linear chain. | repo | `manifest.json` dependsOn |
| Can the full integration suite be a criterion? | No: at base it failed 2 and then 3 of 158, the known `/connect/token` flake. Criteria use `--filter`, and the four session classes passed 47/47. | repo | verification record in `state.json` |
| Do intermediate commits stay green? | No: T2's race and §5.2 tests stay red until T6 lands, and T3's token turns the revoke race into a 500 until T5. Intermediate criteria filter around them. | judgment | the PR merges only the finished branch |
| An inactive client at `/connect/token`? | 401 `invalid_client`, like an unknown client. §5.2's `unauthorized_client` is for an authenticated client not allowed a grant type. | judgment | RFC 6749 §5.2 error definitions |
| Can the token action see a missing `grant_type`? | Yes: a missing form field binds to its default without a model-validation 400. Rotation tests post without `code` and pass at base. | repo | `ExchangeTokenRequest.cs:15-16`; `RotateTokenTests.cs:23-38` |
| Where are the old `/connect/token` failure assertions? | T2 rewrites them in the four integration classes, and T5 the handler unit tests. Each site is listed in those tasks' criteria from `grep -n` at f525a6f. | repo | architect's census, re-run by the orchestrator |
| Codes stored before deploy with a 44-128 character challenge? | Loading one throws `DomainException`, which maps to 400. Codes live 5 minutes. | repo | `AuthorizationCodeConfiguration.cs:55`; GrantConsentHandler `AddMinutes(5)` |

## Contracts

- [contracts/single-use-token-endpoint.md](contracts/single-use-token-endpoint.md): the concurrency-token model; the token endpoint's §5.2 error shape and handler results; and the token, revoke and change-password endpoints under a race.
- [contracts/IUnitOfWork.cs](contracts/IUnitOfWork.cs): `TrySaveChangesAsync`, and `SaveChangesAsync` applying staged revocations.
- [contracts/IRefreshTokenRepository.cs](contracts/IRefreshTokenRepository.cs): both revocation members now stage a set-based update.

## Open questions

None after Gate 2.
