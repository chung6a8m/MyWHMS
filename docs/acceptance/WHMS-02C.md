# WHMS-02C warehouse valuation

The source quantity paths at Indotalent `10d2fb5782cc1a371040a88f02de265c455dd643` are `Core/Application/Features/InventoryTransactionManager/InventoryTransactionService.cs` and its receipt, issue and return partials. MyWHMS adds warehouse-level weighted average, a durable provisional basis, oldest-first deficit allocation and original-cost returns. The source tax calculation is mapped separately for PO/SO. [Source mapping](../porting/FEATURE_PARITY_MATRIX.md) · [Owner decisions](../decisions/OWNER_DECISIONS.md#whms-02c-valuation-dates-and-precision-approved-2026-12-07)

## Implementation and acceptance plan

1. Add exact valued ledger fields, the valuation projection and linked deficit settlements with a forward migration. A true upgrade preserves pre-valuation quantities and unknown monetary values. Fence nonempty unvalued stock until approved opening valuation.
2. Calculate warehouse moving average, provisional deficit value, receipt allocation and returns inside the same locked posting transaction. Validate six-place rounding, signed amount limits, zero depletion, consecutive deficits and partial and cross-zero receipts. Reconcile independent signed movements and settlement deltas.
3. Store source and derived posting dates separately with UTC. Freeze base currency and business time zone after history. Verify settings-first and posting-first ordering, rollback, valued zero balance and display-only changes. Retry across the date boundary and verify the original saved operation survives.

Internal fixtures qualify WMS valuation. Purchase and sales order tax totals, transfer workflows and compensating document actions have later acceptance criteria.
