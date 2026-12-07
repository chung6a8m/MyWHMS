# WHMS-02D posting lifecycle and recovery

The pinned Indotalent baseline `10d2fb5782cc1a371040a88f02de265c455dd643` uses mutable document status and parent-linked inventory transactions. `Core/Application/Features/InventoryTransactionManager/InventoryTransactionService.cs` propagates parent status to movements. MyWHMS separates confirmation and posting, persists frozen line meaning, and writes immutable compensation with permission, warehouse, dependency and reservation checks. Document-specific workflows keep their own state gates. [Source mapping](../porting/FEATURE_PARITY_MATRIX.md) · [Owner decision](../decisions/OWNER_DECISIONS.md#whms-02d-shared-reversal-approved-2026-12-07)

## Implementation and acceptance plan

1. Save, confirm, reopen and post stock-document fixtures. Confirm stores the submitted quantity and unit, exact factor, base unit, base quantity and currency in the document transaction. Verify the stored snapshots after edits or deletion of alternate conversion setup, failed or rolled-back confirmation and exact boundary cases.
2. Test document actions, scopes and revisions. Prove posted lines and movements remain immutable, compensation restores exact signed quantity and value, and unsupported dependency order, reservation restoration and deficit recreation fail. Exercise rollback after both posting and reversal.
3. Simulate lost acknowledgments and start a second process against the same disposable database. Retry committed post and reversal IDs and verify durable inventory, reservations and document fingerprints remain identical. Reconcile independently after the retry and migration repeat.

The stock document service is internal. Purchase, sales, transfer, adjustment, count and return workflows are implemented and accepted in their individual increments.
