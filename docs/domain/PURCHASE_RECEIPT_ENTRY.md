# WHMS-03A purchase receipt entry contract

The pinned Indotalent reference records PO items and Goods Receive separately. Map the original PO line, each receipt line and the ledger event explicitly. Preserve the pointer to the PO line across partial receipts and corrections. The PO number and line identities identify commercial fulfillment. The Goods Receive document identity identifies the stock posting. [Source parity register](../porting/FEATURE_PARITY_MATRIX.md)

## Quantity and acquisition amount

Capture actual receipt quantity, its source UOM, frozen conversion factor and exact base quantity in the confirmation transaction. Identify the UOM to which the PO price applies. For a receipt in a different UOM from the order price, express receipt quantity in the price UOM from frozen conversions and retain exact precision through the amount calculation. For two cases at 10 per case and six base units per case, the acquisition amount is 20 and the base quantity is 12. The descriptive base-unit cost is 1.666667. Multiplying that rounded unit cost by 12 yields 20.000004, so the ledger must consume the authoritative acquisition amount.

Q-08 rounds persisted monetary amounts midpoint-to-even at six places and excludes PO tax from inventory acquisition. Use the approved receipt amount allocation before computing descriptive unit cost. Order line extensions follow Q-08, and the frozen tax rate is applied once to the tax-exclusive order subtotal. The current internal stock document interface receives a base-unit acquisition price. WHMS-03A must add an amount-bearing posting contract with replay verification, plus acceptance that reconciles the acquisition value through valuation and reversal. [Owner decision](../decisions/OWNER_DECISIONS.md#whms-02c-valuation-dates-and-precision-approved-2026-12-07)

## Approved Q-12 allocation

The Owner selected **B — Cumulative Line Allocation** on 2026-12-07. For a confirmed PO line let B be its cumulative effective received base quantity, F the frozen base quantity per price unit, P the frozen tax-exclusive price per price unit, and A the sum of effective posted acquisition amounts. Calculate the receipt line amount for new base quantity b as

`R = Round6((B + b) * P / F) - A`

where Round6 is exact midpoint-to-even at six decimal places. The invariant after every accepted allocation is `A + R = Round6((B + b) * P / F)`; at full fulfillment this equals the frozen PO line extension. Compute exact ratios until the monetary rounding boundary; do not round the intermediate quantity in price UOM. Use an exact integer/rational implementation or equivalent proven arithmetic, validate bounds before persistence, and distinguish zero from missing cost. For one case at 100 with three base units received separately, amounts are 33.333333, 33.333334 and 33.333333. For two receipts of 0.5 units at 0.000001 per unit, amounts are 0.000000 and 0.000001.

Freeze the PO price, price UOM, conversion and line amount at PO confirmation, and the receipt's source facts/UOM snapshot at its confirmation. The sequence-dependent authoritative amount is allocated under the PO-line transaction lock at posting and persisted immutably with the posting receipt and ledger. A preview is not a committed allocation. The descriptive base-unit cost is derived from the allocated amount and base quantity at the supported precision; it is not used to recompute the authoritative amount. Resolve the exact data shape, amount-bearing posting API and SQL binding/oracle changes during 03A design; retain legacy price-only posting contracts and existing F13-01 protections.

## Short close and reversal

Intentional short close retains effective posted quantity and amount, closes the unfulfilled quantity and reports the unfulfilled commercial amount as frozen rounded line amount minus effective posted amount. It creates no stock movement, value-only adjustment or allocation true-up. Do not redistribute amounts into earlier receipts.

Reverse a posted receipt in full using its original persisted quantity and acquisition amount, in the reverse posting order of effective receipts on every affected PO line, regardless of warehouse when cross-warehouse receipts are permitted. Require all Q-10 guards as well; the PO-line order is an additional constraint, not a replacement for latest-effective warehouse/product valuation and dependency checks. A rejected reversal leaves all PO and stock facts unchanged. After a permitted reversal, a new eligible posting allocates from the remaining effective prefix. The separate purchase workflow must define and qualify close/cancel/reversal state eligibility and dependent documents before implementation; Q-12 does not authorize reopening a closed PO or waive other rules. [Approved decision](../decisions/Q-12-PURCHASE-RECEIPT-ROUNDING.md) · [Entry acceptance](../acceptance/WHMS-03A-ENTRY.md)

## Posting and recovery

Use one active `BusinessUnitOfWork` for PO fulfillment checks and counters, Goods Receive posting and state, operation identity, ledger, balance and valuation. Lock and recheck the PO and affected PO lines, remaining quantity, effective receipt sequence and cumulative amount against concurrent receive, reversal and close/cancel. Use a deterministic lock and allocation order for multi-line commands, including multiple receipt lines against one PO line if supported. Define and test that order at entry. Serialize allocation per PO line, not merely warehouse/product; use a durable order that survives restart, not document date or rounded timestamps alone. Carry all authorization and warehouse locks through commit. Expose success only after commit and prove unchanged fulfillment, receipt and stock on rollback. Apply the approved compensation safeguards when qualifying corrections.

Goods Receive uses `InventoryDocument`, its managed posting namespace and the bound operation ID. PO IDs identify orders and fulfillment. SO IDs identify orders and reservation ownership. An independently persisted stock document requires an explicit namespace and durable mapping before calling Inventory Core.

Persist or retain the original command identity across request attempts. After lost acknowledgement, retry with the same document ID, input revision and operation ID. Return the committed posting receipt without repeating PO fulfillment or any inventory effect, including after process restart. A status read returns the current state. [Lifecycle contract](DOCUMENT_LIFECYCLE.md) · [WHMS-03A local acceptance](../acceptance/WHMS-03A.md)
