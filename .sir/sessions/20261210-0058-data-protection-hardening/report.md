sir-sdlc 1.0.62 — Gate 3 report — 20261210-0058-data-protection-hardening

## 1. Decisions needed

E1 was resolved at Gate 1 with no deferred action, and no review raised a blocking finding. One finding is first seen at this gate.

**D1:** A security review of commit 194e383 flagged `src/DMAuth.Infrastructure/DependencyInjection.cs:128-140` (`GetDataProtectionKeyId`, at 194e383), which accepts any absolute https URI as the Key Vault key identifier. `DefaultAzureCredential` is then used against whatever host the setting names. The review suggests requiring the host of `ConnectionStrings:KeyVault`, an empty user-info part and a `/keys/<name>[/<version>]` path. This session caused it: the check is new in 194e383. What should happen to it?

- **Carry to the backlog** ← *recommended*: the value comes only from the App Service setting `KeyVault__DataProtectionKeyId`, which only someone with control of the App Service can set. A fix changes the error case frozen in C1 O1, so it needs an escalation, a contract amendment, revision rounds of T1 and T2 and two re-reviews. That is real work for its own session.
- **Fix it now**: amend C1 O1's error case through an `expensive-to-reverse` escalation, then revise T2 to require the key's host to equal the vault host from `ConnectionStrings:KeyVault`, with T1 adding a mismatched-host case. That adds about six dispatches before approval.
- **Drop**: accept that the configured value is trusted as it is.

## 2. Acceptance criteria

- **T1** · test · 20 criteria · 20 met
- **T2** · backend · 25 criteria · 25 met
- **T3** · backend · 6 criteria · 6 met

Rows with a demonstration (7 rows covering 29 criteria):

- **T1 C1–C5, C7, C9–C14** (12 criteria) · reviewer-reproduced: each new test went red at startRef 0ec43cb under the reviewer's run. C1: "Expected object not to be <null>". C2: "found <null>". C3: "no exception thrown". C4: "All 4 red". C7: "actual is the content-root path". C5 and C9–C14: "Red".
- **T1 C15** · red step, reviewer-reproduced: the Startup filter at startRef printed `Failed!  - Failed:    15, Passed:     2, Skipped:     0, Total:    17`. Every failure was an assertion on missing behaviour, with no compile, host or fixture error.
- **T1 C17** · reviewer-reproduced: `Jwt__RsaPrivateKeyPem=" " dotnet test <csproj> -c Release --no-build` printed "Failed: 15, Passed: 244, Total: 259". The 15 failures are exactly the 15 new red cases.
- **T2 C1** · red step: the implementer's Startup-filter run at startRef, before any edit, printed `Failed!  - Failed:    15, Passed:     2, Skipped:     0, Total:    17`.
- **T2 C2** · reviewer-reproduced: `dotnet build <worktree>/src/DM-Auth.sln -c Release` printed `Build succeeded. 0 Warning(s) 0 Error(s)`.
- **T2 C5–C9, C11, C13–C18** (12 criteria) · red step: each filtered test was red at startRef and passes after the change in the implementer's run. The reviewer's suite run had 0 failures.
- **T2 C25** · reviewer-reproduced: `Jwt__RsaPrivateKeyPem=" " dotnet test <worktree>/src/DM-Auth.sln -c Release --no-build` printed `Passed!  - Failed:     0, Passed:   383` (unit) and `Passed!  - Failed:     0, Passed:   259` (integration), with `exit=0` on the first run and no flake.

All 51 rows are in `reviews/T1.md`, `reviews/T2.md` and `reviews/T3.md`.

**Coverage** (mapped at Gate 2 and checked at Gate 3): DoD1–DoD10 are met, and C1 O2 and O3 are applied in `DependencyInjection.cs` (O2 at :77-99, O3 at :103-109). C1 O1 is `called (pre-existing)` at `src/DMAuth.Web/Program.cs:58`, which confirms the prediction. Exceptions:

- **DoD11** · uncovered at Gate 2, routed to a backlog human-check row by D8 at Gate 1 · out of scope
- **DoD12** · uncovered at Gate 2, routed to a backlog human-check row by D8 at Gate 1 · out of scope

