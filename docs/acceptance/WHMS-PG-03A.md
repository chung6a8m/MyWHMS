# WHMS-PG-03A — Acceptance contract (entry)

**IN_PROGRESS / NOT_VERIFIED.** The following case groups are planned requirements, not executed checks. [Engineering](../engineering/WHMS-PG-03A.md) · [Plan](../superpowers/plans/2026-12-15-whms-pg03a-transactions.md) · [PG02 closeout](evidence/WHMS-PG-02-CLOSEOUT.md).

Before production code, freeze unique literal subassertion IDs, expected values/errors, owner and diagnostic selection per group in an independent oracle. No expected values generated from candidate observations. Counts derive from the frozen vector, not vice versa. Missing, failed, duplicate, unexpected, silently skipped or unexecuted required rows prevent aggregate PASS.

| Case | Required proof on real provider (unless specifically pure) |
|---|---|
| PG03A-01 | Active native owner, native endpoint sync/async completion and callbacks; stale predecessor and same-connection successor, unbound/closed/mismatched/unsupported isolation rejected before mutation; preserve PG02 lifecycle intent. |
| PG03A-02 | Deterministic canonical logical resource key across fresh processes; namespaces, integer/UUID/culture/Unicode encoding and parameterization; shared/exclusive actual acquisition and reentry. |
| PG03A-03 | Concurrent independent sessions, same-key contention, unrelated-key progress, shared/shared and shared/exclusive conflict, bounded timeout/cancellation, commit/rollback release, no session lock/setting leakage to pooled successor. Observe real wait or deterministic server barrier. |
| PG03A-04 | Two contenders for an absent logical balance, both commit orders and rollback/retry; one valid first-row result, no duplicate or lost update; independent persisted row/value checks. Fixture-owned relation only. |
| PG03A-05 | Reviewed lock-order call graph and real multi-resource opposite-input-order tests, sorted/deduplicated keys, mixed shared/exclusive and nested composition; forced deadlock separately, not a sleep-only test. |
| PG03A-06 | Successful savepoint, write then constraint failure, rollback/release, nested and repeated scope, inner/outer success/failure, caller unrelated writes and scope locks; independent persisted-state oracle and same owner usability only when recovery is valid. |
| PG03A-07 | Aborted transaction, rollback/release failure, cancellation/disconnect; primary error retained, secondary cleanup error recorded, no false success, owner rollback/disposal, no partial durable effect. |
| PG03A-08 | Structured SQLSTATE and constraint-specific mapping for forced real cases (busy/deadlock/serialization/unique/FK/CHECK/null/numeric/aborted/cancel); no blanket duplicate/busy mapping, preserve unclassified failures and SQL Server native/localized errors. |
| PG03A-09 | Deterministically forced retryable deadlock/serialization (as applicable to approved isolation), fresh owner, same operation ID and payload, authorization rechecked, bounded attempts/deadline, one complete effect or none; nonretryable errors and exhausted retry, no fragment retry or unknown-commit auto-replay. Fixture probe, not persistent business replay. |
| PG03A-10 | Exact PG02 seven-version and bounded capability admission; actual affected PG catalog/scope/UOM/numbering/permission/lifecycle regressions and denied unported services before DB; existing historical SQL Server migrations unchanged, actual selected current inventory/master-data/business regressions covering touched paths. |
| PG03A-11 | Source/artifact/profile/toolchain/provider, expected vector and independent state, raw logs/errors/SQLSTATE, attempt identities, lock observations, failure receipts, all owned database/process/scratch cleanup; separate local/focused/hosted/composite evidence. |
| PG03A-12 | Actual required hosted PG and SQL Server jobs, both existing matrices, reviewed delta/impact and complete composite; independent review fixes verified; Owner result acceptance separate. |

PG03A-04/09 probe state never authorizes real inventory schema or posting. Preserve PG02-11-B and earlier independent expected contracts. Forced faults must be on disposable targets. The exact stage, named check sets and executable cases are Task 1 deliverables. Record PG03A's actual test counts only after implementation. Keep later units and production NOT_VERIFIED.

Exit requires all applicable groups with actual evidence (or explicitly justified unaffected reuse for existing regressions), closed new ledger, correct CI/source identities, no actionable independent findings, and separate Owner acceptance. A focused diagnostic, pure classifier test, static source review or green unrelated CI is not the exit.
