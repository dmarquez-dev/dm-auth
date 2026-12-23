sir-sdlc 1.0.62 — Gate 3 report — Small

**Decisions needed:** none — both escalations were answered at Gate 1, and neither produced a deferred action reaching the backlog.

## 2. Acceptance criteria

Verdicts are `sir-reviewer`'s, in one round over T1. The full text of each criterion is in `session.json`.

- **C1** · met · reviewer-reproduced: a taken email or username shows the API's own sentence in the alert, with nothing under a field and no comparison of the message text. Both tests fail on the base page.
- **C2** · met · reviewer-reproduced: when the API names sign-up fields, the first message for each goes under its own field, with no alert.
- **C3** · met · reviewer-reproduced: any other sign-up failure shows the API's message in the alert, or today's fallback when there is none.
- **C4** · met · reviewer-reproduced: a new password without a digit or a special character is stopped in both forms, with the message under the field. The 8-character message is unchanged.
- **C5** · met · reviewer-reproduced: over all 65,536 UTF-16 units, the form refuses 0 characters that .NET accepts. Both forms share one definition.
- **C6** · met · reviewer-reproduced: a wrong current password still shows "Incorrect password."; other failures show the API's message, or today's fallback.
- **C7** · met: the cited search, also run over the new files, prints only `src/api/errorMessage.ts:6`, and the other forms keep their fallback texts.
- **C8** · met · reviewer-reproduced: the "Could not copy" alert goes when another copy starts and returns if that one fails.
- **C9** · met: `react.md:43-46,61` carries the required wording, and no other rule changed.
- **C10** · met · reviewer-reproduced: with the three pages put back to the base, 20 tests failed and 104 passed. The only assertion removed is the email sentence C1 changes.
- **C11** · met: 420 tests pass in 25 files, lint has 0 errors and 8 warnings, and the build passes. Before the change it was 370 tests in 24 files, with the same lint figures.
- **C12** · met: the full Playwright suite passed, 18 of 18, against the local API.

**Human check, this session: 1, as Gate 1 listed**

**H1: the create account page reads correctly.** The API and client are already running from this checkout. I stop them after you answer. The client was started with `npm --prefix src/DMAuth.Client run dev` and the API with `dotnet run --project src/DMAuth.Web --launch-profile https`.

1. Open `http://localhost:5173/register`, typing the `http://` in full, in a private window if you are signed in.
2. Fill in the form with any new email and username, and use `password!` for both passwords. Press **Create account**.
3. Pass: "Password must contain at least one digit" appears in red under the password field. Fail: a general error, or the message anywhere else.
4. Change both passwords to `Secure1!` and the username to `e2eshared`, which is taken. Press **Create account**.
5. Pass: a red alert above the button says "An account with this username already exists.", with nothing under the email field. Fail: any mention of the email.

I ran these same steps in Chromium against the real API, and both messages appeared as described.

**Human checks still open from earlier sessions: 5 backlog rows.** None concerns this change, and each row holds its full steps.

- 20261210-1908-azure-infra-bicep: the rest of the runbook walkthrough on vm-shared.
- 20261214-1744-vm-deploy-cicd: the GitHub and Azure setup observations for `CI/CD`.
- 20261215-2015-ci-cd-migrations: migrations applied by the `CI/CD` run and by `setup.ps1`.
- 20261216-1651-user-self-service: the deployed API and site show the version the run computed.
- 20261218-2331-aspnetcore-auto-publish: the first re-run of the package publish workflow.

## 3. What ran

- **T1** · sir-frontend-engineer, then sir-reviewer · frontend · opus / opus · 1 review · 0 rounds · commits after approval

**Change surface:** 310 insertions and 44 deletions across 7 tracked files, plus 71 lines in 2 new files, 381 insertions in all.

- New files, which a diff against `HEAD` cannot show: `src/DMAuth.Client/src/auth/passwordRules.ts` (26 lines) and `src/DMAuth.Client/src/auth/passwordRules.test.ts` (45 lines). Gate 1 did not list them. They hold the password rules once, for both forms.
- Stat: `git diff --stat HEAD -- src/DMAuth.Client .sir/disciplines/react.md`. The same command without `--stat` shows the full diff.
- GitHub performs the merge, so there is no local merge to compare.

**Backlog edits applied on approval**

- Remove three finished rows: `extractApiError` (20261123-0703-codebase-audit, FE-012), the 401 exception and the repeated copy failure (both 20261223-2006-client-failure-feedback). FE-012's own search still prints one line, `RegisterPage`'s read of the API's per-field errors. That read is now typed, which is what the row asked for.
- Extend the e-mail row (20261214-1744-vm-deploy-cicd) with your request: a "Forgot password?" link, a resend action beside "Not verified", single-use expiring links, the same answer whether or not an account exists, rate limits, and ending sessions and tokens after a reset.
- Correct one row's line number: FE-013 cites `react.md:61`, which this change moved to line 62.

## 4. Advisory findings

- **test and CI concerns: 1**
  - `src/DMAuth.Client/src/pages/RegisterPage.test.tsx:50`: one broken password rule can also fail unrelated later tests, probably because an unused mock answer stays queued. It makes a failure noisier and hides nothing.
- **cosmetics: 1**
  - `src/DMAuth.Client/src/auth/passwordRules.ts:3`: the comment says the patterns match what .NET accepts, but they also accept 27 rare characters it does not. The API's message still shows if it refuses one.