**Limits:** none. Every verification command ran in the worktree.

**Before the PR merges (D2, a precondition, not a check).** Merging deploys the API. With the switch on and no valid key identifier, the API refuses to start. In the vault that `ConnectionStrings__KeyVault` names (`<vault>` below), do the following:

1. Create the key: `az keyvault key create --vault-name <vault> --name dataprotection --kty RSA --size 2048`.
2. Read the API's identity: `az webapp identity show -g rg-dmauth -n app-dmauth-api --query principalId -o tsv`.
3. Grant the role on the key: `az role assignment create --role "Key Vault Crypto Service Encryption User" --assignee-object-id <principalId> --assignee-principal-type ServicePrincipal --scope "$(az keyvault show -n <vault> --query id -o tsv)/keys/dataprotection"`.
4. Set the setting: `az webapp config appsettings set -g rg-dmauth -n app-dmauth-api --settings KeyVault__DataProtectionKeyId=https://<vault>.vault.azure.net/keys/dataprotection`. The running build ignores this setting, so the restart is harmless.

Pass: `az role assignment list --scope "$(az keyvault show -n <vault> --query id -o tsv)/keys/dataprotection" -o table` lists the role for that principal. If the vault uses access policies instead of RBAC, step 3 is `az keyvault set-policy -n <vault> --object-id <principalId> --key-permissions get wrapKey unwrapKey`.

**Human checks.** Gate 1 (D8) listed two, and these are the same two. Both need the deployed API, so per D8 neither is asked at this gate. Each becomes a backlog row in this gate's edit, carrying these steps:

- **DoD11, after the merge deploys:** 1. open the log stream with `az webapp log tail -g rg-dmauth -n app-dmauth-api` (or the Log stream blade) while the deploy restarts the API; 2. pass: the startup lines contain no "No XML encryptor configured"; fail: that warning appears, or the API logs a Key Vault 403 on the key.
- **DoD12, after the merge deploys:** 1. before merging, sign in to the production dashboard in a browser; 2. after the deploy, reload the dashboard; pass: you are sent to sign in once, and after signing in the dashboard and the Clients page work; fail: the reload keeps the old session, or sign-in loops.

Open human checks already in `.sir/backlog.md`, each made against the deployed host or GitHub, so no checkout is needed:

- 20261123-0703-codebase-audit: make the pull request workflow a required status check on `main` (RP-004).
- 20261207-1907-swa-security-headers: after that PR deploys, check the SPA's security headers and the CSP on the deployed host.
- 20261209-2014-ci-test-gate: on the first push to `main` after that PR merged, check that each deploy waits on its tests.

## 3. What ran

- **T1** · sir-test-engineer, then sir-reviewer · test · opus / opus · 1 review · 0 rounds · 0 redispatches · 5d59c5d
- **T2** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · 194e383
- **T3** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · 88a4afd

Other dispatches: sir-architect (opus) for the decomposition, and sir-git (haiku) for `init-session` and the three task commits.

Change surface: `0ec43cb..194e383` (merge-base with `main` to the tip of `fix/data-protection-hardening`), 3 commits, 9 files changed, 446 insertions and 14 deletions. `git diff 0ec43cb..194e383` gives the full diff. GitHub performs the merge after this gate under PR mode, so there is no local merged tree to compare.

## 4. Advisory findings

- **Correctness risks: 1**
  - `README.md:309` (T3 A2): README says the integration test host runs with the vault disabled, and the implementer did not verify it. Withdrawn: a re-measure at 194e383 shows `tests/DMAuth.Tests.Integration/Common/IntegrationTestFactory.cs:52` still sets `UseSetting("KeyVault:Enabled", "false")`, so the sentence holds, as `reviews/T1.md` also notes. Not asked.
- **Cosmetics: 2**, in `reviews/T1.md` and `reviews/T3.md`.

## 5. Metrics

- **userInteractions** · 3 (Gate 1, Gate 2 and this Gate 3; the closeout question is part of this gate)
- **escalationsRaised** · 1
- **reviewRounds** · 0
