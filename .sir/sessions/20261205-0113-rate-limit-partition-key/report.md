sir-sdlc 1.0.62 — Gate 3 report — Small

**Decisions needed:** none blocking — Gate 3 asks a disposition on 3 findings in section 4.

## 2. Acceptance criteria

- **C1** · met · red step: `LoginAsync_WithIpv4MappedAddressThenSameIpv4Address_LimitsBothInOnePartition` (RateLimitPartitionTests.cs:68) sends `::ffff:203.0.113.10` then `203.0.113.10` and asserts 429 on the second; `IsIPv4MappedToIPv6` → `MapToIPv4().ToString()` gives both one key; green in the reviewer's run, red at 70251fe in the implementer's (401 instead of 429).
- **C2** · met · red step: `LoginAsync_WithTwoIpv6AddressesInOne64Prefix_LimitsBothInOnePartition` (:91) asserts 429 on `2001:db8:1:2::2`, both addresses keying to `2001:db8:1:2::/64`; green in the reviewer's run, red at 70251fe in the implementer's.
- **C3** · met · injected defect: `LoginAsync_WithIpv6AddressesInDifferent64Prefixes_LimitsEachInItsOwnPartition` (:114) asserts neither `2001:db8:1:2::1` nor `2001:db8:1:3::1` gets 429; green at base and after; the implementer's injection `Ipv6PrefixLength = 64` → `32` turned it red (both in `2001:db8::/32`), reverted byte-identical.
- **C4** · met: the key is computed only in `GetPartitionKey` and its private helper; the IPv4 and null paths are unchanged; `git diff 70251fe --stat` shows only the 2 handed files, and among pre-existing lines of the test file only the class-summary doc changed; `dotnet test tests/DMAuth.Tests.Integration/DMAuth.Tests.Integration.csproj --filter FullyQualifiedName~DMAuth.Tests.Integration.RateLimiting` passed 22 of 22 in the reviewer's run.
- **C5** · met · red step: the implementer's red run failed 2 (the C1 and C2 tests) and passed 20 of 22 at base; the reviewer did not re-run it (no repository writes allowed) and confirmed it against the base code, where the key was `remoteIpAddress.ToString()` and `RemoteAddressStartupFilter.cs:46` parses with `IPAddress.Parse`.
- **C6** · met: `dotnet build src/DM-Auth.sln --no-incremental` gave 0 warnings and 0 errors in the reviewer's run; a grep of the added `///` lines found every description line on two tabs, the 16 single-space hits all being tag lines in the file's existing style.

**Human checks:** none — the change is covered by the integration tests above.

## 3. What ran

- **T1** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · commit after approval
- Gate 1 answered **Small** (the recommended track).
- Change surface, working tree against `HEAD` on `fix/rate-limit-partition-key` (cut from `origin/main` at 70251fe): `git diff --stat HEAD -- src/DMAuth.Web/Common/RateLimiting/RateLimiterOptionsExtensions.cs tests/DMAuth.Tests.Integration/RateLimiting/RateLimitPartitionTests.cs` reports 2 files changed, 132 insertions, 2 deletions; `git status --short --` on the same two paths shows both modified and no untracked file. The full diff is `git diff HEAD --` over those two paths.
- Under PR mode no local merge is made: GitHub performs the merge after this gate, so there is no merged-tree comparison here.

## 4. Advisory findings

correctness risks: 3

- `src/DMAuth.Web/Common/RateLimiting/RateLimiterOptionsExtensions.cs:133`: every Teredo client (`2001:0::/32`) behind one Teredo server falls into one partition, since the client-specific bits sit in the low 64; Teredo is largely retired, so impact is low.
- `src/DMAuth.Web/Common/RateLimiting/RateLimiterOptionsExtensions.cs:115`: deprecated IPv4-compatible addresses (`::a.b.c.d`) are not caught by `IsIPv4MappedToIPv6` and all key to `::/64` with `::1` loopback; link-local `fe80::*` clients on any interface share `fe80::/64` because the scope id is dropped as the request specified.
- `src/DMAuth.Web/Common/RateLimiting/RateLimiterOptionsExtensions.cs:136`: `TryWriteBytes`'s return value is discarded; for an IPv6 address and a 16-byte span it always succeeds, so it is safe as written.
