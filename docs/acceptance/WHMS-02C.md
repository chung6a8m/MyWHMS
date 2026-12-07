# WHMS-02C warehouse valuation

**LOCAL VERIFIED — 2026-12-07.** Owner-authorized laptop closeout and merge. Hosted CI is outside the acceptance basis.

The source quantity paths at Indotalent `10d2fb5782cc1a371040a88f02de265c455dd643` are `Core/Application/Features/InventoryTransactionManager/InventoryTransactionService.cs` and its receipt, issue and return partials. MyWHMS adds warehouse-level weighted average, a durable provisional basis, oldest-first deficit allocation and original-cost returns. The source tax calculation is mapped separately for PO/SO. [Source mapping](../porting/FEATURE_PARITY_MATRIX.md) · [Owner decisions](../decisions/OWNER_DECISIONS.md#whms-02c-valuation-dates-and-precision-approved-2026-12-07)

## Implementation and acceptance plan

1. Add exact valued ledger fields, the valuation projection and linked deficit settlements with a forward migration. A true upgrade preserves pre-valuation quantities and unknown monetary values. Fence nonempty unvalued stock until approved opening valuation.
2. Calculate warehouse moving average, provisional deficit value, receipt allocation and returns inside the same locked posting transaction. Validate six-place rounding, signed amount limits, zero depletion, consecutive deficits and partial and cross-zero receipts. Reconcile independent signed movements and settlement deltas.
3. Store source and derived posting dates separately with UTC. Freeze base currency and business time zone after history. Verify settings-first and posting-first ordering, rollback, valued zero balance and display-only changes. Retry across the date boundary and verify the original saved operation survives.

Internal fixtures qualify WMS valuation. Purchase and sales order tax totals, transfer workflows and compensating document actions have later acceptance criteria.

## Observed inventory results

The laptop verified `097860b691b26a216b74235ff87b6bb81990a58c` using SQL Server 2019 Express LocalDB `15.0.4382.1` at compatibility level 150, Windows `10.0.26300`, PowerShell `7.7.0`, .NET SDK `10.0.404`, Node `24.23.0`, npm `11.21.3` and Sergen `10.12.1`. The closeout adds documentation only, with identical application and test inputs.

| Gate | Observed |
|---|---|
| G-VAL and G-NEG | The fixture verified warehouse moving averages, exact final depletion, signed overflow, midpoint-to-even, oldest-first settlement, cross-zero recovery, a valid zero basis and denial with a missing basis. Independent SQL reconciled 72 valued movements, six settlements totaling −32.000000 and 28 valued balances. Two open zero-value lots from the negative-stock boundary fixtures reconciled as well. |
| G-VAL returns | Linked purchase and sales returns used original cost. Quantity caps and inconsistent residual values rejected without changing stock. |
| G-UOM, G-CONC and G-TXN | Currency and time zone guards held across first-history races, rollback and zero balance. Display settings preserved the stored monetary amounts. A fixed UTC clock exercised the business date around local midnight, and replay kept the original timestamp and dates. |
| G-MIG | The WHMS-02B baseline rejected the valuation oracle with error 51050. Fresh, upgrade and repeat recorded ten migrations through `20261207050000`. Upgrade preserved `5.000001` pre-valuation on hand and `1.000001` reserved with unknown monetary amounts. An application check rejected new costing on an unvalued nonzero balance. Nine stock tables retained their fingerprints on repeat. |

The inventory fixture passed 356 assertions, including 92 WHMS-02C checks. The SQL oracle initially compared posting and UTC calendar dates, which failed at the deliberately tested local-midnight boundary. The corrected oracle checks the UTC date range and the fixed-clock fixture checks the exact company-zone conversion. The runner removed its disposable databases and instance.

Archived build qualification passed locked restore, TypeScript, Sergen, generated-source and dependency-lock checks and the 490-file publish. The migrated foundation suite passed 450 HTTP, SQL and Chrome checks.

Raw evidence under `%TEMP%/mywhms-02c-097860b`:

| File | SHA-256 |
|---|---|
| `inventory/inventory-acceptance.json` | `A11E098F6AE8DC8CBEB7ACF9082A1EC6FD88B1049FDE1D928C5F544319E2A311` |
| `inventory/fixture.stdout.log` | `2F634D80CF8A2843928C6C0E247910704E196FA37A0B07162216F5DE3D6D2BC1` |
| `build/publish-provenance.json` | `2B18775DB390A33C5ED53B077146BB5A66C9A76ED4B53A4F9C5D519441C18BE0` |
| `masterdata/master-data-acceptance.json` | `1A627215E22A2F34E53C8C8CDB68C376CDF111C9F676455D84ECE9F163AA610C` |
