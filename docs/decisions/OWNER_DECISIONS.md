# Owner decisions — initial approval 2026-12-06

These decisions were explicitly selected by the owner in the architecture interview. Detailed implementation defaults elsewhere remain proposals until validated; changes to approved scope require owner approval.

| ID | Approved selection |
|---|---|
| OWN-WHMS-01 | A — Single-company, multi-warehouse |
| OWN-WHMS-02 | B — Functional parity + Correctness improvements |
| OWN-WHMS-03 | A — Fresh database |
| OWN-WHMS-04 | B — Stock Ledger + Transactional Stock Balance |
| OWN-WHMS-05.1 | B — Configurable negative stock |
| OWN-WHMS-05.2 | B — Reserve on confirmation |
| OWN-WHMS-06.1 | B — Standard document lifecycle |
| OWN-WHMS-06.2 | C — Combined correction methods |
| OWN-WHMS-07 | B — Serenity Permissions + Warehouse Scope |
| OWN-WHMS-08.1 | B — Moving Weighted Average |
| OWN-WHMS-08.2 | B — Warehouse-level costing |
| OWN-WHMS-08.3 | A — WMS only |
| OWN-WHMS-09.1 | B — Vietnamese + English |
| OWN-WHMS-09.2 | B — Configurable base currency |
| OWN-WHMS-09.3 | B — High-precision storage + Configurable display |
| OWN-WHMS-09.4 | B — Multiple UOM with base unit |
| OWN-WHMS-09.5 | B — UTC + Business Date |
| OWN-WHMS-10.1 | A — Committed snapshots |
| OWN-WHMS-10.2 | B — Controlled upgrades |
| OWN-WHMS-10.3 | B — Minimal patches as last resort |
| OWN-WHMS-10.4 | A — MIT for MyWHMS original source |
| OWN-WHMS-10.5 | B — Incremental skills |
| OWN-WHMS-11.1 | C — Hybrid development database |
| OWN-WHMS-11.2 | B — Business assurance |
| OWN-WHMS-11.3 | C — Tiered parallel CI |
| OWN-WHMS-11.4 | B — Evidence-based incremental closeout |
| OWN-WHMS-11.5 | B — Linux native |
| OWN-WHMS-11.6 | A — Application-first |
| OWN-WHMS-DEV02-01 | One current exact .NET 10 toolchain for preproduction candidate and selected historical-source builds; approved 2026-12-09 |

Original requirements: primary repo chung6a8m/MyWHMS; committed read-only upstream references; bootstrap exactly Serene.Templates 10.12.1 using dotnet CLI, root MyWHMS.slnx and src/MyWHMS.Web; native Serenity patterns; reusable Codex skills. The selected enhancements (reservation, costing, scope, UOM, localization, configurable negative stock) are explicitly in scope even if absent upstream. No tenant isolation, external accounting or legacy data migration.

## WHMS-00A scope amendment approved 2026-12-07

The Owner reaffirmed OWN-WHMS-10.4 (MIT for original MyWHMS source). For WHMS-00A, OWN-WHMS-10.1 requires a committed Serenity snapshot and local-only pinned references for Serenity Docs and Indotalent WHMS. The public repository records how to obtain and verify both local references. Their contents and Git links stay outside the public tree, builds and release packages. Indotalent public snapshot and public redistribution clearance are outside the approved scope. Public redistribution would require a separate scope decision and rights review. See [G-VENDOR](../acceptance/ACCEPTANCE_GATES.md).

## WHMS-02A inventory eligibility approved 2026-12-07

Only physical products can post into inventory. The first committed ledger entry freezes `Product.Physical`, including when the balance later reaches zero. The Owner also considered allowing edits after depletion and treating the flag as classification only. Freezing the flag keeps stock eligibility stable for reconciliation and later correction. Products without inventory history retain editable eligibility. A rolled-back first post leaves eligibility editable.

The Owner authorized sequential WHMS-02A through WHMS-02D closeouts and merges using laptop verification. Each increment has its own pull request. Hosted CI need not finish before merge. Record actual local evidence for each closeout.

