sir-sdlc 1.0.62 — Gate 3 report — Small

**Decisions needed:** none blocking — E1 was answered at Gate 1 (exchange and rotation) with no deferred action, and Gate 3 asks a disposition on 1 finding in section 4.

## 2. Acceptance criteria

- **C1** · met · injected defect, reviewer-reproduced: `ExchangeTokenHandler.cs:36` takes `IConsentRepository`. The check at `:141-149` sits after the user and password-changed checks and before `authCode.MarkAsUsed()`. It returns the exact C1 text before any mark-used, Add, family revoke or save. The helper (`:259-282`) returns false on null and otherwise splits on ' ' into a `Scope.Comparer` set and requires `.All`.
- **C2** · met · injected defect, reviewer-reproduced: `RotateTokenHandler.cs:33` takes `IConsentRepository`. The check at `:111-119` sits after the password-changed check and before `tokenService.GenerateRefreshToken()`. It returns the exact C2 text before Rotate, Add, family revoke or save. The helper (`:205-228`) is identical.
- **C3** · met · injected defect, reviewer-reproduced: `ExchangeTokenHandlerTests` adds `Handle_WhenUserHoldsNoConsentForClient_ReturnsInvalidWithoutMarkingUsedOrSaving` and `Handle_WhenConsentLacksOneOfCodeScopes_ReturnsInvalidWithoutMarkingUsedOrSaving`. Both are in three-segment form and assert IsSuccess false, `ResultError.Invalid`, the C1 text, and no SaveChangesAsync or TrySaveChangesAsync. The constructor stub gives the success paths a covering consent. Both tests went red with the C1 check disabled.
- **C4** · met · injected defect, reviewer-reproduced: `RotateTokenHandlerTests` adds `Handle_WhenUserHoldsNoConsentForClient_ReturnsInvalidWithoutRotatingOrSaving` and `Handle_WhenConsentLacksOneOfTokenScopes_ReturnsInvalidWithoutRotatingOrSaving`. They assert the C2 text, Invalid, no save, and `RevokedAt` and `ReplacedByToken` still null; the token's scopes are "openid profile" and the consent's are "OpenID offline_access". The success paths get a covering consent. Both tests went red with the C2 check disabled.
- **C5** · met · injected defect, reviewer-reproduced: `ExchangeTokenTests.ExchangeToken_WhenConsentDeletedAfterCodeIssued_Returns400InvalidGrant` uses `RegisterClientAsync`, `GrantConsentAndGetCodeAsync` and `ExchangeCodeRawAsync`, all present at d0f3ad2. It deletes the Consent row through `DmAuthDbContext` in a service scope, as `RevokeConsentTests.cs:234` does, and asserts 400 with invalid_grant and the C1 description. Under the C1 defect it fails with "found HttpStatusCode.OK".
- **C6** · met · injected defect, reviewer-reproduced: `RotateTokenTests.RotateToken_WhenConsentDeletedAfterTokenIssued_Returns400InvalidGrant` uses `GetInitialTokensAsync` (offline_access, present at the base). It deletes the Consent row the same way and asserts 400 with invalid_grant and the C2 description. Under the C2 defect it fails with "found HttpStatusCode.OK".
- **C7** · met: Both `<summary>` blocks gain three lines that state the rule: invalid, without marking used or rotating, revoking a family or saving anything. The new private `IsCoveredByConsentAsync` in each handler has summary, param and returns docs. A filter over every `///` description line in the `src` diff, keeping those without two tabs, returned nothing.
- **C8** · met · reviewer-reproduced: `dotnet build src/DM-Auth.sln --no-incremental` gave 0 warnings and 0 errors. The `--no-build` test run on the final tree exited 0, with Unit 406/406 and Integration 305/305. `git diff --stat d0f3ad2` lists exactly the six files, and `git status --porcelain` shows only those plus the untracked session directory.
- **C9** · applied after approval: backlog row 131 (`20261216-1651-user-self-service`, "Make `ExchangeTokenHandler` require a current consent …") is deleted in this gate's backlog edit. The rows citing lines in the changed files (the audit rows at lines 65, 69, 71, 72, 74, 78, 86, 87 and 96) all pin their citations `(at 5b7d9a6)`, so this diff moves none of them.

**Human checks:** none. Gate 1 listed none, and the reviewer returned no human observations.

## 3. What ran

- **T1** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · uncommitted until approval

Change surface, from `git diff --stat HEAD -- <the six files>` and `git status --short -- <the six files>` in the repository root on `fix/exchange-requires-consent` (HEAD is d0f3ad2): 363 insertions and 0 deletions across 6 tracked files, with no new files.

- `src/DMAuth.Application/Features/Auth/ExchangeToken/ExchangeTokenHandler.cs` · +60
- `src/DMAuth.Application/Features/Auth/RotateToken/RotateTokenHandler.cs` · +60
- `tests/DMAuth.Tests.Unit/Application/Auth/ExchangeTokenHandlerTests.cs` · +75
- `tests/DMAuth.Tests.Unit/Application/Auth/RotateTokenHandlerTests.cs` · +77
- `tests/DMAuth.Tests.Integration/Auth/ExchangeTokenTests.cs` · +46
- `tests/DMAuth.Tests.Integration/Auth/RotateTokenTests.cs` · +45

The full diff is `git diff HEAD -- <the six files>`. Under PR mode GitHub performs the merge after this gate, so there is no local merged-tree comparison.

## 4. Advisory findings

**Correctness risks: 1**

- `src/DMAuth.Application/Features/Auth/GrantConsent/GrantConsentHandler.cs:85-89`: re-consenting with a different scope set used to leave existing tokens alone. It now invalidates refresh tokens and unused codes from the earlier grant at the token endpoint, because the handler replaces `GrantedScopes` with the new request's scopes whenever that request is not a superset of the old consent. A user who consented to "openid offline_access", got a refresh token, and later re-authorizes with only "openid profile" finds the old refresh token refused. The criteria cover this as narrowed consent, so it is in scope, but it is a user-visible effect beyond revocation and no test exercises it end to end.

**Test and CI concerns: 1**

- `tests/DMAuth.Tests.Integration/Auth/ExchangeTokenTests.cs`, `tests/DMAuth.Tests.Integration/Auth/RotateTokenTests.cs` (the delete scope): the C5 and C6 tests filter Consent rows by `ClientId` only, not by user and client. This is safe here, because the client is registered fresh in each test and `consents.Should().ContainSingle()` guards the delete, but the criterion's wording is "that user's Consent row".

**Cosmetics: 1**

- `src/DMAuth.Application/Features/Auth/ExchangeToken/ExchangeTokenHandler.cs:259-282`, `src/DMAuth.Application/Features/Auth/RotateToken/RotateTokenHandler.cs:205-228`: `IsCoveredByConsentAsync` is copied word for word into both handlers. A shared helper or a domain method on `Consent` would remove the copy; no criterion asks for one.
