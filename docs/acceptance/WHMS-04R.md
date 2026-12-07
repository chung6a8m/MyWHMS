# WHMS-04R — Warehouse Operations Hardening & Returns Readiness

Reviewed baseline `9a25af1ee5513d07414bb5245d186e03b2462e95` matched the local `main` and fetched `origin/main` before work began. The increment runs in the existing checkout. Independent re-review and Owner acceptance are pending. Hosted CI remediation is **OUT_OF_SCOPE**.

## Source mapping and review scope

| Finding | Ownership and acceptance |
|---|---|
| F04-01 | `InventoryOperationIdentity`, count and transfer command receipts, inventory document posting and reversal, and `CommercialDialog` share operation locking and authorized recovery. The transfer, adjustment, count, purchasing and sales scopes come from the [04A](WHMS-04A-ENTRY.md), [04B](WHMS-04B-ENTRY.md), [04C](WHMS-04C-ENTRY.md) and commercial contracts. |
| F04-02 | The [Owner's 04C snapshot decision](../decisions/OWNER_DECISIONS.md#whms-04c-stock-count-approved-2026-12-07) applies to every counted key. Forward migration 1900 checks the frozen ledger watermark against movements under the stock key lock during completion. The 1800 lifecycle and binding triggers establish which variance movements belong to the new revision. |
| F04-03 | `Assert-StockCountSchema.sql` recomputes signed authoritative amounts and descriptive costs from independently reconciled frozen facts. SQL long arithmetic uses exact integer micro-units and midpoint-to-even. Mutations exercise the frozen facts, synchronized drift and reversal. |
| F04-04 | `Invoke-InventoryAcceptance.ps1` captures named SHA-256 fingerprints over ordered JSON with explicit nulls and empty groups. Historical comparisons select the groups present at the lower schema version. `Assert-TransferSchema.sql` checks both directions of command binding and the revision sequence. |
| F04-05 | The lifecycle and costing contracts describe current runtime behavior. The roadmap makes 04R review and acceptance dependencies for 05A. |

## Evidence

See the [machine-readable review receipt](evidence/WHMS-04R-REVIEW.json) for the observed results and dispositions.
