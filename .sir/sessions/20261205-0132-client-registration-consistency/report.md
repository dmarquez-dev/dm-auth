sir-sdlc 1.0.62 — Gate 3 report — 20261205-0132-client-registration-consistency

**Decisions needed:** none blocking — the one escalation (E1) resolved at Gate 1 with no deferred action. Gate 3 asks a disposition on one pre-existing defect this session's checks surfaced: the flaky `RateLimitingSettingsTests`, found in `reviews/T2.md` (A-T2-1).

## 2. Acceptance criteria

29 criteria, 29 met (`validate.mjs criteria manifest.json`: T1 10, T2 15, T3 4).

- **T1** · backend · 10 criteria · 10 met
- **T2** · backend · 15 criteria · 15 met
- **T3** · test · 4 criteria · 4 met

16 criteria rest on a demonstration, rendered in 8 rows:

- **T1 C1** · met · injected defect: injection of `"dmauth_"` failed the test (`... "dmauth_tYn8CREjuHzf_lyRdZFJJA" differs near "dma"`), reverted and read back
- **T1 C3** · met · red step; injected defect: red before the handler change, and red again under injection at RegisterClientHandler.cs:71 (`request.AllowedScopes,`), reverted and read back
- **T1 C4** · met · red step: red before the handler change (`{"OpenID"} differs at index 0`), file not edited afterwards
- **T1 C7** · met · injected defect: `Comparer_WithSameScopeDifferentCase_ReturnsEqual` failed under `System.StringComparer.Ordinal` injection (`Expected areEqual to be True, but found False.`), reverted and read back
- **T2 C1, C2, C3, C4, C6, C7, C8, C9, C10** · met · red step: each criterion's new test red at startRef (C1: "Expected result.IsSuccess to be True, but found False."; C4: ReceivedCallsException)
- **T2 C5** · met · injected defect: GetAuthorizationDetailsHandlerTests.Handle_WhenConsentHoldsScopeInDifferentCase_ReturnsConsentNotRequired failed with `System.StringComparer.Ordinal` injected at GetAuthorizationDetailsHandler.cs:45 ("Expected result.Value!.IsConsentRequired to be False, but found True."); reverted, cmp IDENTICAL
- **T3 C1** · met · reviewer-reproduced: reviewer injected S5 `.ToHashSet();` at ExchangeTokenHandler.cs:124, which failed at line 72 (`...id_token... not to be <null> or empty, but found <null>.`), and S1 `!client.AllowedScopes.Contains(requestedScope))` at AuthorizeHandler.cs:55, which failed at line 68 (302 expected, 400 found); each reverted, cmp IDENTICAL
- **T3 C2** · met · reviewer-reproduced: reviewer injected S1, which failed at line 99, and S2 `...Contains(grantedScope))` at GrantConsentHandler.cs:56, which failed in PostConsentAsync line 150 from line 92 (302 expected, 400 found); each reverted, cmp IDENTICAL

Every row: `reviews/T1.md`, `reviews/T2.md`, `reviews/T3.md`.

**Coverage, as mapped at Gate 2 and checked at Gate 3:** all 11 definition-of-done rows met and the one contract operation, `Scope.Comparer`, called at all six sites, as predicted; no exceptions. D9's whole-session half is the orchestrator's row and ran at this gate: the session's file list, filtered for migrations and `*Command.cs`, `*Query.cs`, `*Request.cs` and `*Response.cs` files, printed nothing.

**Limits:** none — every verification command ran in the worktree.

**Human checks:** none from this session, matching Gate 1's "none expected". Two checks are still open in `.sir/backlog.md` from earlier sessions. Neither can be made in this session's worktree, and both stay open unless you report one as done:

- **Consent form posts to the API** (asked by 20261123-0703-codebase-audit, audit FE-003), after the next deploy:
  1. Sign in on the deployed SPA.
  2. Open `/consent?client_id=<registered client>&redirect_uri=<its registered redirect URI>&scope=openid&state=s&code_challenge=<43-char S256 challenge>&code_challenge_method=S256` directly.
  3. Click Allow.
  Pass: the browser lands on the redirect URI with `code=` and `state=s` in its query, after a 302 from the API host. Fail: a 404 or 405 from the Static Web Apps host.
- **README section 3 link renders on GitHub** (asked by 20261204-0008-local-sql-dev):
  1. Open `README.md` on `main` on GitHub.
  2. Under `## Configuration`, find the Key Vault Secrets paragraph.
  3. Click its `§ 3` link.
  Pass: the page scrolls to "3. Set Up the Development Environment". Fail: the page does not move or lands elsewhere.

## 3. What ran

- **T1** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · 8882a75
- **T2** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · b2cf66c
- **T3** · sir-test-engineer, then sir-reviewer · test · opus / opus · 1 review · 0 rounds · 0 redispatches · 0c9d338

Also dispatched: sir-architect (decomposition, opus), and sir-git on haiku for init-session, commit-T1, commit-T2, amend-T2 and commit-T3. T2's commit was first written as 124bed0, and its message was amended to b2cf66c with the content unchanged, because the message said "five sites" where the diff changes six.

**Change surface:** `95f35be..0c9d338` on `fix/client-registration-consistency`, 3 commits, 17 files changed, 593 insertions, 12 deletions. The full diff is `git diff 95f35be..0c9d338`. Under PR mode GitHub performs the merge after this gate, so there is no local merged tree to compare.

## 4. Advisory findings

- **Test and CI concerns: 2.** See `reviews/T2.md` (A-T2-1) and `reviews/T3.md` (A-T3-1).

## 5. Metrics

- **userInteractions** · 3: Gates 1, 2 and 3, with the closeout question inside Gate 3
- **escalationsRaised** · 1: E1, asked at Gate 1
- **reviewRounds** · 0
