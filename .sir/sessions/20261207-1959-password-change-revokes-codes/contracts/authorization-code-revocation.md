<!-- frozen: 20261207-1959-password-change-revokes-codes, Gate 2 -->

# Contract C1: authorization code revocation

Markdown fallback: the contract is mostly persistence and HTTP semantics, which no C# declaration form can carry. The signatures below are declarations only. Every declaration lives in a source file owned by T1 or T2, named per operation; consumers use those files, never this one. No product file cites this path.

## O1. `AuthorizationCode.RevokedAt` (owner T1)

File: `src/DMAuth.Domain/Entities/AuthorizationCode/AuthorizationCode.cs`

```csharp
public DateTimeOffset? RevokedAt { get; private set; }
```

- Null on construction. Set only by O2 (tracked path) or by the set-based update of O3 (relational path).
- Mapped as a nullable `datetimeoffset` column `RevokedAt` on table `AuthorizationCodes`, configured `.IsConcurrencyToken()` exactly as `UsedAt` is. Consequence consumers rely on: a tracked update of an `AuthorizationCode` (for example `MarkAsUsed()` in the exchange) read while `RevokedAt` was null fails with `DbUpdateConcurrencyException` if the code was revoked before that save, which `IUnitOfWork.TrySaveChangesAsync` reports as `false`.
- `UsedAt` is never written by revocation.

## O2. `AuthorizationCode.Revoke()` (owner T1)

File: `src/DMAuth.Domain/Entities/AuthorizationCode/AuthorizationCodeMethods.cs`

```csharp
public void Revoke();
```

- Sets `RevokedAt` to `DateTimeOffset.UtcNow`.
- Error case: throws `DMAuth.Domain.Exceptions.DomainException` with message `Authorization code is already revoked.` when `RevokedAt` already has a value.
- Does not inspect or change `UsedAt` or `ExpiresAt`.

## O3. `IAuthorizationCodeRepository.RevokeUnusedByUserAsync` (owner T1)

File: `src/DMAuth.Domain/Interfaces/IAuthorizationCodeRepository.cs`

```csharp
public Task RevokeUnusedByUserAsync(
	Guid userId,
	CancellationToken cancellationToken);
```

- Stages only: reads and writes nothing when called. Throws `OperationCanceledException` if `cancellationToken` is already cancelled, and otherwise returns a completed task.
- Selection, evaluated when the unit of work saves: every `AuthorizationCode` whose `UserId == userId`, `UsedAt == null` and `RevokedAt == null`. No `ExpiresAt` predicate: an expired unused code is revoked too, which changes no observable behaviour because the exchange rejects expiry first (O4). The filter uses equality and null tests only, because the SQLite provider the persistence tests run on cannot translate a `DateTimeOffset` comparison.
- Effect: sets `RevokedAt` on every selected code. Codes of other users, used codes and already-revoked codes are not changed.
- Relational provider: applied as one set-based update inside the save's transaction, so it commits or rolls back with the save's tracked changes and with every staged refresh-token revocation (D4).
- Non-relational provider (EF Core in-memory): the save loads the selected codes and calls O2 on each whose `RevokedAt` is still null, as tracked changes.
- Ordering guarantee: within one save, every staged authorization-code revocation is applied **before** any staged refresh-token revocation, and both before the tracked changes. Reason: an exchange that commits before the code update has its refresh token revoked by the later refresh-token update; an exchange that commits after it fails its `RevokedAt` concurrency check (O1).
- A save that fails, or a `TrySaveChangesAsync` that returns `false`, discards every staged authorization-code revocation, exactly as it discards staged refresh-token revocations.
- Restriction (the backlog hazard on staged revocations): a caller must not stage this revocation in a unit of work that also holds a tracked, modified `AuthorizationCode` the selection covers. On a relational provider the set-based update would run first and the tracked update's concurrency check would then fail on the save's own write. The one caller, `ChangeUserPasswordHandler`, tracks no `AuthorizationCode`.
- The doc comment does not claim the update can never cause a concurrency conflict: on the in-memory provider the tracked revocations carry the `RevokedAt` concurrency check.
- `RaceGateAuthorizationCodeRepository` (integration-test wrapper, owner T1) implements this by delegating to the inner repository without holding at the gate.

## O4. Token endpoint answer for a revoked code (owner T2; consumer T3)

`POST /connect/token` with `grant_type=authorization_code` and a code whose `RevokedAt` is set, when every earlier check passes:

- HTTP 400, body `{"error":"invalid_grant","error_description":"Authorization code has been revoked."}`, produced by `ExchangeTokenHandler` returning `TypedResult<ExchangeTokenResponse>.Invalid("Authorization code has been revoked.")`, which `AuthController.MapTokenGrantError` maps to `TokenErrorResponse.InvalidGrant`.
- Check order in `ExchangeTokenHandler`: client checks, code lookup, client match, redirect URI, expiry (`Authorization code has expired.`), used (`UsedAt` set: replay path, `RevokeByTokenFamilyAsync`, `Authorization code has already been used.`), **then revoked**, then PKCE and the rest. So a code that is both used and revoked still takes the replay path, and an expired code still answers expiry.
- The revoked branch stages no refresh-token revocation, calls no save, and does not mark the code used.
- Race: an exchange that read the code before a password change revoked it, and saves after, loses `TrySaveChangesAsync` through O1 and answers through the existing lost-race path: HTTP 400 `invalid_grant`, `Authorization code has already been used.`, with no token issued. Its family revocation selects no live token, because the losing save issued none.

## O5. `ChangeUserPasswordHandler` revocation (owner T2; consumer T3)

On a successful password change only, the handler stages O3 for the user in the same unit of work as `IRefreshTokenRepository.RevokeByUserAsync`, before its single `IUnitOfWork.SaveChangesAsync`. On `NotFound`, `Unauthorized` and `Invalid` results it stages neither revocation and saves nothing.
