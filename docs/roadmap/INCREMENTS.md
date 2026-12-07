# Increment contracts

Each entry states minimum outcome/gates; precise test IDs and expected evidence added before implementation. Current evidence and gate status are recorded in the [acceptance matrix](../acceptance/ACCEPTANCE_MATRIX.md). WHMS-00C is CLOSED within its scoped G-BOOT contract; see the [main closeout receipt](../acceptance/evidence/WHMS-00C-MAIN.md).

| Increment | Deliverables and exit criteria | Gates |
|---|---|---|
| 00A | Record exact upstream pins, publish the reviewed Serenity snapshot with its manifest and notices, document and verify the Serenity Docs and Indotalent WHMS local-only references, and verify build exclusion for all vendor sources | G-VENDOR |
| 00B | Verify exact template install (no fallback); staging dotnet new serene -n MyWHMS, confirm options, disable demos if supported; move generated .Web to src; root dotnet new sln -n MyWHMS and add project; pin SDK/Node/runtime, lockfiles; fresh login, migration, compile TS/codegen; test installed SQL/container compatibility | G-BOOT,G-MIG |
| 00C | Foundation skill use evidence, scaffold/research/validation and review; no business feature yet | G-BOOT |
| 01A | Enumerate all upstream entities/routes/actions/tests; map source SHA/path/rules, resolve scope and dependent open decisions; parity register | G-PARITY (mapping only) |
| 01B | CRUD shared masters, UOM snapshots, numbering uniqueness, localized forms and currency settings | G-UOM,G-I18N,G-MIG |
| 01C | Scope and action permissions, revoke, list/retrieve/lookup/export/report/custom paths | G-SEC |
| 01R | Transaction-bound warehouse authorization and UOM capture, native role and session regressions, vi/en exact decimal interaction, and SHA-bound local evidence | G-SEC,G-UOM,G-I18N,G-TXN,G-CONC |
| 02A | Ledger/balance atomicity, independent oracle, first-row races and duplicate keys. Entry requires closed 01R (see [closeout](../acceptance/evidence/WHMS-01R-CLOSEOUT.md)) and the master-data protection design, including Owner resolution of any historical Physical behavior policy. Exit verifies stable base UOM and protection of historical eligibility and base currency, including concurrent first posting and rollback. | G-QTY,G-IDEMP,G-TXN,G-CONC,G-UOM |
| 02B | Confirm allocation, cancellation, partial consumption, negative policy and reservation protection; resolve Q-04/05 | G-RES,G-NEG,G-CONC |
| 02C | Costed ledger, moving average, deficit settlement and zero residual. Entry resolves Q-06/07/08 and specifies the historical base currency guard for costed writes. Exit verifies historical currency and amounts across settings changes, concurrency and rollback. | G-VAL,G-NEG,G-UOM,G-CONC |
| 02D | State transition services, compensation/dependency checks and retry after lost ACK/restart. Entry specifies frozen UOM capture and its persistence boundary. Exit verifies it in a real transactional fixture, including replay. | G-STATE,G-REV,G-REC,G-IDEMP,G-UOM,G-TXN |
| 02R | Resolve F02-01–04 and review follow-up F13-01 against the reviewed baseline. Exit requires real SQL upgrade with a colliding historical source, revision-aware replay/restart, historical SQL integrity and oracle mutations, and two-session dependency authorization and grant races. Preserve prior assertions and record local evidence for independent review. | G-MIG,G-IDEMP,G-STATE,G-REC,G-REV,G-TXN,G-CONC,G-SEC |
| 03A | PO and partial/multiple receipts, close/cancel, cost, UI E2E. Entry requires closed WHMS-02R (see [closeout](../acceptance/evidence/WHMS-02R-CLOSEOUT.md)) and the [purchase receipt entry contract](../domain/PURCHASE_RECEIPT_ENTRY.md), with [Q-12 B approved](../decisions/Q-12-PURCHASE-RECEIPT-ROUNDING.md) and its additional Q-10 receipt reversal rule. Complete [03A entry checklist and acceptance cases](../acceptance/WHMS-03A-ENTRY.md) before implementation, including remaining workflow-specific state and dependency rules. Qualify authoritative acquisition amounts, atomic PO fulfillment and receipt posting, exact retries, frozen UOM, reversal, concurrent receipts and close/cancel before exit. | G-STATE,G-QTY,G-VAL,G-SEC,G-UOM,G-I18N,G-MIG,G-IDEMP,G-TXN,G-CONC,G-REV,G-REC |
| 03B | SO confirmation, reservation and partial/multiple deliveries, close/cancel | G-STATE,G-RES,G-QTY,G-VAL,G-SEC |
| 03R | Resolve F03-01–04. Verify canonical drafts, source lookup generations, exact stock command recovery and terminal reservation protection. Qualify fresh, populated 1100 upgrade and repeat while preserving the earlier commercial cases. Independent review and Owner acceptance remain required for closeout. [Design](../acceptance/WHMS-03R-DESIGN.md) | G-STATE,G-REC,G-IDEMP,G-SEC,G-RES,G-MIG,G-TXN,G-CONC |
| 04A | Resolve transfer model, scope, quantity/value conservation and in-transit if applicable | G-QTY,G-VAL,G-SEC,G-TXN |
| 04B | Positive/negative adjustments, scrap and audit | G-QTY,G-VAL,G-NEG,G-REV |
| 04C | Count snapshot, discrepancy, concurrent moves policy and posting | G-QTY,G-VAL,G-CONC |
| 05A | Linked returns, original costs and fulfillment dependencies | G-QTY,G-VAL,G-REV,G-STATE |
| 05B | Scoped stock/movement/transaction reports, export/dashboard reconciliation | G-SEC,G-QTY,G-VAL,G-I18N |
| 05C | File authorization and safe storage, remaining mapped utilities; no unsupported parity claim | G-SEC,G-PARITY |
| 06A | Full golden scenario, all applicable gates, security/concurrency/recovery regressions, baseline coverage | all applicable business gates |
| 06B | Linux deployment, secrets, backups, restore, migration and rollback drill | G-DEPLOY,G-REC,G-MIG |

Earlier applicable gates remain regression requirements. Mapping-only parity is not functional PASS. 02A–D may use internal test fixtures, not production exposure of incomplete posting paths.

The [master-data invariants](../domain/UOM_CURRENCY_LOCALIZATION.md#master-data-invariants-and-dependent-gates) are mandatory entry and exit criteria for 02A, 02C, 02D, 03A, 03B, 04A–C and 05A where assigned. For each document increment, entry maps its line fields and confirmation boundary to the frozen UOM contract. Exit includes G-UOM evidence for real persistence, rollback and posting after conversion setup changes.