## WHMS-02B negative stock and reservation approved 2026-12-07

**Q-04.** Default deny. A warehouse/product setting overrides the warehouse default. Only a reasoned negative adjustment with separate permission may create or deepen a deficit, and only when no stock is reserved. A change to deny applies to subsequent depletion. A receipt can still improve or clear a deficit. Broader outbound eligibility was considered and deferred.

**Q-05.** Confirm a sales order only when its full requested base quantity is available across all lines. Reject the entire confirmation on shortage and keep the order in Draft. Delivery consumes the originating line's reservation, including for partial delivery. Close and cancel release only the unfulfilled remainder. Partial allocation and a backorder queue were considered and deferred.

## WHMS-02C valuation, dates and precision approved 2026-12-07

**Q-06.** Value stock at moving weighted average per warehouse/product. For negative stock, use the current positive-stock average when crossing zero and the last valid positive-stock average for further depletion with no current positive stock. An explicit zero price is a valid basis. Reject a deficit with no basis. Cover the oldest deficits first and record the difference between provisional and incoming value as a linked value-only entry. Linked returns use the original transaction value and reject invalid stock valuation or material residual at zero. Transfer into an open deficit is deferred to Q-09. Alternatives considered included an independent provisional price and revaluation of previous entries.

**Q-07.** Derive posting business date from trusted server UTC and the company time zone, separately from the document date. Freeze the time zone at first inventory history. Value in serialized posting order. Corrections post on the current business date. Replay preserves the recorded date; manual date override and retroactive revaluation were deferred.

**Q-08.** Use `decimal(19,6)` quantity, price and unit cost, `decimal(19,9)` conversion factor, `decimal(28,6)` signed value and `decimal(9,6)` tax rate. Calculate exactly until the persisted monetary rounding boundary, then round to six decimal places with midpoint-to-even. Full depletion at moving average uses the exact remaining value. For future PO/SO, use tax-exclusive line amounts rounded to six places, one rate on the subtotal, and round the tax once. Freeze the applied rate at confirmation. Exclude this tax from inventory acquisition price. Display rounding does not alter storage. Finer display-specific storage and per-line tax allocation were considered and deferred.

## WHMS-02D shared reversal approved 2026-12-07

**Q-10.** Compensate a posted operation in full at most once. Reverse effective dependents before their parent. Permit reversal only when the original remains the latest effective valuation on every affected warehouse/product. Reject a reversal that recreates a deficit. Reject reversal of a delivery whose originating sales order can no longer restore its reservation or has closed or been cancelled. Corrections keep the original posted facts and use the current posting business date. Revaluing later movements or reopening deficits to accommodate a reversal were considered and deferred. Workflow-specific dependency rules and stock-count freeze remain subject to their own entry decisions.

## WHMS-03A purchase receipt allocation approved 2026-12-07

**Q-12 — B, Cumulative Line Allocation.** The Owner selected cumulative allocation of partial receipts, no true-up on intentional short close, and reversal of effective receipts of the same PO line in reverse posting order while retaining every applicable Q-10 guard. The amount of a posted receipt allocation is the six-place midpoint-to-even rounded exact cumulative received amount for that PO line after the allocation minus the sum of its previously effective posted acquisition amounts. At full fulfillment the sum equals the frozen tax-exclusive PO line extension. Keep frozen price/UOM facts and the authoritative posted amount; the rounded descriptive base-unit cost does not determine that amount.

Short close leaves existing acquisition amounts and stock unchanged and closes only the unfulfilled quantity. Do not allocate unreceived amounts or rounding remainder into prior receipts. Reversal compensates original signed quantity and amount, only newest-effective-first on each affected PO line (across warehouses where allowed), and satisfies Q-10 whole-operation, dependent-first, latest-effective stock valuation and no-deficit safeguards, with no relaxation of other lifecycle rules. Independent per-receipt rounding (A), short-close true-up and out-of-order reallocation were not selected. See [Q-12 decision record](Q-12-PURCHASE-RECEIPT-ROUNDING.md), [purchase receipt contract](../domain/PURCHASE_RECEIPT_ENTRY.md) and [WHMS-03A entry acceptance](../acceptance/WHMS-03A-ENTRY.md). Approval is a policy decision, not implementation or test acceptance.

