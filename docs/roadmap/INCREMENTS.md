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
| 02A | Ledger/balance atomicity, independent oracle, first-row races, duplicate keys | G-QTY,G-IDEMP,G-TXN,G-CONC |
| 02B | Confirm allocation, cancellation, partial consumption, negative policy and reservation protection; resolve Q-04/05 | G-RES,G-NEG,G-CONC |
| 02C | Costed ledger, moving average, deficit settlement, zero residual, rounding, resolve Q-06/07/08 | G-VAL,G-NEG,G-UOM |
| 02D | State transition services, compensation/dependency checks, retry after lost ACK/restart | G-STATE,G-REV,G-REC,G-IDEMP |
| 03A | PO and partial/multiple receipts, close/cancel, cost, UI E2E | G-STATE,G-QTY,G-VAL,G-SEC |
| 03B | SO confirmation, reservation and partial/multiple deliveries, close/cancel | G-STATE,G-RES,G-QTY,G-VAL,G-SEC |
| 04A | Resolve transfer model, scope, quantity/value conservation and in-transit if applicable | G-QTY,G-VAL,G-SEC,G-TXN |
| 04B | Positive/negative adjustments, scrap and audit | G-QTY,G-VAL,G-NEG,G-REV |
| 04C | Count snapshot, discrepancy, concurrent moves policy and posting | G-QTY,G-VAL,G-CONC |
| 05A | Linked returns, original costs and fulfillment dependencies | G-QTY,G-VAL,G-REV,G-STATE |
| 05B | Scoped stock/movement/transaction reports, export/dashboard reconciliation | G-SEC,G-QTY,G-VAL,G-I18N |
| 05C | File authorization and safe storage, remaining mapped utilities; no unsupported parity claim | G-SEC,G-PARITY |
| 06A | Full golden scenario, all applicable gates, security/concurrency/recovery regressions, baseline coverage | all applicable business gates |
| 06B | Linux deployment, secrets, backups, restore, migration and rollback drill | G-DEPLOY,G-REC,G-MIG |

Earlier applicable gates remain regression requirements. Mapping-only parity is not functional PASS. 02A–D may use internal test fixtures, not production exposure of incomplete posting paths.
