# WHMS-PG-03A — Runtime admission and initial executable RED

**Current status:** PG03A/Locks admitted and focused Task 2 CI_VERIFIED at `073a728a1dfcf1c8e2b5644482e41b4608bf6910`; independent exit review and Owner acceptance PENDING. Other PG03A selections remain withheld. Earlier design statements below are historical Task 1 context. Based on source `293a88b85a1fb95b9a5654cb095e5c4d7d3301f0` and [source audit](WHMS-PG-03A-SOURCE-AUDIT.md). Preserve historical PG02 evidence and current runtime selection semantics.

## Closed stage and selections

| Adapter/fixture stage | Check set | Exact ledger and admission |
|---|---|---|
| PG01 | Full | Existing 140 rows, unchanged. |
| PG02 | Schema, Names, Catalog, Uom, Scope, Http, Browser, Full | Existing closed selection, 591 Full, unchanged. Baseline required exactly for Schema/Full. |
| PG03A | Locks | 38 rows PG03A-01–05; FOCUSED_PASS observed at the tested Task 2 SHA. |
| PG03A (future) | Savepoints | 14 rows PG03A-06/07; Task 3 only after real fixture. |
| PG03A (future) | ErrorsRetry | 21 rows PG03A-08/09; Task 4 only after real fixture. |
| PG03A (future) | Regression | 9 rows PG03A-10/11; Task 5 after source/artifact and affected PG02 regressions integrated. |
| PG03A (future) | Full | Exact 82 rows partitioned by the four preceding selections; all must have real implementation. No historical baseline solely for primitive probe; when PG02 Full/Schema selected use existing qualified independent baseline route. |
| External coordinator only | Hosted | 9 PG03A-12 obligations; never runtime CLI selection. |

Keep explicit closed string stage/check-set parsing: numeric/case variants, unknown/missing/duplicate flags, arbitrary case filters, disallowed pairings and Hosted reject before connections/report creation. Do not add PG03A rows to CatalogContract or alias PG02. Absent implementation rejects even if its expected rows are known. Full withheld until four real diagnostic owners/receipts exist. Focused result FOCUSED_PASS / QualificationEligible=false / CompositeQualificationEligible=false, with OutstandingFull; Full proves only 82 fixture rows, nine hosted obligations remain external.

## Artifact and execution contract

Extend the existing artifact preflight: disjoint plain paths, source/manifest/fixture hash, pinned Default profile, execution identity, scratch token. Reuse one current publication per effective input set. Server 18.7, Npgsql 10.0.3, exact pinned runtime/toolchain. Numeric loopback disposable-server guard, explicit stage-specific owned DB purposes and generated names, finite watchdog and independent cleanup deadline. Validate stage/set/purpose before side effects. Preserve PG02 before-DB capability and seven-version schema; independent primitive scratch relations are not application migrations.

New PG03A receipt schema (whms-pg03a-fixture-v1 proposed), actual stage/set/source/artifact, raw SQLSTATE/constraint, original primary and secondary cleanup failures, exact required/checked/outstanding rows, owner and server wait facts. Use Receipt.Validate to reject missing/failed/duplicate/unexpected; reference vectors never observations. Bind actual DB/process ownership and raw hashes. Full plus hosted composite accounts for all nine external obligations at identified SHA(s) and independent impact dispositions; separate PG02 qualification.

## Initial executable RED — Task 1 only

Desired behavior: actual lock primitive on live ReadCommitted BusinessUnitOfWork acquires deterministic bigint advisory lock (Inventory:Balance:1:23 = -319624917357159075) visible from independent session until rollback. Legacy source blob `8bb5db5479c93234c8f98e1dac0c3cf0a36957f7` sends SQL Server DECLARE/sp_getapplock; predicted PostgreSQL 42601, not a missing column artificially thrown by test. Record actual exception chain, backend identity, expected/observed advisory lock counts, owner disposal and owned DB removal. Child returns 1 for exact observed baseline RED, 0 for unexpected green, 2 for admission/infra/other SQL/cleanup failure. Selector rejection, synthetic failure, arbitrary nonzero or compile failure is not RED.

[PG03AInitialRed.cs](../../tests/postgres/PG03AInitialRed.cs) uses separate child and ownership-only receipt. Test-side reflection calls actual internal legacy method in verified assembly; no production reflection. Temporary explicit `-PG03AInitialRed` switch on existing PG02 Full adapter pins unchanged lock blob and exact fixture/app source SHA; run after qualified current/baseline publications and pure probes. Reuse existing disposable guard; separate observer, rollback, cleanup. Outer adapter checks child exit/state/SHA/hash/server/driver/cleanup; retains child JSON, ownership JSON and streams in always-uploaded runtime-full artifact. Ordinary PG02 Full follows with 591 rows. Temporary switch is mandatory for this draft Task 1 candidate; remove CI invocation switch at Task 2's first implementation commit after retaining actual RED artifact. No permanent branch-based bypass and no silently ignoring a mismatch.

