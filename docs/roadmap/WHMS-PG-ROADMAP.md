# WHMS-PG roadmap

**Approved:** 2026-12-13 (UTC+07), [OWN-WHMS-PG-01](../decisions/PG-01-POSTGRESQL-CI-FIRST.md). The Owner authorized implementation of this workstream on `v2`; each increment keeps its own review and evidence. Merging into `main`, Owner acceptance of implementation results and production activation are separate. [Engineering contract](../engineering/WHMS-PG.md) · [Source map](../engineering/WHMS-PG-SOURCE-MAP.md).

## Increment boundaries

| Increment | Outcome and exit evidence | Depends | Current status |
|---|---|---|---|
| **WHMS-PG-00 — Contracts and inventory** | Dated decision, exact source baseline/count definitions, migration/runtime/test mapping, guard coverage ownership, type/naming/CI policy and named acceptance cases. [PG-00](../acceptance/WHMS-PG-00.md). | Owner-approved proposal; source `03f70f88` | LOCAL_VERIFIED; independent documentation/static review Approved; Owner implementation acceptance NOT_RECORDED |
| **WHMS-PG-01 — PostgreSQL foundation CI** | Registered driver, rejected mismatches, explicit fresh stream, real fresh/repeat migration, `dbo` schema/identity, process startup/login/authenticated read, bounded capabilities, typed values and PostgreSQL plus existing CI evidence. [PG-01](../acceptance/WHMS-PG-01.md). | PG-00 | IMPLEMENTED_CANDIDATE / LOCAL_VERIFIED / CI_VERIFIED; 140/140 local and hosted assertions, both SQL Server runtimes 84/84 and five jobs successful; Task 4 documentation review Approved; final FR-I1 scoped review Approved; Owner implementation acceptance NOT_RECORDED |
| **WHMS-PG-02 — Master data and warehouse scope** | PostgreSQL master data/settings/UOM/number allocation; exact decimals and Row expressions; transaction-bound permissions/warehouse scope; CRUD, lookup, browser and concurrency/security evidence. | Verified PG-01 | [CLOSED / OWNER_ACCEPTED](../acceptance/evidence/WHMS-PG-02-CLOSEOUT.md) · CI_VERIFIED |
| **WHMS-PG-03 — Inventory engine** | PG-03A transaction/lock/error behavior; PG-03B quantity, balance and valuation; PG-03C reservation, replay, reversal and document primitives. Database guards, race/rollback/restart tests and independent reconciliation before consumers. | Verified PG-02 | PG-03A IN_PROGRESS / NOT_VERIFIED; [Task 1 CLOSED / OWNER_ACCEPTED](../acceptance/evidence/WHMS-PG-03A-TASK1-CLOSEOUT.md), Task 2 next; PG-03B/C PLANNED |
| **WHMS-PG-04 — Purchasing PO to receipt** | First complete business milestone: PO lifecycle, partial receipts, Q-12 exact allocation, fulfillment, posting/reversal, close/cancel, recovery, warehouse authorization and browser/SQL oracles. | Verified PG-03A/B/C | PLANNED / NOT_VERIFIED |
| **WHMS-PG-05 — Remaining business workflows** | Sales/delivery, transfer, adjustment/scrapping, stock count and returns, with all approved lifecycle, reservation, valuation, dependency and scope rules. | Verified PG-04; workflow dependencies below | PLANNED / NOT_VERIFIED |
| **WHMS-PG-06 — Full application CI parity** | Reports/dashboard, export/print data, attachments, Todo, profile, session and Mobile API; complete cross-module/golden scenario, security, browser, SQL-oracle and supported PostgreSQL upgrade coverage in CI. | Verified PG-05 and all ancillary surfaces | PLANNED / NOT_VERIFIED |

## PG-02 — Master data and warehouse scope

Port the schema and runtime mapped from historical `0100_MasterData` and `0200_WarehouseAccess` without editing those historical files. Include products and UOM conversion, warehouse/customer/vendor classification/contact data, tax and company settings, transactional numbering, generated Row/lookup expressions and functional permissions. Verify `dbo`/quoted name resolution for Serenity CRUD and explicit SQL.

Retain transaction-bound warehouse authorization and recheck grants/account state through commit. Exercise denied read/write/lookup access, scope revocation races, concurrent numbering and UOM snapshots. Historical master-data freezes that depend on inventory history become additional PG-03 obligations. PG-02 may enable bounded session warehouse refresh only after that query and its scope behavior are verified. Existing SQL Server business evidence remains anchored to its own provider and SHA.

PG-02 builds on the [foundation qualification](../acceptance/evidence/WHMS-PG-01-IMPLEMENTATION.md). The Owner resolved **PG02-STRING-01** on 2026-12-13: case-insensitive, accent-sensitive, NFC-equivalent, trim leading/trailing whitespace for uniqueness, preserve display spelling. [Approved decision](../decisions/PG02-STRING-01-CATALOG-NAMES.md). The PG-02 composite covers the implementation and six hosted jobs. The Owner accepted PG-02 on 2026-12-15; the [closeout](../acceptance/evidence/WHMS-PG-02-CLOSEOUT.md) records the exact scope. The next engineering scope is [PG-03A](../engineering/WHMS-PG-03A.md); main merge and production remain separate.

## PG-03 — Inventory engine

**Current unit:** PG-03A IN_PROGRESS / runtime NOT_VERIFIED. [Task 1 closeout](../acceptance/evidence/WHMS-PG-03A-TASK1-CLOSEOUT.md) is Owner accepted; Task 2 — Transaction-held Locks is next, Tasks 3–5 remain planned. [Engineering contract](../engineering/WHMS-PG-03A.md) · [Acceptance](../acceptance/WHMS-PG-03A.md) · [Plan](../superpowers/plans/2026-12-15-whms-pg03a-transactions.md). No PG-03B/C implementation or capability promotion is authorized by entry alone.