### WHMS-03A workflow scope approved 2026-12-07

Each purchase order and its receipts use the same warehouse. A PO with effective receipt history can be closed, including when partly fulfilled, and cannot be cancelled. Cancel is available when there are no effective receipts. Cancel every Draft or Confirmed receipt first. Closing or cancelling preserves history and blocks new receipt postings and reversals. Authorized exact retries of previously committed commands and authorized reads remain available. Before closing or cancelling, an eligible receipt can be reversed under Q-10 and Q-12 even if the PO is fully fulfilled.

The Owner authorized separate WHMS-03A and WHMS-03B pull requests, executed in sequence in the existing checkout. Each requires laptop verification and closeout before merge. Hosted CI completion is outside this closeout basis.

## WHMS-03B sales and delivery workflow approved 2026-12-07

Each sales order and its deliveries use the same warehouse. Resolve every Draft or Confirmed delivery by cancelling it before closing or cancelling its sales order. Q-05 applies when either action ends an order with effective deliveries. The action preserves fulfillment and releases only the remaining reservation. While the order is open an eligible whole delivery can be reversed and restore its own reservations under Q-10. A closed or cancelled order blocks new deliveries, postings and reversals. Authorized reads and exact retries of committed commands remain available.

## WHMS-04A transfer approved 2026-12-07

**Q-09.** A transfer uses two stages, dispatch and full receipt. Dispatch removes stock at the source's moving average. The exact dispatched quantity and value remain attributable to that transfer in transit until receipt. Transit is unavailable for allocation. Receipt posts all lines at the destination at the exact dispatched value. Reject receipt into a destination product balance with an open deficit. Each transfer action requires its functional permission and scope at both warehouses, including reads, command inspection and retries.

**Transfer-specific Q-10.** Reverse a whole effective receipt before reversing its dispatch. Receipt reversal puts its exact original quantity and value back in transit. Dispatch reversal restores the source stock and ends the transfer. Apply all shared Q-10 guards. A rejected receipt leaves the dispatch in transit and available for a subsequent eligible receipt or dispatch reversal.

The Owner authorized separate PRs for WHMS-04A through WHMS-04C, in sequence in the existing checkout, with actual laptop evidence and closeout for each increment before merge. Hosted CI completion is outside this closeout basis.

## WHMS-04C stock count approved 2026-12-07

**Stock-count Q-10.** Capture counted quantities, frozen UOM, book stock and movement position at confirmation. Stock movements remain available during the count. If any counted warehouse/product has a committed movement after confirmation, reject the whole posting and recount from a new snapshot. An issue followed by compensation or an offsetting movement still makes the snapshot stale. Apply the existing reservation guards and whole-operation reversal rules to stock variances.

Reject confirmation for a counted item with negative on-hand stock until that deficit is resolved. Value a positive variance at the warehouse's current moving average when on-hand is positive. When on-hand is zero, require an explicit acquisition cost per base unit and allow zero. A count that matches the books completes with its audit and no stock movement. A fresh count corrects an audit-only count.

## WHMS-05A commercial returns approved 2026-12-07

A purchase or sales return references one effective posted receipt or delivery, including after the associated PO or SO ends. A return and its reversal change inventory quantity and valuation. The original order state, fulfillment and reservation stay as recorded. Derive the return warehouse and product from the original line. Enter the returned quantity in the source line's original UOM at its frozen conversion factor, or in its base UOM at factor 1.

Before reversing the source receipt or delivery, cancel every Draft or Confirmed return and reverse every effective posted return. Apply the existing Q-06 and Q-10 guards and the source workflow's existing reversal rules. [05A entry contract](../acceptance/WHMS-05A-ENTRY.md)

The Owner authorized separate WHMS-05A through WHMS-05C pull requests and merges in roadmap order from the existing checkout, each after a local verification closeout. Hosted CI completion is outside this closeout basis.

