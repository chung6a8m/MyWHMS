# WHMS-UX-01 — Owner-accepted closeout
**CLOSED (LOCAL VERIFIED / OWNER ACCEPTED) — 2026-12-09.**

## Authorization and Git provenance

- [PR #28](https://github.com/chung6a8m/MyWHMS/pull/28), reviewed and reported qualification candidate `86a9fe4fbcc3189f37b9620efb51726be8035bdb`; characterization base `f5d4e8a55e888a1eee55fad20a582a969c022942`.
- On 2026-12-09 the Owner explicitly accepted the reported local evidence and independent review round 2, authorized merge at that exact HEAD, and requested Main CI confirmation and closeout with raw-evidence limitations preserved.
- Merge commit [`4f5e2e31dc8eedb1b2a50f8567c441bc838e746f`](https://github.com/chung6a8m/MyWHMS/commit/4f5e2e31dc8eedb1b2a50f8567c441bc838e746f). The reviewer independently confirmed the candidate and merge have identical Git tree `e657ae014ef772df81fd98d0aebaaf91df4db9f4`; the merge parents are the characterization base and reviewed candidate.
- [Round 1](https://github.com/chung6a8m/MyWHMS/pull/28#pullrequestreview-6254550264) · [Round 2](https://github.com/chung6a8m/MyWHMS/pull/28#pullrequestreview-6255366521). Round 2 independent static review: PASS, all three actionable findings fixed, no new actionable findings within reviewed delta.

| Finding | Final disposition |
|---|---|
| F28-SCOPE (P2) | FIXED — selected Purchase/Sales Return source WarehouseId follows changes and clearance; recovery validates current scope without replacing unsaved lines. |
| F28-PROVENANCE (P2) | FIXED — expected candidate SHA, pinned baseline runtime, manifest-backed publish copy, committed fixture export and retained success/failure receipt. |
| F28-SCOPE-REFRESH (P3) | FIXED — current warehouse IDs and names refresh choices for grant/revoke/restore; authorized selections survive; Adjustment/Scrapping uses relevant fields and refreshed choices for new lines. |

## Owner-accepted local evidence

The [final PR description](https://github.com/chung6a8m/MyWHMS/pull/28) reports the following at `86a9fe4fbcc3189f37b9620efb51726be8035bdb`. Counts are different evidence units, not additive. The initial candidate reported SES-01–12 observed PASS; final candidate remediation and qualification are accepted on the reported evidence basis.

| Reported evidence | Result |
|---|---|
| Chrome/HTTP/LocalDB checks | 19 PASS, including 4 F28 scope cases |
| Session unit checks | 5 PASS |
| Pre-SQL provenance rejection cases | 8 PASS |
| Candidate HTTP / default rate limiter and pinned characterization baseline HTTP | PASS |
| Locked restore, build, TypeScript, publish, runtime smoke | PASS |
| Inherited WHMS-06A qualification | PASS on same publish, including Inventory, Golden Business Scenario, durable replay, master data, business Chrome suites, foundation, source inventory and vendor integrity |
| Publish inventory | 567 files reported checked against manifest |
| SQL scope snapshots | 11 reported byte-identical |
| Old-publish comparison | Same current fixture reportedly fails first grant-addition assertion on previous implementation and passes on current HEAD |

The final local evidence archive is `WHMS-UX-01-PR28-review-86a9fe4fbcc3.zip`, 57 entries reported, SHA-256 `83721e3034bbf9ebeac0437c21ff1e3786bb3ff64ab9452b13dc0cc1bf1bf4dc`. It reportedly includes old-version comparison, runtime/fixture identity receipts, structured Chrome and regression results and SQL log. The round-1 report (historical, not a substitute for final evidence) cited `WHMS-UX-01-5e8dea9dddf1.zip`, 97 entries, SHA-256 `cfd7c8017b729bbe068fb7f4b38b62eaebe6849fac7c5f84b173c04a7eabc9d4`.

The reviewer did **not** obtain, inspect or rehash the laptop-only raw ZIPs, independently rerun Windows/Chrome/LocalDB qualification, or independently validate every raw assertion. The reported independent verifier's manifest/snapshot checks and old-version sensitivity comparison are reported evidence, not independent execution by this reviewer. The old-publish comparison does not establish individual mutation sensitivity for every assertion. Owner expressly accepted these limitations. No claim of independent raw evidence verification.

## Hosted CI (separate evidence tier)

PR CI at candidate HEAD: 4/4 jobs PASS — [runtime run 48238107168](https://github.com/chung6a8m/MyWHMS/actions/runs/48238107168), [source verification run 48238107179](https://github.com/chung6a8m/MyWHMS/actions/runs/48238107179).

Main CI at merge commit `4f5e2e31dc8eedb1b2a50f8567c441bc838e746f`: **PASS — 4/4 hosted jobs**. Both runs are independently checked as push events on main, anchored to that SHA.

| Workflow / job | Conclusion at closeout check |
|---|---|
| Build and runtime (ubuntu-24.04) | PASS |
| Build and runtime (windows-2025) | PASS |
| Verify source (ubuntu-latest) | PASS |
| Verify source (windows-latest) | PASS |

[Main runtime run 48247739387](https://github.com/chung6a8m/MyWHMS/actions/runs/48247739387) · [Main source run 48247739307](https://github.com/chung6a8m/MyWHMS/actions/runs/48247739307).
The reviewer checked the hosted job conclusions and exact checkout revision in completed source-verification and Ubuntu runtime job logs; hosted artifact metadata is supplemental. The hosted workflows exercise source verification, build/publish and foundation SQL smoke (including applicable 00C practice), not the complete session/Chrome qualification. Raw hosted artifact archives were not independently unpacked. No full-session main-runtime rerun claim.

## Acceptance and regression boundary

- WHMS-UX-01: **CLOSED (LOCAL VERIFIED / OWNER ACCEPTED)**.
- G-SESSION-UX: **PASS (LOCAL VERIFIED / OWNER ACCEPTED)** for the scoped [SES-01 through SES-12](../WHMS-UX-01.md) contract. Native 30-minute sliding ticket, same-account recovery, draft retention, current functional and warehouse permissions, cross-tab isolation, no automatic mutation replay and durable stock outcome reconciliation remain regression requirements.
- Draft preservation is in-memory only: refresh, closing the tab or browser failure can lose unsaved content. Ordinary ambiguous saves without durable operation identity still require checking persisted state before retrying. Do not treat the gate as persistent unsaved-data recovery or production qualification.
- Prior business gates and WHMS-DEV-01 retain their own evidence and status. G-DEPLOY remains NOT_VERIFIED; no production deployment, capacity or go-live authorization.
- Production roadmap unchanged: WHMS-06B.1 — Production Runtime Foundations remains the next planned production increment.
- This closeout records the verified merge-commit CI, not a CI result at the later documentation-only commit. No workflow or branch-protection changes.
