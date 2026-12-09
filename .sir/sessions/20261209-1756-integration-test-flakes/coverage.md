# Coverage

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| DoD1 Start-failure flake root-caused with forcing evidence | T1 (c1, c2) | covered | met: T1 c1, c2 met (reviews/T1.md) |
| DoD2 Fix in the fixture, assertions unchanged, fixture cannot invent the exception | T1 (c4, c5) | covered | met: T1 c4, c5 met (reviews/T1.md) |
| DoD3 Deterministic regression test 20/20 red then 20/20 green; start-failure classes 20 clean runs | T1 (c2, c3, c7) | covered | met: T1 c2, c3, c7 met (reviews/T1.md) |
| DoD4 Token-endpoint bounded reproduction; fix if found, honest report if not | T2 (c1-c5) | covered | met: T2 c1-c4 met, c5 not applicable because the cause was found (reviews/T2.md) |
| DoD5 10 consecutive clean full runs, 0 `ObjectDisposedException` | T3 (c1-c3) | covered | met: T3 c1-c3 met (reviews/T3.md) |
| DoD6 Backlog rows removed or rewritten at Gate 3 | orchestrator | uncovered: orchestrator's (no task has git or the backlog). Gate 2 D3: remove the 20261205-0132-client-registration-consistency row when T3 passes; remove the 20261202-1809-token-client-auth row only if T2 found and fixed a cause, otherwise rewrite it with this session's run counts and T2's candidates. Evidence: T3's 10 summary lines in reviews/T3.md, T2's outcome in reviews/T2.md | met: the Gate 3 backlog edit removed both rows (T3 passed; T2 found and fixed a cause), and `grep -c` over `.sir/backlog.md` for the two rows' opening words printed 0 (orchestrator's row) |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
