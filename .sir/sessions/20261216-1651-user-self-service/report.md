sir-sdlc 1.0.62 — Gate 3 report — 20261216-1651-user-self-service

**Decisions needed:** none open. Answered at this gate:

- **D1**, the consent-revoke race an in-flight authorize leaves open (security review of 02484f6, `reviews/T2.md`): carry to the backlog, as a row asking `ExchangeTokenHandler` to require a current consent that covers the code's scopes.
- **D2**, no rate limit on the password check of `POST /api/users/me/delete` (`UserController.cs:209`, the same as the base `me/change-password` at `:177`; security review of a41a4cf, `reviews/T4.md`): carry to the backlog, as one per-account limiter shared by both endpoints and answering 429.
- **D3**, E2's deferred CSRF row for the base `POST /api/users/logout` (`UserController.cs:107`): carry as written, logout requiring `X-Requested-With: XMLHttpRequest` as deactivate and reactivate do, with `authApi.logout` sending it.

## 2. Acceptance criteria

- **T1** · database · 23 criteria · 23 met
- **T2** · backend · 20 criteria · 20 met
- **T3** · backend · 25 criteria · 25 met
- **T4** · backend · 16 criteria · 16 met
- **T5** · backend · 29 criteria · 29 met
- **T6** · frontend · 18 criteria · 18 met
- **T7** · frontend · 18 criteria · 18 met
- **T8** · frontend · 15 criteria · 15 met
- **T9** · frontend · 17 criteria · 17 met

No criterion is not met. Criteria resting on a demonstration, in the review files' words:

