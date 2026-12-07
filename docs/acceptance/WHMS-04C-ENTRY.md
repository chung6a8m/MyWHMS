# WHMS-04C stock count entry

WHMS-04B is [closed locally](WHMS-04B.md) and merged through [PR #18](https://github.com/chung6a8m/MyWHMS/pull/18). The Owner approved the [stock-count rules](../decisions/OWNER_DECISIONS.md#whms-04c-stock-count-approved-2026-12-07) on 2026-12-07.

## Pinned source

Reviewed local-only Indotalent commit `10d2fb5782cc1a371040a88f02de265c455dd643`, tree `eed9d1e51592cfaabb3b21ff1f42a8f9f98991d1`. `Core/Domain/Entities/StockCount.cs` and the `StockCountManager` commands identify the count and its warehouse. `Core/Application/Features/InventoryTransactionManager/InventoryTransactionService.StockCount.cs` and the shared `StockCountProcessing` record observed quantities and derive the difference when a line is saved, excluding that line from system stock. The create and update line validators reject zero. Status propagation copies document fields without recomputing variance. `Presentation/ASPNET/BackEnd/Controllers/StockCountController.cs` and the matching stock-count pages are listed in the [source inventory](../porting/INDOTALENT_SOURCE.tsv).

## Design and accounting

- A count covers one warehouse and one line per physical product. Accept explicit nonnegative count quantities, including zero, with exact supported UOM conversion. Save the entered unit and count. On confirmation, freeze base quantity and factor, the book quantity and value, and the last ledger position per line. Recount from a fresh snapshot when stale.
- Considered locking counted stock until the count ends and allowing ordinary movements with a snapshot check on posting. The Owner chose the snapshot check. Use the existing stock locks in deterministic order during confirmation and posting for every counted key, including lines with zero variance and keys with no history. Detect any committed movement or reversal after confirmation, even when it restores the original balance. Check current reservations before any issue.
- Calculate the signed variance as counted base quantity minus book on-hand. Reject a deficit at confirmation. Increase at the exact current positive-stock average rounded at the six-place monetary boundary, or at the explicitly entered base-unit cost for an item starting at zero. Decrease at moving average, preserving the exact value of full depletion. An ordinary positive-count variance takes the exact authoritative amount into the ledger. A stored descriptive cost does not reconstruct that amount.
- Post all nonzero lines in one managed variance operation. A matched line produces no movement. A fully matched count posts an immutable audited receipt without a stock operation. A fresh count corrects this result. A count that produced stock movements can reverse the whole linked operation under shared Q-10.
- Authorize each action, inspection and replay in the warehouse of the count. Check both retained and proposed warehouses on draft changes. Command receipts bind the original revision, operation ID and normalized reversal reason. Lifecycle, audit, amount facts and movement effects commit together.

## Planned cases

| Case | Expected evidence |
|---|---|
| 04C-QTY/VAL | Zero counted, mixed overage and shortage, all matched, exact frozen alternate UOM, six-place average allocation, required explicit price at zero and explicit zero allowed. Reject confirmation into a deficit and protect reserved stock. |
| 04C-CONC | Same key changes after confirmation, including an issue subsequently compensated and a zero-variance line. Reject stale post atomically. Observe a real lock wait behind a stock writer and reject the stale revision after commit. Movements on unrelated keys leave the count eligible. |
| 04C-STATE/REV | Only authorized transitions. Audit-only post stays final and writes no stock operation. Reversal compensates all nonzero lines exactly and rejects Q-10 dependent or later movements. |
| 04C-TXN/REC | Reject an injected audit failure after stock posting and prove no partial update. Reuse the original GUID and revision after response loss and restart for an audit-only count and a stock-bearing count. |
| 04C-SEC/MIG/UI | Warehouse and action permission matrices, historical replay and grant revocation. Fresh, populated 1600 upgrade, repeat and independent SQL reconciliation. Native Vietnamese and English screen flows and exact decimal transport. |
