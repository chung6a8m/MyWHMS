# Golden business scenario

Product P base unit each, warehouses A/B, initially empty; allowed scope for operator, unrelated user denied. No negative inventory in this fixture. Receive 100 @ 10,000 then 50 @ 10,000 (base currency VND example, chosen constant cost to make oracle exact). Confirm SO 60; deliver 40 then 20; transfer 30 A->B (final receipt if two-step); customer return 5 at original cost; adjust -2 B; scrap 3 A.

| Checkpoint | A quantity | B quantity | A reserved | Company value |
|---|---:|---:|---:|---:|
| Receive 1 | 100 | 0 | 0 | 1000000 |
| Receive 2 | 150 | 0 | 0 | 1500000 |
| Confirm SO | 150 | 0 | 60 | 1500000 |
| Deliver 40 | 110 | 0 | 20 | 1100000 |
| Deliver 20 | 90 | 0 | 0 | 900000 |
| Dispatch 30 (plus 30 in transit at 300000) | 60 | 0 | 0 | 900000 including transit |
| Transfer 30 | 60 | 30 | 0 | 900000 |
| Return 5 | 65 | 30 | 0 | 950000 |
| Adjust B -2 | 65 | 28 | 0 | 930000 |
| Scrap A -3 | 62 | 28 | 0 | 900000 |
| Count B at 30 | 62 | 30 | 0 | 920000 |
| Reverse count B | 62 | 28 | 0 | 900000 |

`GoldenBusinessContracts` uses an independent persisted SQL check for each warehouse's quantity and value, active reservation, source-linked ledger, operation count and document state. PO, SO, shipment and transfer lines exercise case-to-each conversion. The transfer retains the original factor of 10 after the product conversion is edited to 12. A separate product receives 100 at 10,000 and 50 at 11,000. Issuing one unit leaves 149 units and 1,539,666.666667 in stock value. The final issue takes that exact remaining value under Q-08. The inherited contracts exercise deficit costing, competing confirmations and injected SQL failures. The golden fixture itself covers grant revocation, transaction disposal, duplicate command IDs, compensation and exact replay in a new fixture process. [Acceptance cases](WHMS-06A-ENTRY.md)
