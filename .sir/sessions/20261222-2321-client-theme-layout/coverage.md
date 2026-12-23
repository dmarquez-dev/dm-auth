# Coverage

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| 1. No width cap; side-by-side panels | T2, T3, T4, T5, T7 | covered | met: T2 30/30, T3 15/15, T4 18/18, T5 44/44, T7 22/22 |
| 2. Theme defined once; no default-palette class | T1, T2, T3, T4, T5, T6, T7 | covered | met: T1 10/10, T2 30/30, T3 15/15, T4 18/18, T5 44/44, T6 29/29, T7 22/22 |
| 3. Fonts self-hosted, no `data:` font | T1, T7 | covered | met: T1 10/10, T7 22/22 |
| 4. Top header on signed-in pages | T2 | covered | met: T2 30/30 |
| 5. Dashboard board, states and overflow | T5 | covered | met: T5 44/44 |
| 6. Dashboard lines: entrance, inactive, hover | T2, T5 | covered | met: T2 30/30, T5 44/44 |
| 7. Dashboard revoke | T5 | covered | met: T5 44/44 |
| 8. Consent halves, request lines, status, no client ID | T6 | covered | met: T6 29/29 |
| 9. Allow holds 1 second, Deny does not | T6 | covered | met: T6 29/29 |
| 10. Hold survives second press, unmount, Back | T6 | covered | met: T6 29/29 |
| 11. Reduced motion | T1, T2, T5, T6 | covered | met: T1 10/10, T2 30/30, T5 44/44, T6 29/29 |
| 12. Sign in and create account | T2, T3 | covered | met: T2 30/30, T3 15/15 |
| 13. Stacking below 1000px, no sideways scroll at 390px | T2, T3, T4, T5, T6 | covered | met: T2 30/30, T3 15/15, T4 18/18, T5 44/44, T6 29/29 |
| 14. Contrast and focus outline | T1, T7 | covered | met: T1 10/10, T7 22/22 |
| 15. Failed client list | T3, T5 | covered | met: T3 15/15, T5 44/44. T5-40, added at Gate 3, covers the failed refresh over a cached empty list |
| 16. `errors.root` alerts | T3, T4, T7 | covered | met: T3 15/15, T4 18/18, T7 22/22 |
| 17. Input labels | T4 | covered | met: T4 18/18 |
| 18. One Spinner | T2, T6, T7 | covered | met: T2 30/30, T6 29/29, T7 22/22 |
| 19. Tab title and README | T1, T7 | covered | met: T1 10/10, T7 22/22 |
| 20. Playwright specs match | T7 | covered | met: T7 22/22. The Allow test failed 7 of 7 runs at Gate 3 and was fixed there; 18 of 18 pass on the live stack |
| 21. Lint, tests, build | T7 | covered | met: T7 22/22 |
| 22. Backlog rows removed | orchestrator: `.sir/backlog.md` is a session record | uncovered; orchestrator's (D3). Evidence: the diff of `.sir/backlog.md`, recorded in the Gate 3 report | met: the diff of `.sir/backlog.md` removes FE-007, FE-011, FE-019, FE-022 and FE-024, and CT-001 with them |
| 23. A person has seen the app | orchestrator: only a person can | uncovered; orchestrator's (D3). Evidence: the user's answers at Gate 3 on desktop width, phone width, a real Allow, a Deny and Back after each, plus the result of the 18 Playwright tests, recorded in the Gate 3 report | met: human checks H1 to H8, all passed by the user on the live stack from the worktree; Playwright there: 18 of 18 |
| 24. `/connected-apps` loads on the dev server | T1 | uncovered in the draft; became T1's (D2) | met: T1 10/10 |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| Theme tokens and classes (`theme.css`) | T1 | T2, T3, T4, T5, T6 | covered; applied | applied: `src/index.css`, used by every page and component; prediction confirmed |
| `Spinner` | T2 | T2, T6 | covered; called | called: `ConsentPage.tsx`; prediction confirmed |
| `SplitScreen` | T2 | T2, T6 | covered; called; amended, A6 (optional `hasWordmark`) | called: `ConsentPage.tsx`; prediction confirmed |
| `ConnectionLine` | T2 | T2, T5, T6 | covered; called | called: `ConnectionBoard.tsx`, `ConsentArt.tsx`; prediction confirmed |
| `cardToCirclePath` | T2 | T5 | covered; called | called: `ConnectionBoard.tsx`; prediction confirmed |
| `circleToCardPath` | T2 | T5 | covered; called | called: `ConnectionBoard.tsx`; prediction confirmed |
| `permissionPath` | T2 | T2, T6 | covered; called | called: `ConsentArt.tsx`; prediction confirmed |
| `ClientTable` | T2 | T3, T5 | covered; called; amended, A3 (row press, name link) | called: `ClientsPage.tsx`, `DashboardPage.tsx`; prediction confirmed |
| `prefersReducedMotion` | T2 | T5, T6 | covered; called | called: `DashboardPage.tsx`, `useConsentDecision.ts`; prediction confirmed |
| `apiErrorMessage` | T2 | T3, T4, T5 | covered; called | called: `ConnectedAppsPage.tsx`, `ClientDetailPage.tsx`, `DashboardPage.tsx`; prediction confirmed |
| `stubReducedMotion` | T2 | T5, T6 (tests) | covered; called | called (test seam): `DashboardPage.test.tsx`, `ConsentPage.test.tsx`; prediction confirmed |
| `setupFakeTimerUser` | T2 | T5, T6 (tests) | covered; called | called (test seam): `DashboardPage.test.tsx`, `ConsentPage.test.tsx`; prediction confirmed |