## WHMS-05C Todo placement approved 2026-12-07

Todo lists and their items are private to the signed-in account that owns them. Use the native Serene account and session identity. [WHMS-05C entry contract](../acceptance/WHMS-05C-ENTRY.md)

## WHMS-06B production readiness approved 2026-12-08

The Owner selected all 12 Q-11 options: 11.1 A — Single VPS / Colocated; 11.2 B — Modern LTS Baseline; 11.3 D — Application budget-first; 11.4 B — Versioned Releases + Atomic Switch; 11.5 B — Caddy + Automatic HTTPS; 11.6 B — Native Hardened; 11.7 B — Balanced Business Recovery; 11.8 B — Balanced Offsite Backup; 11.9 B — Controlled Maintenance & Compatibility-aware Rollback; 11.10 B — Lightweight Proactive Monitoring; 11.11 B — Resource-aware Security / Optional Antivirus; 11.12 B — Hybrid Evidence-based Qualification.

[Q-11 ADR](Q-11-PRODUCTION-READINESS.md) is authoritative for the selected policies, recovery objectives, resource budget and open environment inputs. The Owner authorized this design documentation commit. No implementation PR merge, infrastructure procurement, live deployment or go-live is authorized by implication. G-DEPLOY remains NOT_VERIFIED.

## WHMS-DEV-02 local development efficiency approved 2026-12-09

The Owner authorized synchronization of the shared testing, development and agent guidance with the Impact-based Incremental Requalification already accepted in [WHMS-MAINT-01](../acceptance/evidence/WHMS-MAINT-01-CLOSEOUT.md), and creation/commit of the DEV-02 engineering documents and roadmap. Affected checks run on the candidate; unaffected evidence may contribute to the aggregate acceptance record only with a reviewed complete delta and appropriate provenance, preserving its original tested SHA and limitations. This is not a standing waiver of applicable gates or required CI.

**OWN-WHMS-DEV02-01.** DEV-02 need not retain each historical source's own SDK/runtime. The preproduction `net10.0` workflow uses one current approved exact toolchain, initially SDK 10.0.405 and both shared frameworks 10.0.16, with roll-forward disabled. Selected historical sources may be rebuilt through an explicit, recorded pin overlay; original source and evidence identities remain intact. Cache identity and trial recovery must account for the effective toolchain, and incompatible existing binaries cannot be relabeled or patched in place. See the [decision, alternatives and transition requirements](DEV-02-SINGLE-TOOLCHAIN.md).

