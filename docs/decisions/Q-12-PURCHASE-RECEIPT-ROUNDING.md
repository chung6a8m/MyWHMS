# Q-12 — Partial purchase receipt rounding allocation

**Status: APPROVED — 2026-12-07.** The Owner selected **B — Cumulative Line Allocation**, explicitly accepted no true-up at short close, and approved reverse-posting-order reversal of effective receipts of the same PO line with all Q-10 guards retained. See [recorded Owner approval](OWNER_DECISIONS.md#whms-03a-purchase-receipt-allocation-approved-2026-12-07). Option A remains historical comparison only. Runtime acceptance is NOT_VERIFIED. See [Q-08 and Q-10](OWNER_DECISIONS.md) and the [purchase receipt entry contract](../domain/PURCHASE_RECEIPT_ENTRY.md).

## Common requirements

Use the frozen PO price and price UOM, receipt quantity and exact frozen conversion ratios. All calculations are tax-exclusive; round persisted amounts to six decimals, midpoint-to-even, as already approved in Q-08. Persist authoritative acquisition amount, distinct from descriptive rounded base-unit cost. Do not recompute the amount from that descriptive cost. Value stock in serialized posting order; retain original immutable facts and exact retry receipts.

## Choices

| Option | Allocation | Consequences |
|---|---|---|
| A — Independent receipt rounding | Each receipt amount is Round6(exact receipt amount). | Receipt-local calculation; simple, but full receipt sum can differ from rounded PO line extension. Expose the rounding difference explicitly; no hidden valuation adjustment. |
| B — Cumulative line allocation (APPROVED) | Each receipt amount is Round6(exact cumulative received amount after this receipt) minus the sum of effective amounts already posted for the same PO line. | Full fulfillment matches the frozen PO line extension exactly. A rounding quantum can move between receipts; allocation must serialize on the PO line across warehouses and use persisted values. |

Example: one case (3 base units) costs 100.000000. Receive one base unit three times. A allocates 33.333333, 33.333333, 33.333333 (99.999999). B allocates 33.333333, 33.333334, 33.333333 (100.000000). For two receipts of 0.5 units at price 0.000001, A allocates 0, 0; B allocates 0, 0.000001. Both use midpoint-to-even, but at different allocation boundaries.

## Approved short close and corrections

Do not allocate the unreceived quantity's acquisition amount to existing stock. Close only the remaining unfulfilled quantity, retain posted values, and report the unfulfilled commercial amount as frozen rounded line amount minus effective posted amounts. Do not independently round that remainder and use it to change inventory. Retained receipts total the rounded exact amount of the received quantity. No stock event, adjustment or valuation true-up on short close.

Reversal uses the original persisted amount, not recalculation. The approved workflow-specific Q-10 rule requires reverse posting order of effective receipts of the same PO line, across warehouses wherever receipts are allowed there, in addition to existing stock-key, dependency and other Q-10 guards. A whole receipt operation must satisfy this suffix rule for every PO line it affects; never partially reverse the operation to bypass it. This preserves the cumulative allocation prefix and prevents redistribution into later immutable receipts. No retrospective revaluation or fictitious receipt at close. A change in reversal order would require a separate Owner decision.

## Required acceptance examples (planned)

- Three partial receipts of the 100/3 example; exact full reconciliation under B. A is historical comparison, not a selectable runtime mode.
- Midpoint ties including zero price, tiny amounts and alternate price UOM; no reconstructed amount from rounded unit cost.
- Partial receipt then intentional short close; no quantity or value for unreceived stock.
- Concurrent receipts on one PO line (including different warehouse keys where the workflow permits), close/cancel races, rollback and retry/restart; exactly one allocation and fulfillment effect per operation.
- Reverse/repost with original signed quantity/value and correct allocation after reversal, preserving Q-10. Verify distinct purchase-order fulfillment and inventory source identity.
- Independent SQL reconciliation of effective receipt quantities and authoritative amounts, PO fulfillment, ledger/balance, tax exclusion and rounding differences.

Final decision: **B + no short-close true-up + newest-effective-first PO-line reversal**. A is not approved for implementation. See [WHMS-03A entry and acceptance plan](../acceptance/WHMS-03A-ENTRY.md) for test IDs, expected values and entry design requirements. No business code or qualification run is implied by this decision.