Exact future PG03A runtime CLI is intentionally not yet implemented. Existing PG03A rejection remains; review actual RED and source scan before admitting real Locks selection and executing all 38 rows. This is design and initial test source, not evidence of actual failure yet.

## Source scan and impact

Hosted adapter captures read-only git grep of direct textual transaction/exception references under Modules/Initialization at exact checked-out source; review raw output against audit for missed paths. Not a compiler-proven call graph. Existing six required CI jobs remain required; both SQL current suites still EXECUTE. Living historical-base selection updated against actual changed paths. Before application primitives/shared harness changes materialize reviewed PG03A impact plan against actual candidate and original evidence SHAs, preserve PG02 Full/HTTP/Browser and both existing OS matrices, historical migrations and new focused PG03A receipts. No affected gate waiver, no Owner acceptance or production activation.

## Task 1 tested baseline and Task 2 entry constraints

Actual initial RED and six hosted jobs verified at `3807d7eb767186897027c14d5769156dc1b06c90`; [raw reconciliation](../acceptance/evidence/WHMS-PG-03A-TASK1-HOSTED-REVIEW.md). Separate exit approval still required; the switch remains on Task 1 until the next implementation commit. The following are proposed engineering design choices for the reviewed Task 2 implementation, not new business policies or code:

- Add a narrow owner-bound lock entry taking IUnitOfWork (and cancellation for PostgreSQL). Use BusinessUnitOfWork.RequireActiveConnection first, then validate actual provider/dialect and both driver/server ReadCommitted. Keep legacy SQL Server connection-only call sites and SQL command behavior untouched for still-blocked consumers; reject unsupported provider use of that legacy path rather than silently promote a connection into an owner. No native endpoint retry.
- Bind signed Int64 key as a typed parameter to pg_advisory_xact_lock / pg_advisory_xact_lock_shared. Preserve exact UTF-8/NUL domain and 22 reference vectors; ensure the 35 existing call sites and ten operation-key indirections stay behind the closed PostgreSQL capability. Do not claim all workflows ported merely because the primitive exists.
- Retain finite 10-second lock budget; evaluate transaction-local lock_timeout in a private uniquely scoped savepoint. Preserve the prior value on success and release the savepoint (transaction lock remains until owner completion); on SQL failure/cancellation roll back only the private scope, restore prior setting, retain original exception and separately report secondary recovery failure. If recovery is unproven, force owner failure/rollback, never continue an aborted transaction. No session lock or persistent session setting. Do not turn arbitrary 55P03 into a generic transient retry; Task 4 owns mapping.
- Execute actual Locks 38-row closed selection only after the required test implementations are present. Observe independent server wait/barriers, not sleeps; first-row probe uses fixture-owned relation and both commit/rollback orders. Preserve unknown-commit prohibition, capability/PG02 schema and historical SQL Server source.

## Task 2 implementation candidate — closed Locks selection

The initial RED and 73-row partial diagnostic remain historical evidence at their original SHAs. Current source admits only `-Stage PG03A -CheckSet Locks -DisposableServer` on exact current source/fixture SHA (no baseline arguments). Fixture parser, ArtifactPlan and Receipt validate the same closed pair; all other PG03A selections and PG02/Locks reject. PG03A Full remains withheld. The separate `whms-pg03a-fixture-v1` / `whms-pg03a-adapter-v1` receipts bind the 38 frozen rows to a source-authored explicit map of 98 named observations, require actual native and child-process evidence, exact required and checked vectors, no failed/duplicate/unexpected rows, provider identity and owned cleanup. No synthetic rows count as runtime. A successful focused execution leaves 44 fixture and 9 external obligations outstanding and is ineligible for Full/composite qualification. The PG02 Full/Http/Browser and SQL Server regressions remain independent required executions using existing CI jobs; the Locks step uses the same current publication, no separate baseline. No PG03A result is claimed until actual hosted receipts are inspected.

## Task 2 hosted qualification disposition

Actual [Task 2 evidence reconciliation](../acceptance/evidence/WHMS-PG-03A-TASK2-CANDIDATE.md#task-2-actual-hosted-qualification-and-coordinator-reconciliation--2026-12-15) establishes 38/38 formal Locks obligations and 98/98 underlying observations at `073a728a1dfcf1c8e2b5644482e41b4608bf6910`, with six required jobs and separate affected PG02/SQL Server regressions. Locks remains ineligible for Full/composite. Independent Task 2 exit review and Owner acceptance remain pending. No new stage or consumer capability is admitted by this documentation follow-up.
