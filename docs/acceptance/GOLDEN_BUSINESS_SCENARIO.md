# Golden business scenario (planned fixture)

Product P base unit each, warehouses A/B, initially empty; allowed scope for operator, unrelated user denied. No negative inventory in this fixture. Receive 100 @ 10,000 then 50 @ 10,000 (base currency VND example, chosen constant cost to make oracle exact). Confirm SO 60; deliver 40 then 20; transfer 30 A->B (final receipt if two-step); customer return 5 at original cost; adjust -2 B; scrap 3 A.

| Checkpoint | A quantity | B quantity | A reserved | Company value |
|---|---:|---:|---:|---:|
| Receive 1 | 100 | 0 | 0 | 1000000 |
| Receive 2 | 150 | 0 | 0 | 1500000 |
| Confirm SO | 150 | 0 | 60 | 1500000 |
| Deliver 40 | 110 | 0 | 20 | 1100000 |
| Deliver 20 | 90 | 0 | 0 | 900000 |
| Transfer 30 | 60 | 30 | 0 | 900000 |
| Return 5 | 65 | 30 | 0 | 950000 |
| Adjust B -2 | 65 | 28 | 0 | 930000 |
| Scrap A -3 | 62 | 28 | 0 | 900000 |

Independent SQL oracle must verify per-warehouse quantity/value, active reservation, source-linked ledger, no duplicates and status. Separate varied-cost fixture: 100 @ 10,000 + 50 @ 11,000 gives 150 / 1,550,000 before issue; validate rounded cost policy once Q-08 resolved. Separate negative fixture in costing contract, competing confirms, permission revocation, rollback, duplicate post, reverse and lost ACK. Extend with stock count and UOM; expected values must not be generated from production service. Planned only.
