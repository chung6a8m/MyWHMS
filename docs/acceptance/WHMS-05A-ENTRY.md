# WHMS-05A return entry

**Entry approved on 2026-12-07.** WHMS-04R is closed. The Owner approved the return workflow rules below. The source mapping has been checked. [04R closeout](evidence/WHMS-04R-CLOSEOUT.md) · [Increment contract](../roadmap/INCREMENTS.md) · [Owner decision](../decisions/OWNER_DECISIONS.md#whms-05a-commercial-returns-approved-2026-12-07)

## Source mapping

Reviewed the read-only Indotalent checkout at commit `10d2fb5782cc1a371040a88f02de265c455dd643`, tree `eed9d1e51592cfaabb3b21ff1f42a8f9f98991d1`, matching the local-only pin. `python tests/porting/Test-SourceInventory.py` returned `01A-MAP-01 PASS` on 2026-12-07 with 705 records across nine categories. [Source pin](../../vendor/baselines.lock.json) · [Source inventory](../porting/INDOTALENT_SOURCE.tsv)

| Source paths in the local checkout | Observed behavior |
|---|---|
| `Core/Domain/Entities/PurchaseReturn.cs` and `Core/Application/Features/PurchaseReturnManager/Commands/CreatePurchaseReturn.cs` | The purchase return links to a `GoodsReceive` header. Creation seeds movements for physical goods from that receipt and uses the receipt movements' warehouse and product. The return reduces stock. |
| `Core/Domain/Entities/SalesReturn.cs` and `Core/Application/Features/SalesReturnManager/Commands/CreateSalesReturn.cs` | The sales return links to a `DeliveryOrder` header. Creation seeds movements for physical goods from that delivery and uses the delivery movements' warehouse and product. The return increases stock. |
| `Core/Application/Features/InventoryTransactionManager/InventoryTransactionService.PurchaseReturn.cs` and `InventoryTransactionService.SalesReturn.cs` in the same directory | The movement identifies its return module, warehouse, product and quantity. The source API also supports editing and deleting movements. The movement has no originating receipt or delivery line ID. |
| `Presentation/ASPNET/BackEnd/Controllers/PurchaseReturnController.cs`, `SalesReturnController.cs`, `InventoryTransactionController.cs` and `Presentation/ASPNET/FrontEnd/Pages/{PurchaseReturns,SalesReturns}/` | Separate list, document and movement actions exist for purchase and sales returns. The source also provides printable return documents, mapped to the 05B reporting track. |
| `Tests/E2E/Tests/UiGridLayoutTests.cs` | The return-specific entries exercise the list layouts for both modules. |

## Approved rules that carry forward

- Q-06 caps effective returns at the original posted line quantity and assigns them their share of its recorded value. The final return uses the exact remaining value. Preserve signed compensation, six-place midpoint-to-even rounding, the distinction between descriptive cost and authoritative value, and the zero-quantity residual guard. [Owner decisions](../decisions/OWNER_DECISIONS.md#whms-02c-valuation-dates-and-precision-approved-2026-12-07) · [Costing contract](../domain/INVENTORY_COSTING.md)
- Q-04 protects reserved stock and limits who can create or deepen a deficit to eligible negative adjustments. Sales returns that cover an existing deficit follow Q-06 settlement, including the existing Q-10 guard against recreating a deficit by reversal. [Owner decisions](../decisions/OWNER_DECISIONS.md#whms-02b-negative-stock-and-reservation-approved-2026-12-07) · [Costing contract](../domain/INVENTORY_COSTING.md)
- Q-10 uses whole-operation compensation, latest effective valuation on every affected stock key, and dependent-first reversal. Receipt reversal also follows Q-12. Delivery reversal retains its original reservation restoration and order state checks. [Owner decisions](../decisions/OWNER_DECISIONS.md#whms-02d-shared-reversal-approved-2026-12-07) · [Q-12](../decisions/Q-12-PURCHASE-RECEIPT-ROUNDING.md) · [Lifecycle contract](../domain/DOCUMENT_LIFECYCLE.md)

## Owner-approved return workflow

| Question | Approved rule | Alternative and effect |
|---|---|---|
| May a return follow the end of a PO or SO? | Yes, while the linked receipt or delivery is still posted and effective. A return or its reversal changes stock and valuation only. The original order's state, fulfillment and reservation stay as recorded. | Limit returns to open orders. Goods that come back after the order ends would need a separate approved process. |
| What must happen before reversing a receipt or delivery? | Cancel its Draft or Confirmed returns and reverse every effective posted return first. Each reversal also has to qualify under all existing Q-10 guards and the source workflow's rules. | Block only on effective posted returns. A successful source reversal would leave pending returns that need cancellation. |
| Which warehouse and UOM may a return use? | Derive the warehouse and product from the posted source line. Accept either its original input UOM at the original frozen factor or its base UOM at factor 1. | Base UOM only would keep the same stock effects but require operators to convert source units before entry. |

## Implementation design

- Use the existing Serenity stock document lifecycle with Draft, Confirmed, Posted, Cancelled and Reversed states. Each return has one source receipt or delivery header and one or more selected original lines from that source. Persist the verified source ledger ID with each line. Resolve the warehouse, product and original unit facts on the server. Keep the same revision and operation ID rules as other stock documents, including authorized command inspection and historical exact retry receipts.
- Freeze the entered quantity and UOM, source factor or factor 1, base unit and exact base quantity at confirmation. Draft and Confirmed returns consume no stock or return capacity. Under source and stock locks, posting validates the current effective usage, applies the existing cumulative original-value allocation and commits the return state and stock effects together. A concurrent or superseded command must not leave a partial return.
- Expose native Serenity list, retrieve, scoped source and line selection, and lifecycle commands in Vietnamese and English. Every path checks its functional permission and warehouse scope. Use the posted source operation and source line bindings when resolving IDs from a request. Preserve older receipts, deliveries and internal inventory fixtures during migration and verify them on an isolated populated database.

## Planned acceptance cases

| Case | Expected behavior to verify |
|---|---|
| 05A-QTY-01 | Post several partial returns against one source line. Only effective posted returns use the cap. Reject quantity above the cap, a duplicate source line, a line from another header and a receipt/delivery type mismatch. A failed multiline post changes no line or balance. |
| 05A-VAL-01 | Independently test three one-unit returns from a source line of 3 base units and value 100.000000. The absolute allocations are 33.333333, 33.333334 and 33.333333. Verify both movement signs, source ledger links, full depletion at zero residual for purchase return, and exact cumulative inflow for sales return. Also cover zero original value, a midpoint tie and purchase return rejection when the original value would leave inconsistent stock valuation. |
| 05A-RES-01 | Reject a purchase return that would consume another order's reservation or create/deepen a deficit. Verify original PO/SO fulfillment and the SO reservation across return and reversal, including the approved closed-order behavior. Reconcile a sales return into an existing deficit against the independent Q-06 settlement arithmetic. |
| 05A-UOM-01 | Post a source line entered in cases with frozen factor 3. Change and remove the alternate conversion. In independent fixtures, return 0.5 original cases as 1.5 base units and return 1.5 base units at factor 1. Verify the saved snapshots, exact quantities, unsupported UOM rejection and value cap. |
| 05A-REV-01 | Verify the approved pending-return rule and dependent-first behavior for reversal of both kinds of source. Compensate a whole return at the exact stored value, reopen its quantity/value capacity and allow an eligible replacement. Reject later effective valuations, reservation consumption and deficit recreation. Preserve Q-12 and delivery reversal guards. |
| 05A-SEC-01 | Test list, retrieve, source selection, line selection, save, confirm, post, cancel, reverse, inspection and replay. Exercise allowed scope, wrong warehouse, missing action permission, forged source line, and same-session revocation without disclosure through lookups or errors. |
| 05A-TXN-01 | Inject a failure after a ledger write and verify rollback of document state, return capacity, ledger and balance. Race two returns that each request the last quantity, and race source reversal with return confirmation or posting. Independently check that the successful commit enforces scope, state and quantity bounds. |
| 05A-REC-01 | Retry Post and Reverse after lost response and process restart. Check one effect and the original command result. Reject a changed operation ID, input revision or reversal reason and a GUID owned by another stock workflow. |
| 05A-MIG-UI-01 | Qualify fresh and populated upgrade with independent ledger and balance reconciliation. Exercise both return workflows through native Serenity UI in Vietnamese and English and replay applicable commercial and warehouse acceptance suites. |