This supersedes MAINT-01's historical-toolchain retention as a forward development support requirement. It preserves MAINT-01's actual accepted executions and the WHMS-06B production qualification boundary. At this 2026-12-09 design approval, [DEV-02A/B/C](../roadmap/WHMS-DEV-02-ROADMAP.md) implementation was PLANNED and G-DEV-EFFICIENCY was NOT_VERIFIED. The separate [2026-12-10 aggregate closeout](../acceptance/evidence/WHMS-DEV-02C-CLOSEOUT.md#whms-dev-02-aggregate-closeout--g-dev-efficiency) now records CLOSED, 20/20 scoped cases and G-DEV-EFFICIENCY PASS (LOCAL VERIFIED / OWNER ACCEPTED). The design approval itself remains distinct from that later acceptance and from merge authorization.

## WHMS-DEV-03 laptop workflow approved 2026-12-10

The Owner accepted three execution modes, one heavy-work coordinator across agents, reuse of working state and selected artifacts, impact-triggered historical/build qualification, and retirement of reproducible intermediate outputs after retaining proof. [Dated decision](DEV-03-LAPTOP-WORKFLOW.md) · [Operating guide](../engineering/LAPTOP_WORKFLOW.md). DEV-03A implementation and laptop acceptance are separate; no fixed disk/write saving, automatic data deletion, change of upgrade support or production qualification is accepted by this policy approval. DEV-03B current-business/history separation remains planned.

## WHMS-DEV-03A implementation accepted and merge authorized 2026-12-10

On 2026-12-10 (UTC+07), the Owner explicitly accepted the reviewed DEV-03A results, authorized PR #34 to merge and requested main CI verification and a closeout preserving the SHA of every evidence stage. This is implementation acceptance of DEV03-A01–A05 within their documented scopes, including the reported retention increase and measurement limits. It is separate from the earlier workflow-policy approval. The reviewed head `a0956c26d7f0ca4a3ea4d7889568e3314ff5ac27` merged as `0c285c915c480b636eb8e0cbe95f34632415b918` with an identical Git tree; PR and main CI each passed 4/4 jobs at their respective SHAs. DEV-03A is **CLOSED (LOCAL VERIFIED / PR CI VERIFIED / MAIN CI VERIFIED / OWNER ACCEPTED)**. The [closeout](../acceptance/evidence/WHMS-DEV-03A-LAPTOP.md#owner-accepted-closeout) retains the original cloud/laptop identities, archive hash, separate CI links and limits. DEV-03B remains PLANNED; no SSD-endurance, full business or production qualification is accepted by this closure.

## WHMS-DEV-03B implementation requested 2026-12-10

The Owner requested continuation with DEV-03B after DEV-03A closeout. Implement current-business/history separation on an independent PR under the [bounded contract](../engineering/WHMS-DEV-03B.md), preserving supported old-application transitions, current business assertions and exact evidence identities. Native acceptance, merge authorization and any resource-saving conclusion remain separate. [Acceptance and laptop prompt](../acceptance/WHMS-DEV-03B.md).

## WHMS-DEV-03B implementation accepted and merge authorized 2026-12-10

On 2026-12-10 (UTC+07), the Owner explicitly accepted the reviewed DEV-03B result, authorized PR #35 to merge and requested main CI verification and closeout preserving each evidence SHA. DEV03-B01–B06 are accepted within their documented current-business scopes, including the reported retained logical growth and measurement limits. Reviewed PR `db363a75fc234195dc0c32d0148c232f304a14c3` merged as `3965ff87f9a80b60052ab1d50b5ea56588804ad6` with an identical Git tree; final PR CI passed 4/4 and separate main push CI is 4/4 PASS at the merge SHA. DEV-03B is **CLOSED (LOCAL VERIFIED / PR CI VERIFIED / MAIN CI VERIFIED / OWNER ACCEPTED)**. The [Owner-accepted closeout](../acceptance/evidence/WHMS-DEV-03B-LAPTOP.md#owner-accepted-closeout) retains native `db8c7270517fd04acbbbf60f932da7fc289e18dd`, all failed attempts and separate hosted identities. This acceptance does not supply new historical/full-business execution, a measured SSD-endurance benefit or production qualification. Earlier entries retain their original decision-stage status.

## WHMS-DEV-03C roadmap addition requested 2026-12-12

Decision `OWN-WHMS-DEV03-02`: the Owner requested adding the proposed laptop Release increment after reviewing the win-x64 / SelfContained=false analysis. Add **WHMS-DEV-03C — Laptop Windows x64 Release profile**, with explicit laptop selection and unchanged CI build/publish profile, workflow and arguments. Retain exact toolchain pins, locked source-specific dependencies, target-profile provenance, applicable local verification and measured resource accounting. [Dated decision](DEV-03C-LAPTOP-RELEASE-PROFILE.md) · [Contract](../engineering/WHMS-DEV-03C.md) · [Acceptance](../acceptance/WHMS-DEV-03C.md).

The Owner's follow-up on 2026-12-12 explicitly adds removal of `FluentMigrator.Runner.Firebird`, `FluentMigrator.Runner.MySql` and `FluentMigrator.Runner.Oracle` (currently 8.0.1). Apply the cleanup to the shared application, including both Default/CI and LaptopWinX64 outputs; remove their registrations and proven orphan transitives, regenerate both locks, and reject removed-provider selection before database work. Keep SqlServer/Postgres/SQLite runners, SQL Server migration behavior, historical migrations and retained dependency versions. This is the bounded exception to the original unchanged-dependency assumption, not a change to CI configuration.

This records the roadmap/design request and its added scope. Implementation is PLANNED and DEV03-C01–C09 are NOT_VERIFIED. No new profile execution, disk-saving result, implementation acceptance or merge authorization is implied. Existing DEV-02/03A/03B accepted results retain their original identities; application work can continue independently.

## PostgreSQL workstream approved 2026-12-13

**OWN-WHMS-PG-01.** On 2026-12-13 (UTC+07), the Owner accepted the PostgreSQL analysis/roadmap and requested implementation, commits and pushes on `v2`. Keep Serenity and one business model, continue SQL Server support, qualify PostgreSQL through CI-first execution and a fresh explicitly selected migration stream, preserve historical SQL Server migration source/IDs, and expose only verified PostgreSQL capabilities. The first business milestone is purchasing PO-to-receipt after master data and transaction/core inventory. [Dated decision](PG-01-POSTGRESQL-CI-FIRST.md) · [Contract](../engineering/WHMS-PG.md) · [PG-00–PG-06 roadmap](../roadmap/WHMS-PG-ROADMAP.md).

The full roadmap is authorized for implementation; the foundation plan is its first independently reviewable unit. At this approval, PG-00 documentation was a candidate, PG-01 was IN_PROGRESS, runtime/CI were NOT_VERIFIED, and PG-02–PG-06 were PLANNED. This approval does not accept unexecuted results, authorize merging into `main`, select a production database, authorize existing-data conversion or replace Q-11/WHMS-06B qualification. Earlier SQL Server closeouts and tested SHAs remain unchanged.

The separate [foundation implementation evidence](../acceptance/evidence/WHMS-PG-01-IMPLEMENTATION.md) now records PG-00 documentation/static review LOCAL_VERIFIED and PG-01 IMPLEMENTED_CANDIDATE / LOCAL_VERIFIED / CI_VERIFIED (140/140 local and hosted assertions; SQL Server 84/84 on each OS; five successful jobs). Task 4 documentation review is Approved; integrated FR-I1 review is resolved by the Approved scoped fix at `befccda`. Owner implementation acceptance of PG-00/01 remains NOT_RECORDED, and [PG-02](../acceptance/evidence/WHMS-PG-02-IMPLEMENTATION.md) is [CLOSED / OWNER_ACCEPTED](../acceptance/evidence/WHMS-PG-02-CLOSEOUT.md) (CI_VERIFIED at `40d41f9d`). PG-03A entry IN_PROGRESS / NOT_VERIFIED; PG-03B/C and PG-04–PG-06 remain PLANNED.

## PostgreSQL catalog-name equality approved 2026-12-13

**PG02-STRING-01.** The Owner explicitly selected case-insensitive, accent-sensitive catalog uniqueness, Unicode NFC equivalence, leading/trailing whitespace trimming for duplicate comparison, and preserved display spelling. [Dated decision and exact reply](PG02-STRING-01-CATALOG-NAMES.md). This closes the PG-02 policy question; it does not mark the dependent schema, API or CI implementation verified. Existing username/permission identity and historical SQL Server source/evidence remain unchanged.

## PG02-11-B · 2026-12-15

The Owner approved [native browser error accounting](PG02-11-B-NATIVE-CONSOLE.md) on v2. Preserve the exact native journeys and all raw evidence. Require zero page and JavaScript errors and prove every resource diagnostic against its actual native Save. Close Task 8 on successful verification and proceed to Task 9. PG02 implementation acceptance was separate at that decision; see the subsequent closeout below.

## PG-02 result acceptance · 2026-12-15 (UTC+07)

The Owner requested: “Trên nhánh v2: nghiệm thu PG-02, closeout và chuyển sang **PG-03A — Transaction, Lock và Error Behavior**.” Record PG-02 OWNER_ACCEPTED / CLOSED on `v2`, scoped to the independently reviewed hosted implementation and the [closeout evidence](../acceptance/evidence/WHMS-PG-02-CLOSEOUT.md). Begin PG-03A under the previously approved workstream; this is not acceptance of PG-03A results, PG-00/01 results as separate increments, a new business policy, main merge or production activation.
