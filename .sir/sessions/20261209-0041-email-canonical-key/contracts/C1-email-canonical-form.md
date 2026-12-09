<!-- frozen: 20261209-0041-email-canonical-key, Gate 2 -->
# C1 — The canonical email form and its two non-constructor entry points

Markdown rather than a C# interface: the operations are a constructor and static members of a
record, which no C# interface form declares without forcing `Email` to implement it.

**Declared in, and imported from:** `src/DMAuth.Domain/ValueObjects/Email.cs`, namespace
`DMAuth.Domain.ValueObjects`, owned by **T1**. No consumer re-declares anything below.

## Definitions

- **Validity rule.** A string `raw` is *valid* exactly when `EmailPolicy.Validate(raw).IsCompliant`
  is `true`. `EmailPolicy.Validate` judges `raw` with its leading and trailing white space removed
  (`string.Trim()` semantics); after that removal the value must be non-empty, at most 256
  characters, contain `'@'`, and contain only characters in U+0021–U+007E. A value carrying any
  other UTF-16 code unit (space, control, any non-ASCII code unit including either half of a
  surrogate pair) is non-compliant with the violation text
  `Email must contain only printable ASCII characters.` (one such violation however many
  offending characters). The existing violation texts (`Email cannot be empty.`,
  `Email must not exceed 256 characters.`, `Email format is invalid.`) are unchanged.
  `EmailPolicy.Validate` never throws.
- **Canonical form** of a valid `raw`: `raw.Trim().ToLowerInvariant()`.

## Operations

### O1 `public Email(string value)` (existing constructor, semantics changed)

- Valid `value` → `Value` is the canonical form of `value`.
- Invalid `value` → throws `DMAuth.Domain.Exceptions.DomainException` whose `Message` is the
  policy result's `ViolationSummary`. No other exception type.
- Equality stays record value equality over `Value`.

### O2 `public static bool TryCreate(string? value, [NotNullWhen(true)] out Email? email)`

- Valid `value` → returns `true`; `email` is non-null and `email.Value` equals
  `new Email(value).Value`.
- `null` or invalid `value` → returns `false`; `email` is `null`.
- Never throws for any `string?` input.
- Consumer: **T2** (`LoginAccountRateLimitFilter` partition key).

### O3 `public static Email Rehydrate(string storedValue)`

- Returns an `Email` whose `Value` is `storedValue` exactly (no trim, no case change, no policy
  check), so a value stored under an earlier, looser rule still loads.
- `storedValue` `null` → throws `ArgumentNullException`. No other exception.
- Persistence-only: its one caller in the product is the `User.Email` value converter's
  read side. Application and Web code construct `Email` through O1 or O2.
- Consumer: **T3** (`UserConfiguration` converter).

## Guarantees consumers may rely on

- O1 and O2 agree: for every input, `TryCreate` returns `true` exactly when the constructor
  does not throw, and then yields the same `Value`.
- O1, O2 and O3 are pure: no I/O, no shared state, safe to call concurrently.
