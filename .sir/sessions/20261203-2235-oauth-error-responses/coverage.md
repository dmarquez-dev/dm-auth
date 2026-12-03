# Coverage

| Item | Covering task | Gate 2 | End state |
|---|---|---|---|
| 1. Revoke answers 401 `invalid_client` / 400 `invalid_request`, Basic challenge rule kept, wrong-secret case exact | T2 (criteria 1-7) | covered | met (T2 criteria 1-7 met, reviews/T2.md) |
| 2. Validation failures at token and revoke answer 400 `invalid_request` with `error_description`; 42-character `code_verifier` case | T2 (criteria 8-12, 17-20) | covered | met (T2 criteria 8-12 and 17-20 met, reviews/T2.md) |
| 3. Every other endpoint keeps the middleware body; middleware unchanged | T2 (criteria 13-15) | covered | met (T2 criteria 13-15 met, reviews/T2.md) |
| 4. Eight validators: null or empty client id gives one `NotEmptyValidator` failure, no exception; prefix rule kept | T1 (criteria 1-8, 10, 11) | covered | met (T1 criteria 1-8, 10 and 11 met, reviews/T1.md) |
| 5. Every behaviour change shown red at startRef | T1 (criterion 9), T2 (criterion 16) | covered | met (T1 criterion 9 and T2 criterion 16 met, reviews/T1.md, reviews/T2.md) |
| 6. Build 0 warnings and 0 errors; both suites 0 failed | T1 (criteria 12-14), T2 (criteria 23-25) | covered | met (T1 criteria 12-14 and T2 criteria 23-25 met, reviewer-reproduced) |
| 7. Backlog rows 150, 151, 139 and 144 removed from `.sir/backlog.md` | orchestrator | uncovered: the orchestrator's (Gate 2 D2); evidence: `git diff` of `.sir/backlog.md` on the Gate 3 records commit showing the four rows removed, rows named by session and words | applied after approval |

| Operation | Implementing task | Consuming task | Gate 2 | End state |
|---|---|---|---|---|
| §1 client-id rule guarantee (eight validators, single `'Client Id' must not be empty.` message) | T1 | T2 | covered | applied: a rule, not a callable operation; `git grep -n 'Cascade(CascadeMode.Stop)' 6c33dde -- src` prints 8 lines, one per validator (0 at `77a42e7`), and T2's RotateTokenTests and RevokeTokenTests assert the single message over HTTP |

§2.3 and §2.4 are a response specification, not operations (Gate 2 D1): T2's criteria 1-14 pin every row over HTTP.
