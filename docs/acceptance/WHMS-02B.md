# WHMS-02B reservations and negative stock

**LOCAL VERIFIED — 2026-12-07.** Owner-authorized laptop closeout and merge. Hosted CI is outside the acceptance basis.

Sales order confirmation reserves the full requested base quantity under the approved insufficient-stock rule. Delivery links each movement to its originating reservation. The source separates delivery from its sales order but does not link a stock movement to an order-line allocation. Review `Core/Application/Features/SalesOrderManager/SalesOrderService.cs`, `Core/Application/Features/InventoryTransactionManager/InventoryTransactionService.DeliveryOrder.cs` and `InventoryTransactionService.NegativeAdjustment.cs` at Indotalent `10d2fb5782cc1a371040a88f02de265c455dd643`. Reservation, protected stock and configurable deficit eligibility are selected MyWHMS extensions. [Source mapping](../porting/FEATURE_PARITY_MATRIX.md) · [Owner decisions](../decisions/OWNER_DECISIONS.md#whms-02b-negative-stock-and-reservation-approved-2026-12-07)

## Implementation and acceptance plan

1. Migrate the projection, original and remaining allocation, release disposition, and audit tables. Preserve existing stock. Verify schema, upgrade sentinel, repeated execution and independent balance, ledger, allocation and fulfillment reconciliation.
2. Confirm, consume and release through the active Serenity transaction. Serialize the order first and balance keys in warehouse/product order. Test all-or-nothing confirm, scoped concurrent attempts, partial delivery, protected stock, retry, cancellation and rollback. Verify that reserved stock produces no quantity movement until delivery.
3. Apply the current warehouse/product override, warehouse default and deny fallback. Record scoped configuration changes and require a separate permission and reason to create or deepen a deficit through a negative adjustment. Test protected allocations, committed and rolled-back policy edits, permission and scope, deny with an existing deficit and recovery by receipt.

Internal SQL fixtures exercise the reservation and posting services. Sales orders, delivery documents, adjustment UI and deficit valuation have their own increment contracts.

## Observed inventory results

The laptop verified application and fixtures at `f7ee2378515c900734e17ba0ba43b4752bfc3a8d`. SQL Server 2019 Express LocalDB `15.0.4382.1` ran at compatibility level 150 on Windows `10.0.26300`, using PowerShell `7.7.0`, .NET `10.0.404`, Node `24.23.0`, npm `11.21.3` and Sergen `10.12.1`. The closeout changes only documentation; the application and fixture inputs are identical to the tested revision.

| Gate | Observed |
|---|---|
| G-RES and G-SEC | 81 reservation and scope assertions passed. Confirm allocated all lines or none. Delivery consumed the originating line, release preserved fulfilled quantities, and scoped replay and revocation were enforced. |
| G-NEG | 40 negative-stock assertions passed. Exact override, warehouse inheritance, default denial, separate permissions, reason validation, audit atomicity, actual policy lock wait, signed numeric bounds and receipt recovery were exercised. |
| G-CONC and G-TXN | Independent SQL sessions observed competing confirms and postings wait on the relevant transaction. Injected failures and caller rollback preserved all affected tables. The prior 143 inventory checks also passed. |
| G-MIG | WHMS-02A reconciled on the previous publish and rejected the new oracle with error 51040. Fresh, upgrade and repeat recorded nine versions through `20261207040000`. Upgrade kept a real `5.000001` stock sentinel and set its reservation to zero. Repeat preserved seven stock table fingerprints. |

The independent oracle reported six reservation rows with `1.000001` still reserved and `13.000003` released. Sixteen balance rows totaled `1.000001` reserved, and the linked fulfillment delta was `-1.000002`. The first development migration exposed SQL Server's binding of same-batch constraints to the old table shape. The revised migration adds columns before running the dependent constraint batch and passed the native runner. Both disposable databases and their instance and scratch paths were removed.

The archived qualification build passed locked restore, generator failure detection, Sergen, TypeScript, vendor exclusion, generated-source and dependency-lock checks and a 490-file publish. The foundation regression passed 450 checks across HTTP, real SQL and Chrome.

Raw evidence under `%TEMP%/mywhms-02b-f7ee237`:

| File | SHA-256 |
|---|---|
| `inventory/inventory-acceptance.json` | `4708DDD62868B1BA75A917CA2FBFCE79B6087C15BE7982167350432160CEC9E7` |
| `inventory/fixture.stdout.log` | `DC112BFFFE64D5DB79D0999B0ED7211F55CB268A9E1331E75BE9DDEFE90A3B9C` |
| `build/publish-provenance.json` | `C6FFAFD68BF55DCA1EC40EF9DEE0311511AEB195A0353C51E0515689FEFC49F2` |
| `masterdata/master-data-acceptance.json` | `1BF1513C6CCB1A5ECB564AF51A190682402FDE38CE1A04B0F2BC047F6CC72D8D` |
