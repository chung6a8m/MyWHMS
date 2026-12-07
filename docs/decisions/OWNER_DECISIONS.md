# Owner decisions — approved 2026-12-06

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

Original requirements: primary repo chung6a8m/MyWHMS; committed read-only upstream references; bootstrap exactly Serene.Templates 10.12.1 using dotnet CLI, root MyWHMS.slnx and src/MyWHMS.Web; native Serenity patterns; reusable Codex skills. The selected enhancements (reservation, costing, scope, UOM, localization, configurable negative stock) are explicitly in scope even if absent upstream. No tenant isolation, external accounting or legacy data migration.

## WHMS-00A scope amendment approved 2026-12-07

The Owner reaffirmed OWN-WHMS-10.4 (MIT for original MyWHMS source). For WHMS-00A, OWN-WHMS-10.1 requires a committed Serenity snapshot and local-only pinned references for Serenity Docs and Indotalent WHMS. The public repository records how to obtain and verify both local references. Their contents and Git links stay outside the public tree, builds and release packages. Indotalent public snapshot and public redistribution clearance are outside the approved scope. Public redistribution would require a separate scope decision and rights review. See [G-VENDOR](../acceptance/ACCEPTANCE_GATES.md).

## WHMS-02A inventory eligibility approved 2026-12-07

Only physical products can post into inventory. The first committed ledger entry freezes `Product.Physical`, including when the balance later reaches zero. The Owner also considered allowing edits after depletion and treating the flag as classification only. Freezing the flag keeps stock eligibility stable for reconciliation and later correction. Products without inventory history retain editable eligibility. A rolled-back first post leaves eligibility editable.

The Owner authorized sequential WHMS-02A through WHMS-02D closeouts and merges using laptop verification. Each increment has its own pull request. Hosted CI need not finish before merge. Record actual local evidence for each closeout.

## WHMS-02B negative stock and reservation approved 2026-12-07

**Q-04.** Default deny. A warehouse/product setting overrides the warehouse default. Only a reasoned negative adjustment with separate permission may create or deepen a deficit, and only when no stock is reserved. A change to deny applies to subsequent depletion. A receipt can still improve or clear a deficit. Broader outbound eligibility was considered and deferred.

**Q-05.** Confirm a sales order only when its full requested base quantity is available across all lines. Reject the entire confirmation on shortage and keep the order in Draft. Delivery consumes the originating line's reservation, including for partial delivery. Close and cancel release only the unfulfilled remainder. Partial allocation and a backorder queue were considered and deferred.