| Unit | Required scope | Exit proof |
|---|---|---|
| PG-03A — Transactions, locks and errors | One active unit of work; provider-specific locks and deterministic ordering; first-row serialization; savepoints/failed transaction recovery; deadlock/serialization/constraint mapping; bounded whole-command retry | Independent concurrent connections; conflict/race, forced-failure and rollback tests; stable operation identity; no partial durable effects |
| PG-03B — Quantity, balance and valuation | Ledger/projection, negative-stock policy, moving average, deficits and settlement, exact numeric bounds, trusted UTC/business date, frozen product/UOM/currency/timezone facts | Database direct-write rejection and immutable history; quantity/value independent oracles; exact rounding/depletion/zero-residual cases; concurrency and reconciliation |
| PG-03C — Reservation, replay, reversal and document primitives | Reservation ownership/release, namespace and source identity, managed document lifecycle/frozen snapshots, receipt amount primitive, exact replay, dependency/latest-effective reversal | Equivalent-payload and conflicting replay, lost acknowledgement/restart, duplicate/reverse races, multirow guard rejection and unchanged state on every rejected command |

These units may have separate reviews and receipts. The purchasing milestone requires all three; a transaction helper or quantity-only PASS does not qualify the inventory engine.

## PG-04 — First complete purchasing milestone

Prove the [approved purchase receipt contract](../domain/PURCHASE_RECEIPT_ENTRY.md) on PostgreSQL. Include frozen PO price/UOM/tax facts; partial receipts and full fulfillment; Q-12 cumulative midpoint-to-even allocation; tax-exclusive acquisition value; exact received/unfulfilled totals; no short-close true-up; newest-effective-first receipt reversal with all Q-10 guards; draft/confirmed receipt resolution before terminal PO actions; authorized exact command retries after commit and restart.

Use real application commands and browser flow, warehouse permission matrices, adversarial direct SQL, concurrent receive/reverse/close, rollback injection and independent quantity/value/fulfillment oracles. Record source and migration identity and preserve failed attempts. This is the recommended first business delivery after the transaction/core work, not a claim that every workflow is available.

## PG-05 — Remaining workflows

| Workflow | Required dependency and policy | Qualification focus |
|---|---|---|
| Sales order and delivery | PG-03 reservation primitives; Q-05/Q-10 and terminal release | All-or-nothing confirmation, origin-line ownership, partial consumption/release, delivery reversal, closed-order boundaries and replay |
| Warehouse transfer | PG-03 valuation/documents; Q-09 and transfer-specific Q-10 | Two stages, exact in-transit value, both-warehouse scope, no receipt into deficit, receipt-before-dispatch reversal and races |
| Adjustment and scrapping | PG-03 quantity/valuation/negative policy | Reason/permission rules, reserved-stock protection, frozen facts, signed value and atomic reversal |
| Stock count | PG-03 primitives; stock-count Q-10 | Confirmed snapshot, movement watermark, stale detection even after compensating movement, explicit zero-stock cost, audit-only completion and exact variance valuation |
| Purchase/sales returns | Verified purchasing and sales delivery | Source-line/UOM identity, remaining quantity/value, original-cost cumulative allocation, dependent-first source reversal and unchanged order fulfillment/reservations |

Each workflow carries its database guard map, HTTP/browser security, concurrent-command, recovery/replay and independent oracle evidence. Do not enable a workflow because its tables alone exist.

## PG-06 — Full application and CI parity

Complete every remaining data surface: reports and dashboard aggregation/limits; exact decimals and bigint values in export/print data; warehouse attachments and admission/ownership; private Todo; personal profile; session expiry, account binding and recovery; Mobile API bootstrap/lookup/permission behavior. Qualify provider-specific readers and schema/catalog oracles as well as UI output. Full session/business recovery is broader than PG-01's bounded login/session proof.

Run the applicable cross-module/golden business scenario, invariant reconciliation, warehouse/security matrices, browser workflows, restart/replay and PostgreSQL upgrades from supported earlier PG increments. Keep fresh, repeat and upgrade outcomes distinct. Publish a source-to-case coverage record and the actual PostgreSQL and SQL Server CI identities. A changed implementation of a guard must still reject the same forbidden state; equal trigger counts are not a parity criterion.

PG-06 qualification is application parity in its demonstrated environments. It does not authorize SQL Server-to-PostgreSQL data conversion, legacy business-data import, production provider selection, live cutover, backup/restore qualification or G-DEPLOY PASS. Those remain separate from this authorized development roadmap.

## Evidence and status rules

Every increment uses [impact-based requalification](../engineering/INCREMENTAL_REQUALIFICATION.md), exact candidate/artifact identities and an independent expected schema/case contract. Required jobs must execute; a missing or unexpectedly skipped job is unresolved. Preserve the original SQL Server source and evidence identities throughout. The [foundation implementation evidence](../acceptance/evidence/WHMS-PG-01-IMPLEMENTATION.md) and [composite](../acceptance/evidence/WHMS-PG-01-COMPOSITE.json) retain the original foundation local/hosted disposition; PG-02 is closed; PG-03A Task 1 is Owner accepted and merged on v2, but runtime qualification is not verified. Task 2 next, later tasks/units remain planned. A planning approval or foundation PASS cannot close a future increment or grant Owner implementation acceptance.

The [foundation implementation plan](../superpowers/plans/2026-12-13-whms-pg-foundation.md) handles PG-00/PG-01 first. Later increment implementation and evidence proceed under the approved roadmap; no implied merge into `main` or Owner implementation acceptance is attached to that sequencing.
