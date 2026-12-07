<!-- frozen: 20261205-0132-client-registration-consistency, Gate 2 -->

# Scope matching

One rule decides whether two OAuth scope strings name the same scope, and one form is what a client registration stores. This contract is the boundary between T1, which declares the rule, and T2, which applies it at every scope comparison in the authorize, consent, token and userinfo handlers.

Markdown fallback: the contract is one declared member plus a rule over named sites, and the site list has no C# form.

## Declaration (owner: T1)

Source-tree home, which consumers import (`using DMAuth.Domain.ValueObjects;`): `src/DMAuth.Domain/ValueObjects/Scope.cs`, added to the existing `public record Scope`.

```csharp
namespace DMAuth.Domain.ValueObjects;

public record Scope
{
	public static StringComparer Comparer { get; }
}
```

- Type: `System.StringComparer`, non-null. It implements `IEqualityComparer<string>`, so it is accepted by `Enumerable.Contains(source, value, comparer)` and `Enumerable.ToHashSet(source, comparer)`.
- Value: `StringComparer.OrdinalIgnoreCase`, fixed for the process lifetime.
- Equivalence: two scope strings match when `Scope.Comparer.Equals(a, b)` is true. Every scope `ScopePolicy` accepts is one of the four ASCII names `openid`, `profile`, `email`, `offline_access`, so for them this is the same as comparing both sides' `ToLowerInvariant()` forms — the "normalize both sides at comparison time" decision (E1), with no stored data rewritten.
- Errors: the sites below pass only non-null strings (each scope set is built from `Split(' ', StringSplitOptions.RemoveEmptyEntries)` or from a stored scope list), and the contract makes no claim about null inputs.
- Ordering and idempotency: none needed. The comparer is stateless.

## Stored form (T1 only; not an operation)

`RegisterClientHandler` and `UpdateClientRegistrationHandler` store each allowed scope as `new Scope(value).Value`, which is the lowercase invariant form (`Scope.cs:34` at 95f35be). The handlers keep their existing `ScopePolicy.Validate` loop first, so a non-compliant scope still returns a `ResultError.Invalid` result and the `Scope` constructor never throws `DomainException` from a registration request.

## Sites that must use `Scope.Comparer` (consumer: T2)

Line numbers measured at 95f35be with `grep -nE "Contains\(|ToHashSet\(" <file>` over the five files. The two `RedirectUris.Contains` lines that command also prints (AuthorizeHandler.cs:43, GrantConsentHandler.cs:48) compare redirect URIs, not scopes, and are not sites.

| Site | File under `src/DMAuth.Application/Features/Auth/` | Lines at 95f35be | What is compared |
|---|---|---|---|
| S1 | `Authorize/AuthorizeHandler.cs` | 54 | requested scope against `client.AllowedScopes` |
| S2 | `GrantConsent/GrantConsentHandler.cs` | 56 | granted scope against `client.AllowedScopes` |
| S3 | `GrantConsent/GrantConsentHandler.cs` | 78-83 | granted scopes against the existing consent's scope set |
| S4 | `GetAuthorizationDetails/GetAuthorizationDetailsHandler.cs` | 42-48 | requested scopes against the consent's scope set (`StringComparer.OrdinalIgnoreCase` at 95f35be) |
| S5 | `ExchangeToken/ExchangeTokenHandler.cs` | 122-147 | the authorization code's scope set against `openid`, `profile`, `email`, `offline_access` |
| S6 | `GetUserInfo/GetUserInfoHandler.cs` | 30-35 | the access token's scope claim against `profile`, `email` |

At each site the comparison is made through `Scope.Comparer`: passed to `Contains` or to the `ToHashSet` that builds the set the site looks up in. No site lowercases either side itself, declares its own comparer, or uses `StringComparer.OrdinalIgnoreCase` directly.

Out of scope for this rule: the casing of scope strings the flow passes through (the authorization code's, consent's and refresh token's stored scope string, the access token's `scope` claim, the token response's `scope` field). They keep the casing the request carried, exactly as at 95f35be; only comparisons change.