- **T1-10** · met · injected defect: W1/R1 ClientId conjunct deleted at RefreshTokenRepository.cs:94, W2/R2 UserId conjunct at :93; both tests red each time under the RT filter.
- **T1-11** · met · injected defect: W3/R3 ClientId at :67, W4/R4 UserId at :66, W5/R5 UsedAt at :68; both tests red under each, AC filter.
- **T1-12** · met · injected defect: W6/R6 Where deleted at ConsentRepository.cs:31-32 (first red), W7/R7 AsNoTracking deleted at :30 (second red).
- **T1-13** · met · injected defect: W8/R8 Where deleted at ClientRepository.cs:55-56.
- **T1-14** · met · injected defect: W9/R9 Repository.cs:43 made a no-op, red under the Client filter.
- **T1-15, T1-16** · met · injected defect: W10/R10 (T1-16: "no exception was thrown").
- **T2-6** · met · injected defect: U1 at GetConsentsByUserHandler.cs:70 (`clientName,` → `clients[0].ClientName,`).
- **T2-7** · met · injected defect: U2 at :65 (`continue;` → empty ClientName).
- **T2-8** · met · injected defect: U3 UserId comparison deleted at RevokeConsentHandler.cs:53.
- **T2-9** · met · injected defect: U4 Guid.Empty at :62.
- **T2-10, T2-11, T2-12** · met · red step: 404 at startRef.
- **T2-13** · met · injected defect: I1 UserId comparison deleted at RevokeConsentHandler.cs:53, 204 where 404 expected (the criterion's premise "passes at startRef by design" is false, section 4).
- **T2-14** · met · injected defect: I2 Guid.Empty at RevokeConsentHandler.cs:67.
- **T2-15** · met · injected defect: I3 Remove deleted at :58.
- **T3-1, T3-7** · met · reviewer-reproduced: RV1 deleted the `DomainException.ThrowIf(IsActive, …)` at ClientMethods.cs:57-59 and RV2 deleted `IsActive = true;` at :61, each failing only its one Reactivate test; injected defect: I1, I2.
- **T3-3, T3-8** · met · injected defect: I4, I5.
- **T3-4, T3-9** · met · injected defect: I6.
- **T3-5, T3-10** · met · injected defect: I7 (T3-5 also I8, I9).
- **T3-13** · met · injected defect: I8.
- **T3-11, T3-12, T3-14, T3-17** · met · red step: R1 (T3-14: 204 at startRef).
- **T3-15** · met · red step: R1; Delete passed at startRef (R2); injected defect: I9.
- **T3-20** · met · amended (A2) · red step: R1; injected defect: I10 at :156.
- **T4-4** · met · injected defect: I1b, after the test edit.
- **T4-5** · met · injected defect: I2.
- **T4-6** · met · red step: CS0234/CS0246 at startRef.
- **T4-7** · met · injected defect: I4 (X gone); how "in the same save" was read is in section 4.
- **T4-8, T4-9, T4-11** · met · red step.
- **T4-10** · met · red step; injected defect: I3.
- **T5-3** · met · red step: 404 at BuildVersionTests.cs:42; injected defect: props:20 deleted → `1.0.0-dev+a41a4cf…`.
- **T5-4, T5-5, T5-7, T5-8, T5-9, T5-10, T5-11, T5-12, T5-13, T5-17, T5-24, T5-25** · met · reviewer-reproduced: unstamped publish `1.0.0-dev`, stamped `1.0.57+4902a3a`, the script's happy path on CRLF and LF props and every failure case, the workflow parse and frozen step hashes, `has-pending-model-changes` from the worktree root, and the final build and test.
- **T6-3** · met · red step: `consentApi.listConsents is not a function`.
- **T6-4** · met · injected defect: at consentApi.ts:16, `Tests 1 failed | 3 passed (4)`.
- **T6-9** · met · red step: R0, page file moved out, `Failed to resolve import "./ConnectedAppsPage"`.
- **T6-10** · met · injected defect: I2, ConnectedAppsPage.tsx:73-75 sort removed.
- **T6-11** · met · injected defect: I3 text changed at :101; I4 error branch deleted at :95-98.
- **T6-12** · met · injected defect: I5 invalidation deleted at :69.
- **T6-13** · met · injected defect: I6 error rendering deleted at :83-87.
- **T7-2** · met · red step; injected defect: at clientApi.ts:30.
- **T7-6, T7-7, T7-8, T7-10** · met · red step (T7-6: `Unable to find role="button" and name "Deactivate client"`).
- **T7-9** · met · red step; injected defect: at :446-450, deactivate and reactivate tests `Unable to find role="alert"`.
- **T7-11** · met · red step: trigger lookup at startRef; injected defect: window 3 at :80-84, fails on the alert itself.
- **T8-2** · met · red step; injected defect: W1 path to `/api/users/me` at userApi.ts:28.
- **T8-4** · met · injected defect: W5–W8 (case folding, trim, pending, password).
- **T8-5, T8-8** · met · injected defect: W3 (:100 deleted; both alert tests failed).
- **T8-6** · met · red step: `Unable to find … "Delete account"`; injected defect: W5.
- **T8-7** · met · injected defect: W2 (email added at :91).
- **T8-9** · met · injected defect: W4 (:94 deleted, `expected 'http://localhost:3000/profile' to be '/login'`).
- **T9-4, T9-5, T9-8, T9-9** · met · red step.
- **T9-7** · met · red step; injected defect: at AppVersion.tsx:7 (hard-coded `'1.0.0-dev'`), failed only the `1.0.57+4902a3a` case.
- **T9-14** · met · amended (A3) · red step; injected defect: at clientApi.ts:27, failed only the deactivate test.

Criteria an amendment changed, not listed above:

- **T3-6, T3-19, T3-25** · met · amended (A2): criterion 6 adds `[RequireXRequestedWithHeader]`, 19 specifies the attribute, 25's grep covers `Common/Csrf`.
- **T3-18** · met · amended (A2, A4): A2 sends the header on the deactivate call; A4 renames the test it governs to `GetConsentClient_WhenClientInactive_Returns404NotFound`.
- **T9-15** · met · amended (A3): `consent.spec.ts` cleanup sends `X-Requested-With`.

Every criterion's verdict is in `reviews/T1.md` to `reviews/T9.md`.

**Coverage**, as mapped at Gate 2, amended where an amendment changed a contract, and checked at Gate 3 (`coverage.md`): definition-of-done rows 1 to 23 are met, and all 16 contract operations are reached: 12 called (`deleteClient` by its pre-existing caller), 2 called through their test seam (T4's persistence tests) and 2 applied (the version variable and format). Amendment A1 changed two operations' requirements and added or removed none. The exceptions:

- **Rows 24, 25, 26** · uncovered at Gate 2 for stack preparation, which Gate 2 D5 gave the orchestrator · met: human checks HC1, HC2 and HC4 below passed. `dotnet ef migrations list` at 0f13139 printed 5 applied migrations and 2 pending on `localhost\Dev` (`AddRevokedAtToAuthorizationCodes`, `AddPasswordChangedAtToUsers`). The API cannot register a client until those are applied, and applying them needs your say-so, so the orchestrator registered no test client: step S1 applies them and HC1 registers the client.

**Limits:** none — every verification command ran in the worktree. Re-probed at 0f13139: `dotnet build` 0 warnings, 0 errors; `dotnet test --no-build` 402 and 303 passed, 0 failed; client lint 0 errors, 8 warnings (the base's); client test 198 passed; client build passed.

**Human checks:** HC1, HC2, HC3 and HC4 all passed at this gate, made against the worktree at 0f13139 with the steps below. The later revision 8e02123 changed only `docs/deployment.md`, which none of the checks touches. Gate 1 listed one: a local walk-through of D10's three observations (HC1, HC2, HC4). HC3 is added, and steps in HC1 and HC2 are added, because T9's reviewer (version text, link highlight) and T7's reviewer (dialog focus) raised observations jsdom cannot show. T5's two observations of the deployed version need the merge, so they go to the backlog as Gate 1 D10 decided.

The commands name the session worktree as an argument; run them from the main checkout root `C:\Users\dmarq\Development\Repos\dm-auth` so the .NET tool manifest resolves. Below, `<wt>` is `C:/Users/dmarq/Development/Repos/dm-auth/.claude-worktrees/20261216-1651-user-self-service`. After the merge, use the main checkout root in place of `<wt>`. Everything here writes to your local `localhost\Dev` SQL Server database. Stop all three processes with Ctrl+C before you answer the approval: the worktree is removed once the pull request merges.

Setup:

1. **S1, real data:** apply the two pending migrations, both on `main` from earlier sessions: `dotnet ef database update --project <wt>/src/DMAuth.Infrastructure --startup-project <wt>/src/DMAuth.Web`. It ends `Done.` (To undo: the same command with `20261203211725_AddSingleUseConcurrencyTokens` after `update`.)
2. **S2,** terminal 1, the API on `https://localhost:7259`: `dotnet run --project <wt>/src/DMAuth.Web --launch-profile https`
3. **S3,** terminal 2, the SPA on `http://localhost:5173` (in Firefox, type the `http://` address in full): `npm --prefix <wt>/src/DMAuth.Client run dev`
4. **S4,** terminal 3, the callback receiver on port 5180: `node -e "require('http').createServer((req,res)=>{console.log(req.url);res.end('Received '+req.url)}).listen(5180)"`
5. **S5:** at `http://localhost:5173`, register a throwaway account (for example `gate3@dmauth.test`) and sign in. Every check uses it, and HC4 deletes it.

**HC1, a revoked consent brings back the consent screen** (DoD 24, T9 H3):

1. Clients: register a client named `Gate3 A`, type Public, redirect URI `http://localhost:5180/callback`, scope `openid`. Copy its client id from its detail page.
2. Open `http://localhost:5173/connect/authorize?client_id=<id>&redirect_uri=http%3A%2F%2Flocalhost%3A5180%2Fcallback&response_type=code&scope=openid&state=s1&code_challenge=E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM&code_challenge_method=S256`. The consent screen shows. Allow it, and the page reads `Received /callback?code=…&state=s1`.
3. Open the same URL again: it goes straight to `Received /callback?code=…`, with no consent screen.
4. Click Connected apps in the sidebar. The link is highlighted, and Clients and Profile are not. A `Gate3 A` card shows the `openid` scope and today's date. Click its Revoke button: the card goes and "You have not connected any apps." shows.
5. Open the step 2 URL again. Pass: the consent screen shows. Fail: it goes straight to the receiver.

**HC2, the client lifecycle** (DoD 25, T7 H1 and H2):

1. On `Gate3 A`'s detail page, click Deactivate client. Pass: Reactivate client and Delete permanently replace it, and visible focus is on the "Danger zone" heading.
2. Click Reactivate client, then Deactivate client again.
3. Open the same detail page in a second tab.
4. In the first tab, click Delete permanently. The dialog reads "Delete client permanently?" and says its consents, authorization codes and refresh tokens go with it. Click Delete. Pass: you land on the client list and `Gate3 A` is not in it.
5. In the second tab, click Delete permanently, then Delete. Pass: an alert inside the dialog shows the API's message, because the client is already gone. Press Tab, then Escape: focus stayed inside the dialog, and Escape closes it.

**HC3, the version text** (T9 H1 and H2, added):

1. Signed in, look at the bottom of the sidebar. Pass: `Version 1.0.0-dev` sits below Sign out as small muted text, not crowded or clipped.
2. In a private window, open `http://localhost:5173/login` and `/register`. Pass: `Version 1.0.0-dev` is centred below the card on both.

**HC4, a deleted account cannot sign in and its clients are gone** (DoD 26):

1. Register a second client, `Gate3 B`, as in HC1 step 1, and copy its client id.
2. Profile, Danger zone, Delete account. Type the email in a different case first: Delete my account stays disabled. Then enter the password and the email exactly, and click Delete my account. Pass: you land on the sign-in page.
3. Sign in with the deleted account. Pass: "Incorrect email or password."
4. Signed out, open the HC1 step 2 URL with `Gate3 B`'s client id. Pass: a JSON error, because the client is gone. Fail: a redirect to the sign-in page.

Human checks still open in `.sir/backlog.md`, not for this gate (each needs the deploy, GitHub or vm-shared; run from the main checkout at `main`, following the numbered observations in the row itself):

- **20261210-1908-azure-infra-bicep** · "make what remains of the runbook walkthrough": after a redeploy re-runs both Run Commands, the six observations from the shared deployment re-run to the key-ring failure check.
- **20261214-1744-vm-deploy-cicd** · "do the GitHub and Azure setup in `docs/deployment.md` section 15": the 21 observations of the first `CI/CD` runs on `main`, the VM and the ruleset.
- **20261215-2015-ci-cd-migrations** · "make these observations from the main checkout at `main`": the four observations of the migrations step on the first `CI/CD` push run and of `eng/dev/setup.ps1`.

## 3. What ran

- **T1** · sir-database-engineer, then sir-reviewer · database · opus / opus · 1 review · 0 rounds · 0 redispatches · aa47bda
- **T2** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · 02484f6
- **T3** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 2 reviews · 1 round · 0 redispatches · e4f51dc
- **T4** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · a41a4cf
- **T5** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 2 reviews · 1 round · 0 redispatches · 8e02123
- **T6** · sir-frontend-engineer, then sir-reviewer · frontend · opus / opus · 1 review · 0 rounds · 0 redispatches · 8629c48
- **T7** · sir-frontend-engineer, then sir-reviewer · frontend · opus / opus · 1 review · 0 rounds · 0 redispatches · f756fd6
- **T8** · sir-frontend-engineer, then sir-reviewer · frontend · opus / opus · 1 review · 0 rounds · 0 redispatches · bc7e9b4
- **T9** · sir-frontend-engineer, then sir-reviewer · frontend · opus / opus · 1 review · 0 rounds · 0 redispatches · d799fca

Besides the tasks: sir-architect (opus) for the decomposition, and sir-git (haiku) for `init-session` and the nine task commits. T3's revision round 1 added XML documentation to three new tests (B1, blocking); its second review passed. T5's revision round 1 is this gate's fix-now of T5 A1: three runbook lines in `docs/deployment.md` now name `Compute the version` (:511, :538, :577); its second review passed, and it was committed as 8e02123 (sir-git, haiku). The .NET chain ran T1 to T5 in order, and the client chain ran T6 to T9 beside it.

Change surface: `4902a3a..8e02123`, 10 commits, 88 files changed, 5931 insertions, 131 deletions (`git diff --stat 4902a3a..8e02123` from the main checkout root; the full diff is `git diff 4902a3a..8e02123`). GitHub performs the merge after this gate, so there is no local merged tree to compare.

Amendments, 4:

- **A1** · `contracts/self-service.openapi.yaml` · E2: deactivate and reactivate took no header; now both require `X-Requested-With: XMLHttpRequest` and answer 400 without it, after 401 and before validation.
- **A2** · `manifest.json` · E2: T3 also owns `src/DMAuth.Web/Common/Csrf/**`, with 25 criteria in place of 23 (the attribute, its two 400 tests and an injection).
- **A3** · `manifest.json` · E2: T9 also owns `clientApi.ts`, `clientApi.test.ts` and `tests/e2e/consent.spec.ts`, with 17 criteria in place of 15, so the SPA sends the header.
- **A4** · `manifest.json` · E3: T3 criterion 18 named a test that does not exist; it now names `GetConsentClient_WhenClientInactive_Returns404NotFound`.

## 4. Advisory findings

Correctness risks: 1

- `docs/deployment.md:511`: the "A push to `main`" bullet listed `Build and Test` and the package and deploy jobs but not `Compute the version`, which runs beside `Build and Test` on `main` and which both package jobs need (T5 A1). Fixed at this gate: T5 revision round 1, 8e02123.

Session conduct: 4

- T2's criterion 13 says the foreign-consent test "passes at startRef by design", but it is red at startRef because its Arrange step reads A's consent id through the new `GET /api/consents`; the reviewer judged on the injection the criterion requires (T2 A1). Carried to `.sir/lessons.md`.
- T2's implementer reported "All 20 criteria are met" with 19 verdict lines and none for criterion 12, the rest numbered off by one (T2 A2). Dropped.
- T4's report quotes criterion 6's red step against `DeleteUserAccountTests.cs(3,41)`, which is `using System.Text.Json;`; the failing using is in `Persistence/DeleteUserAccountHandlerTests.cs:3` (T4 A2). Dropped.
- T7's report said "in manifest order" while its items 16 to 18 were manifest criteria 17, 18 and 16 (T7 A1). Dropped.

Test and CI concerns: 11, in `reviews/T1.md` to `reviews/T8.md`.

Cosmetics: 5, in `reviews/T3.md`, `reviews/T5.md` (round 2's A3 and A4, true as written) and `reviews/T9.md`.

## 5. Metrics

- **userInteractions** · 5: Gate 1 with E1, the E2 and E3 escalations, Gate 2, and this gate, counted as presented; the closeout question is inside this gate
- **escalationsRaised** · 3: E1 at Gate 1, E2 from a security review during implementation, E3 from T3's review
- **reviewRounds** · 2: T3's revision round 1 and T5's (this gate's fix-now), the sum of the per-task rounds in section 3
