# Q-12 — Partial purchase receipt rounding allocation

**Status: OPEN / PROPOSED — 2026-12-07.** Owner selection is required before WHMS-03A. This document records options and recommendations, not an approved policy. See [Q-08 and Q-10](OWNER_DECISIONS.md) and the [purchase receipt entry contract](../domain/PURCHASE_RECEIPT_ENTRY.md).

## Common requirements

Use the frozen PO price and price UOM, receipt quantity and exact frozen conversion ratios. All calculations are tax-exclusive; round persisted amounts to six decimals, midpoint-to-even, as already approved in Q-08. Persist authoritative acquisition amount, distinct from descriptive rounded base-unit cost. Do not recompute the amount from that descriptive cost. Value stock in serialized posting order; retain original immutable facts and exact retry receipts.

## Choices

| Option | Allocation | Consequences |
|---|---|---|
| A — Independent receipt rounding | Each receipt amount is Round6(exact receipt amount). | Receipt-local calculation; simple, but full receipt sum can differ from rounded PO line extension. Expose the rounding difference explicitly; no hidden valuation adjustment. |
| B — Cumulative line allocation (recommended) | Each receipt amount is Round6(exact cumulative received amount after this receipt) minus the sum of effective amounts already posted for the same PO line. | Full fulfillment matches the frozen PO line extension exactly. A rounding quantum can move between receipts; allocation must serialize on the PO line across warehouses and use persisted values. |

Example: one case (3 base units) costs 100.000000. Receive one base unit three times. A allocates 33.333333, 33.333333, 33.333333 (99.999999). B allocates 33.333333, 33.333334, 33.333333 (100.000000). For two receipts of 0.5 units at price 0.000001, A allocates 0, 0; B allocates 0, 0.000001. Both use midpoint-to-even, but at different allocation boundaries.

## Intentional short close and corrections (proposed with either choice)

Do not allocate the unreceived quantity's acquisition amount to existing stock. Close the remaining unfulfilled quantity, retain posted values, and separately show unfulfilled commercial amount and any rounding difference. With B, the retained receipts already total the rounded exact amount of the received quantity. With A, retain the receipt-local amounts even if their sum differs from the rounded received amount; disclose that difference.

Reversal uses the original persisted amount, not recalculation. With B, recommend a workflow-specific Q-10 rule: reverse effective receipts of the same PO line in reverse posting order across warehouses, in addition to current stock-key/dependency guards; this preserves the cumulative allocation prefix and avoids silently redistributing rounding into later immutable receipts. If alternative reversal order is required, obtain an explicit policy and qualification for remainder handling before implementation. No retrospective revaluation or fictitious receipt at close.

## Proposed acceptance examples

- Three partial receipts of the 100/3 example; full reconciliation under B, explicit difference under A.
- Midpoint ties including zero price, tiny amounts and alternate price UOM; no reconstructed amount from rounded unit cost.
- Partial receipt then intentional short close; no quantity or value for unreceived stock.
- Concurrent receipts on one PO line (including different warehouse keys where the workflow permits), close/cancel races, rollback and retry/restart; exactly one allocation and fulfillment effect per operation.
- Reverse/repost with original signed quantity/value and correct allocation after reversal, preserving Q-10. Verify distinct purchase-order fulfillment and inventory source identity.
- Independent SQL reconciliation of effective receipt quantities and authoritative amounts, PO fulfillment, ledger/balance, tax exclusion and rounding differences.

Recommendation: **B + no short-close true-up + newest-effective-first PO-line reversal**, subject to explicit Owner approval. A remains valid if standalone receipt amount is the primary business requirement and the Owner accepts reconciliation differences. Neither option is implemented or approved by this proposal.
