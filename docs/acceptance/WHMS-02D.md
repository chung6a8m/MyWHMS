# WHMS-02D posting lifecycle and recovery

**LOCAL VERIFIED — 2026-12-07.** Owner-authorized laptop closeout and merge. Hosted CI is outside the acceptance basis.

The pinned Indotalent baseline `10d2fb5782cc1a371040a88f02de265c455dd643` uses mutable document status and parent-linked inventory transactions. `Core/Application/Features/InventoryTransactionManager/InventoryTransactionService.cs` propagates parent status to movements. MyWHMS separates confirmation and posting, persists frozen line meaning, and writes immutable compensation with permission, warehouse, dependency and reservation checks. Document-specific workflows keep their own state gates. [Source mapping](../porting/FEATURE_PARITY_MATRIX.md) · [Owner decision](../decisions/OWNER_DECISIONS.md#whms-02d-shared-reversal-approved-2026-12-07)

## Implementation and acceptance plan

1. Save, confirm, reopen and post stock-document fixtures. Confirm stores the submitted quantity and unit, exact factor, base unit, base quantity and currency in the document transaction. Verify the stored snapshots after edits or deletion of alternate conversion setup, failed or rolled-back confirmation and exact boundary cases.
2. Test document actions, scopes and revisions. Prove posted lines and movements remain immutable, compensation restores exact signed quantity and value, and unsupported dependency order, reservation restoration and deficit recreation fail. Exercise rollback after both posting and reversal.
3. Simulate lost acknowledgments and start a second process against the same disposable database. Retry committed post and reversal IDs and verify durable inventory, reservations and document fingerprints remain identical. Reconcile independently after the retry and migration repeat.

The stock document service is internal. Purchase, sales, transfer, adjustment, count and return workflows are implemented and accepted in their individual increments.

## Observed inventory results

The laptop verified `7a4d181a55bef98640583c945782ba1bb8947942` using SQL Server 2019 Express LocalDB `15.0.4382.1` at compatibility level 150, Windows `10.0.26300`, PowerShell `7.7.0`, .NET SDK `10.0.404`, Node `24.23.0`, npm `11.21.3` and Sergen `10.12.1`. Closeout changes only documentation, with identical application and fixture inputs.

| Gate | Observed |
|---|---|
| G-STATE and G-SEC | Verified draft edit, confirm, cancel, post and reverse transitions, stale revisions, permission and scope rejection, and denial of a cross-stock reservation reference. |
| G-UOM | A reopened document retained `1000 × 1.234567890 = 1234.567890` after the alternate conversion changed and was removed. Posting used that frozen quantity and kept the exact cost of `2469.135780`. The application rejected an active confirmed base-unit change, and SQL prevented mutation of the frozen line. |
| G-TXN | Rollback preserved the prior document revision, state, amounts and snapshot across confirmation, posting and reversal. An independent focused SQL run also injected an update failure after ledger writes, proved the caller stayed committable and verified the same posting ID succeeded once on retry. |
| G-REV and G-IDEMP | Verified order restoration on delivery reversal, the closed-order guard, child-first dependency order, latest effective valuation and denial of deficit recreation. Two SQL sessions verified a concurrent same-ID reversal waits and returns the leader's committed result with one compensation. The SQL oracle reconciled 11 frozen lines and five compensating movements to their original events. |
| G-REC | A separate .NET process replayed both committed posting and reversal after simulated lost acknowledgments. Four recovery assertions passed, and all 11 inventory, reservation, valuation and document table fingerprints matched. |
| G-MIG | The WHMS-02C baseline rejected the document oracle with error 51060. Native fresh, upgrade and repeat recorded 11 migrations through `20261207060000`. Upgrade retained valued on-hand, its exact basis and active reservation. Repeat preserved all 11 fingerprints. |

The fixture passed 423 assertions, including 67 for WHMS-02D, plus four restart assertions. Independent quantity, reservation, valuation and document SQL oracles all passed. The disposable databases, LocalDB instance and scratch path were removed.

Archived build qualification passed locked restore, TypeScript, Sergen, generated-source and dependency-lock checks and the 490-file publish. The migrated foundation suite passed 450 HTTP, SQL and Chrome checks. Source inventory, pinned vendor integrity, four vendor regressions and 10 provenance checks passed. The supplemental header-failure probe ran eight assertions. Its local log `%TEMP%/mywhms-02d-document-build-d1fb9aa2ef9d4303b648aed4fc3f08cd/focused-fixture.log` has SHA-256 `E65D272DF06875F38B743631770CCD59E224C52CB6E1D323A6EBCA920C513B81`.

Raw evidence under `%TEMP%/mywhms-02d-7a4d181`:

| File | SHA-256 |
|---|---|
| `inventory/inventory-acceptance.json` | `4FAE2B1F0C2B82948C33A3D56196DA1F50C4D87A671E71445E7A48E44857C0DD` |
| `inventory/fixture.stdout.log` | `A27BB81599566802AFA01299324F6398EAB65A33F7F7C2B40687DFBD4FEBEF46` |
| `inventory/fixture-restart.stdout.log` | `77BA77A7FF6EBA3388ED495600C4A86CB4D493E9E1AF79A6B8236A2CD9B5DE17` |
| `build/publish-provenance.json` | `8407F21CF3226D51A2B666F1BDA45803DDA0D180147A22078A91ED918D08FAAD` |
| `masterdata/master-data-acceptance.json` | `2E1558D8EDBF14AA460EFCA152CF0A4B8B53643909E177F3872FDFAA82BADBF9` |
