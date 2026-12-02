sir-sdlc 1.0.62 — Gate 3 report — 20261202-0008-consent-flow-hardening

**Decisions needed:** none blocking — all three escalations resolved with no deferred action, and no blocking finding was raised; Gate 3 asks a disposition on 5 findings in section 4 and on 1 item the spec routed to the backlog.

## 2. Acceptance criteria

75 criteria, 75 met (`validate.mjs criteria`: T1 15, T2 38, T3 22).

- **T1** · backend · 15 criteria · 15 met
- **T2** · backend · 38 criteria · 38 met
- **T3** · frontend · 22 criteria · 22 met

Demonstrations: 44 tagged criteria across 12 demonstrations.

- **T1 C4, C5, C6, C7, C8, C11** · injected defect: the report gives a file:line site for each of (a) :28-32, (b) :34-38 and (c) :40-44 in DenyConsentHandler.cs; one injection live at a time, each `cmp` read-back IDENTICAL; failing tests 1, 1 and 3 respectively, under the scoped `--filter` run.
- **T2 C1, C4, C5, C6, C7, C9, C10, C11, C13, C14, C19, C20, C24, C25, C26, C29, C30** · red step: the report's red-step table names a test and a failure at startRef for each non-preserved criterion; for 15, 19–23, 25 and 27 the red failure was the Arrange step's 404, which the report discloses.
- **T2 C13, C14, C15** · injected defect: injection (a) at AuthController.cs:171 (antiforgery check removed from the consent POST); for C15 the positive control (A's own session -> 302) was run and then deleted, and its red step was in Arrange only.
- **T2 C24** · injected defect: injection (b) at AuthController.cs:228 (antiforgery check removed from the deny action).
- **T2 C21, C22, C23** · injected defect: injection (c) at AuthController.cs:238 (deny redirects without sending DenyConsentCommand).
- **T2 C27, C28, C29, C30** · injected defect: injection (d) at AuthController.cs:267 (no-store removed from TokenAsync).
- **T2 C5, C7** · injected defect: injection (e) at AuthController.cs:97 (base URL dropped from the login redirect).
- **T2 C32** · injected defect: five injections at :171, :228, :238, :267 and :97 (reviewer confirmed :97 and :267 with `sed`); one at a time; each reverted with a `cmp` check and a read-back; scoped `--filter` runs; peer T3 touched client files only.
- **T3 C2, C4, C5, C8, C9, C10, C12, C13, C14, C15, C16** · red step: Run 1 at exact startRef shows every new test red (both files failed to load on `Failed to resolve import`); Run 2 shows behavioural reds per criterion; criteria 4 and 6 had only the import-error red, and the report says so.
- **T3 C7, C17** · injected defect: injection (a) removed the approve-form hidden input at ConsentPage.tsx:141-143 only (not the identical text at :159-161) and the test went red.
- **T3 C10, C17** · injected defect: injection (b) at ConsentPage.tsx:155 (an onSubmit assigning `window.location.href`) made the no-assignment test red again; each revert `cmp` IDENTICAL against a snapshot in the implementer's own scratch.
- **T3 C6** · injected defect: injection (c), ConsentPage.tsx:45 `enabled: isAuthenticated` -> `true`, made the test red with "called 1 times".

Amended:

- **T2 C12** · met · amended A1 by E2: IntegrationTestFactory adds two host overrides, the antiforgery SecurePolicy relaxation (IntegrationTestFactory.cs:81) and the Client:BaseUrl pin (:58); the reviewer read both.

Every row lives in `reviews/T1.md`, `reviews/T2.md` and `reviews/T3.md`.

**Coverage** — as mapped at Gate 2 and checked at Gate 3 (no contract was amended): 13 definition-of-done rows met, and all 5 contract operations called, each prediction confirmed (`DenyConsentCommand`, `getConsentAntiforgeryToken` and `denyConsent` by new callers; `authorize` and `grantConsent` by callers present at 15a5790). A `called` row means something calls the operation, not that a user can reach it. Exceptions:

- **Item 14** · uncovered at Gate 2, D1 human check at Gate 3 · met, decided by human check H1 (with H2), both passed from the session worktree after E3 migrated the dev database
- **Item 15** · uncovered at Gate 2, D2 orchestrator · applied after approval: the backlog edit this gate's approval triggers

**Limits:** none — every verification command ran in the worktree (the three client commands, unrunnable at session setup, re-probed at c60ba72: test 152 passed, build exit 0, lint ran and exits 1 on pre-existing problems in files no task owns).

**Human checks** — Gate 1 listed none; H1 was added at Gate 2 (D1); H2 is added here, because T2's reviewer named the cross-site antiforgery cookie, which the test server cannot model. Run both from the session worktree, which `finish` removes once the pull request merges; the post-merge form replaces the worktree path with `C:\Users\dmarq\Development\Repos\dm-auth`.

Launch:

1. Real data: the API's Development profile reads `ConnectionStrings--DmAuth` from `kv-dmauth-dev`, so signing in, registering a client and Allow access write rows to the dev database. No migration runs at startup.
2. Terminal A: `dotnet run --project C:\Users\dmarq\Development\Repos\dm-auth\.claude-worktrees\20261202-0008-consent-flow-hardening\src\DMAuth.Web --launch-profile https` (API on `https://localhost:7259`, `Client:BaseUrl` = `http://localhost:5173`).
3. Terminal B (PowerShell): `$env:VITE_API_BASE_URL='https://localhost:7259'; npm --prefix C:\Users\dmarq\Development\Repos\dm-auth\.claude-worktrees\20261202-0008-consent-flow-hardening\src\DMAuth.Client run dev` — the SPA and the API then sit on separate origins, as in production.
4. Stop both servers (Ctrl+C) before you answer the approval: a running server holds the worktree folder open.

H1 — the `:146` and `:12` Verify steps (spec item 14):

1. Signed in at `http://localhost:5173`, register a client at `/clients/new` with redirect URI `https://example.com/callback` and scope `openid`; note its `client_id`. Sign out.
2. Open `https://localhost:7259/connect/authorize?client_id=<client_id>&redirect_uri=https%3A%2F%2Fexample.com%2Fcallback&response_type=code&scope=openid&state=s1&code_challenge=E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM&code_challenge_method=S256`. Pass: the browser lands on `http://localhost:5173/login?returnUrl=…`, and after signing in on `http://localhost:5173/consent?…` naming your client. Fail: a 404 at `https://localhost:7259/login`.
3. Open `http://localhost:5173/consent?client_id=<client_id>&redirect_uri=https://example.org/&scope=openid&state=s&code_challenge=E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM&code_challenge_method=S256` and click Deny. Pass: the browser does not reach example.org (the API answers 400 at `/connect/consent/deny`). Fail: example.org loads.

H2 — the antiforgery cookie on cross-origin form posts:

1. Repeat H1 step 2's authorize URL while signed in, and on the consent page click Deny. Pass: the address bar shows `https://example.com/callback?error=access_denied&state=s1`. Fail: a 400 from `https://localhost:7259/connect/consent/deny`.
2. Repeat it once more and click Allow access. Pass: the address bar shows `https://example.com/callback?code=…&state=s1`. Fail: a 400 from `https://localhost:7259/connect/consent`.

Results: H1 passed and H2 passed, both run from the session worktree with the launch commands above. The first launch failed reading `kv-dmauth-dev` (an expired Azure sign-in, renewed by the user); the second started without the `DataProtectionKeys` table, because migration `20260506171955_AddDataProtectionKeys` had never been applied to the dev database. E3 applied it with `dotnet ef database update --project <worktree>/src/DMAuth.Infrastructure --startup-project <worktree>/src/DMAuth.Web`, and the checks then passed.

Still open in `.sir/backlog.md`:

- **FE-003 deployed consent post** (asked by 20261123-0703-codebase-audit, the `[human check]` row "After the next deploy, check that the consent form posts to the API"): needs the deployed SPA and API, so it cannot be made from this worktree. After the next deploy: 1. sign in on the deployed SPA; 2. open `/consent?client_id=<registered client>&redirect_uri=<its registered redirect URI>&scope=openid&state=s&code_challenge=<43-char S256 challenge>&code_challenge_method=S256` directly; 3. click Allow. Pass: the redirect URI with `code=` and `state=s`, after a 302 from the API host. Fail: a 404 or 405 from the Static Web Apps host; after this session it can also fail with a 400 if the antiforgery cookie is not sent cross-site.

## 3. What ran

- **T1** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · d149d9e
- **T2** · sir-backend-engineer, then sir-reviewer · backend · opus / opus · 1 review · 0 rounds · 0 redispatches · c60ba72
- **T3** · sir-frontend-engineer, then sir-reviewer · frontend · opus / opus · 1 review · 0 rounds · 0 redispatches · 76ab67e

Also dispatched: sir-architect (decomposition, opus), and sir-git (init-session, commit-T1, commit-T3, commit-T2; haiku).

Change surface: `15a5790..c60ba72` (`git merge-base main fix/consent-flow-hardening` to the branch tip), 3 commits, 27 files changed, 1418 insertions, 36 deletions. `git diff 15a5790..c60ba72` gives the full diff. GitHub performs the merge after this gate, so there is no local merged tree to compare.

Amendments: 1.

- **A1** · manifest.json · by E2: T2 criterion 12 said IntegrationTestFactory "relaxes only the antiforgery cookie's SecurePolicy to SameAsRequest"; it now names both host overrides, that relaxation and the Client:BaseUrl pin to the empty string. This also closes T2's advisory on the pin at IntegrationTestFactory.cs:58.

## 4. Advisory findings

Correctness risks: 3

- `src/DMAuth.Application/Features/Auth/DenyConsent/DenyConsentValidator.cs:25`: the `.Must(id => id.StartsWith(prefix, …))` rule runs after `NotEmpty` with no cascade stop, so a null OAuthClientId throws NullReferenceException; GrantConsentValidator has the same pattern. Unreachable over HTTP (MVC's implicit `[Required]` returns 400); only a non-HTTP mediator caller reaches it.
- `src/DMAuth.Client/src/pages/ConsentPage.tsx:45`: the antiforgery query runs even when the OAuth params are invalid, because `enabled` depends only on `isAuthenticated`; disclosed by the implementer, and what criterion 5 asks for.
- `src/DMAuth.Client/src/pages/ConsentPage.tsx:42`: the query uses TanStack Query's default retry, so in production the error alert and the disabled-state message appear only after the retries have run; tests pass because `renderWithProviders.tsx:24` sets `retry: false`.

Session conduct: 2

- T2 criterion 28: its spec-time figure ("measured 401") does not match the actual status for an unknown code, 400 (existing test `ExchangeToken_WhenCodeNotFound_Returns400BadRequest`); the criterion asks only for "its error status".
- T3 criterion 5: the test at `ConsentPage.test.tsx:110-115` was edited after the red run and after the injections, and nothing re-demonstrated it red; the reviewer's reading is that it still goes red at base, not reproduced.

Test and CI concerns: 4, in `reviews/T1.md`, `reviews/T2.md` and `reviews/T3.md`.

## 5. Metrics

The session's interactions, Gate 3 and its closeout question among them:

- **userInteractions** · 4
- **escalationsRaised** · 3 (E1 asked inside Gate 1, E2 raised in implement, E3 raised inside this gate: the dev-database migration the human checks needed)
- **reviewRounds** · 0
