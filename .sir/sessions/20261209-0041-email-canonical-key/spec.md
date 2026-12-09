# Email canonical key

Give one account one per-account login rate-limit key: an email variant carrying a character SQL Server's collation ignores or folds must not reach the same user row under a fresh `LoginAccountRateLimitFilter` partition.

## Context

At base 4fcc9cc, `LoginAccountRateLimitFilter` keys its partition on `Email.Trim().ToLowerInvariant()` computed on its own (`LoginAccountRateLimitFilter.cs:62-64`). `Email` stores `value.ToLowerInvariant()` with no trim (`Email.cs:35`). `EmailPolicy.Validate` checks only that the value is non-empty, at most 256 characters, and contains '@'. The `Email` column sets no collation, so it takes the database default, which is case-insensitive and width-insensitive and ignores characters such as U+200B. A variant such as `user​@example.com` could therefore match one account row under a different partition and a fresh window. The automated security review (S1 on 17a6f12) flagged this HIGH, as plausible but not demonstrated, and it is backlog row 20261208-2002-login-hardening "Give one account one rate-limit key". The filter runs before validation, which happens inside the MediatR pipeline, so the filter has to reach the canonical form on its own.

## Definition of done

- [ ] DoD1. `EmailPolicy.Validate` returns non-compliant, with the violation `Email must contain only printable ASCII characters.`, for a value containing any character outside U+0021–U+007E: U+200B, U+00A0, U+FEFF, U+FF55, U+0001, an emoji surrogate pair, an interior space. It stays compliant for `user@example.com`.
- [ ] DoD2. `new Email("  User@Example.com ").Value` is `user@example.com`, and `new Email` of a value carrying U+200B throws `DomainException`.
- [ ] DoD3. `Email.TryCreate` returns the constructor's `Value` for a valid input and returns false, without throwing, for null or an invalid input.
- [ ] DoD4. `LoginAccountRateLimitFilter`'s partition key is the canonical `Email.Value`. The filter source makes no `Trim`/`ToLower*`/`ToUpper*` call of its own, and its XML docs describe the key as the canonical email.
- [ ] DoD5. A login whose email does not canonicalize consumes no account permit and is answered 400.
- [ ] DoD6. With an account limit of 2: a registered email logs in once, its U+200B variant is answered 400, and the original then logs in once more before being answered 429.
- [ ] DoD7. A stored user row whose email fails the new character rule still materializes through the EF converter without an exception (SQLite test).
- [ ] DoD8. `dotnet build src/DM-Auth.sln` reports 0 warnings and 0 errors, and `dotnet test src/DM-Auth.sln --no-build` exits 0 on the final tree.
- [ ] DoD9. The `.sir/backlog.md` row from 20261208-2002-login-hardening that opens "Give one account one rate-limit key" is removed at Gate 3.

## Scope

`EmailPolicy`, `Email` (canonical form, `TryCreate`, `Rehydrate`), `LoginAccountRateLimitFilter`'s partition key, and the `User.Email` converter's read side, with unit tests, filter integration tests and one SQLite persistence test.

### Not in scope

- Production `RemoteIpAddress` behind App Service (`.sir/backlog.md`, 20261204-2140-rate-limiting row) and rate limits under scale-out (the row beside it): both need the deployed host, and both stay open.
- Internationalized (non-ASCII) email addresses: deferred until a client needs them, and then they come with an explicit collation on the `Email` column.

## Assumptions

| Question | Answer | Rung | Evidence |
|---|---|---|---|
| Which characters may an email hold? | Only printable ASCII U+0021–U+007E after trimming; one violation text for any other code unit, surrogates included. No Unicode normalization step, because ASCII is invariant under every normalization form | judgment (Gate 2 D1) | Every collation-ignored or width-folded character is non-ASCII or a control; the SPA's inputs are `type="email"` (`RegisterPage.tsx:79`, `LoginPage.tsx:77`), whose HTML validity rule is ASCII |
| Which trim? | `string.Trim()` (Unicode white space), the trim the filter already uses, so a trailing U+00A0 is trimmed and only an interior one is rejected | repo | `LoginAccountRateLimitFilter.cs:63` |
| In what order do trimming and the policy check run? | `EmailPolicy.Validate` judges the trimmed value internally; `Email` passes the raw value to the policy, then trims and lower-cases on the compliant path only | repo | `.sir/sessions/<this>/disciplines/backend.md` (Value objects and policies: normalization after the policy check) |
| How does the filter reach the canonical form? | Through `Email.TryCreate` (C1 O2). It keeps no canonicalization of its own | repo | Validation runs inside MediatR (`ValidationBehavior.cs`), after the filter |
| What does the filter do with an email that does not canonicalize? | Acquires no lease and opens no partition; the action runs and answers 400 through the handler's `new Email` `DomainException`, with no password verification | repo | `LoginUserHandler.cs:27-28`, `ExceptionHandlingMiddleware.cs:62-70` |
| Does FluentValidation's `.EmailAddress()` stop U+200B first? | No: version 12.1.1's default check does not reject it, so the domain rule is what answers 400 | judgment | `DMAuth.Application.csproj:8`; not run |
| What happens to a stored row that fails the new rule? | The converter reads it through `Email.Rehydrate` (C1 O3), which does not re-validate, so the row loads; its owner cannot log in until the row is corrected. No migration | judgment (Gate 2 D2) | `UserConfiguration.cs:27-32` calls `new Email(value)` on every read; production rows cannot be read from here |
| How is the collation claim evidenced without SQL Server? | By the ASCII rule's unit tests over the rejected characters, plus the filter integration tests on the in-memory provider; there is no SQL Server test | repo | `IntegrationTestFactory.cs:82` (in-memory); `PersistenceTestDatabase.cs` (SQLite) |
| Does registration change? | Yes: `RegisterUserHandler`'s `new Email` now stores the trimmed value, and rejects non-ASCII input with 400 | repo | `RegisterUserHandler.cs:31` |
| Can two tasks build at once? | No: one worktree, one `bin`/`obj` per project, so T1 → T2 → T3 is a strict chain | repo | `Directory.Build.props` sets no per-task output path |
| Which defects are injected, and where? | T1 into `EmailPolicy.cs` and `Email.cs`; T2 into the filter; T2's DoD6 test is reviewer-reproduced by deleting T1's character check in `EmailPolicy.cs`, so T3 waits for T2's review | repo | the chain above |
| Does any existing test use an email the new rule rejects? | No; the only email with a space, `" trim@example.com"`, still canonicalizes | repo | architect's grep of `tests/` for non-ASCII and `\u` escapes |

## Contracts

- [C1 — The canonical email form and its two non-constructor entry points](contracts/C1-email-canonical-form.md)

## Open questions

None.
