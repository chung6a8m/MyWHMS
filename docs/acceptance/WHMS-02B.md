# WHMS-02B reservations and negative stock

Sales order confirmation reserves the full requested base quantity under the approved insufficient-stock rule. Delivery links each movement to its originating reservation. The source separates delivery from its sales order but does not link a stock movement to an order-line allocation. Review `Core/Application/Features/SalesOrderManager/SalesOrderService.cs`, `Core/Application/Features/InventoryTransactionManager/InventoryTransactionService.DeliveryOrder.cs` and `InventoryTransactionService.NegativeAdjustment.cs` at Indotalent `10d2fb5782cc1a371040a88f02de265c455dd643`. Reservation, protected stock and configurable deficit eligibility are selected MyWHMS extensions. [Source mapping](../porting/FEATURE_PARITY_MATRIX.md) · [Owner decisions](../decisions/OWNER_DECISIONS.md#whms-02b-negative-stock-and-reservation-approved-2026-12-07)

## Implementation and acceptance plan

1. Migrate the projection, original and remaining allocation, release disposition, and audit tables. Preserve existing stock. Verify schema, upgrade sentinel, repeated execution and independent balance, ledger, allocation and fulfillment reconciliation.
2. Confirm, consume and release through the active Serenity transaction. Serialize the order first and balance keys in warehouse/product order. Test all-or-nothing confirm, scoped concurrent attempts, partial delivery, protected stock, retry, cancellation and rollback. Verify that reserved stock produces no quantity movement until delivery.
3. Apply the current warehouse/product override, warehouse default and deny fallback. Record scoped configuration changes and require a separate permission and reason to create or deepen a deficit through a negative adjustment. Test protected allocations, committed and rolled-back policy edits, permission and scope, deny with an existing deficit and recovery by receipt.

Internal SQL fixtures exercise the reservation and posting services. Sales orders, delivery documents, adjustment UI and deficit valuation have their own increment contracts.
