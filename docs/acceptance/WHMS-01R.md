# WHMS-01R foundation hardening

The reviewed baseline is `1895730b2871fe2f5acf100dbc4c08e8c034fd17` on `main`, after [WHMS-01A](WHMS-01A.md), [WHMS-01B](WHMS-01B.md) and [WHMS-01C](WHMS-01C.md). The [source mapping](../porting/FEATURE_PARITY_MATRIX.md) covers the shared masters and warehouse security. This increment hardens their Serenity implementations and defines mandatory criteria for Inventory Core and document increments.

The scope and session changes follow `01C-SEC-01` from the mapping. Product, units and alternate conversions follow `01B-UOM-01`. Tax, sequence allocation and currency display follow `01B-NUMBER-01` and `01B-SETTINGS-01`. Historical protections attach to the mapped inventory, costing and document increments through their own acceptance criteria.

## Findings and regression contracts

| Finding | Original behavior and reproduction | Expected candidate behavior and test IDs |
|---|---|---|
| F01-01, P1 | SQL accepted a transactionless invocation of the internal warehouse write guard. The API took a connection, so its locks could expire at the end of the statement. | The write API and allocator require an active Serenity unit of work. Scope checks deny invalid or missing intents and functional permissions, authorize every target in ID order, and preserve target and grant locks until commit or rollback. Test both grant types and `Warehouse/Update` with competing SQL transactions. Read queries retain server-side filtering. `01R-SCOPE-01`–`07`, `01R-TXN-01`, `01C-SEC-01`–`07`. |
| F01-02, P1 | A connection with `@@TRANCOUNT = 0` returned a capture and a second SQL session could change the factor immediately. | Preview and capture have separate interfaces. Capture requires the caller's active transaction. Capture and setup writes lock the product before the conversion. A confirmed snapshot retains the original values. Real SQL tests verify conversion update, delete and base-unit versus conversion-create races, bounds and exact arithmetic. `01R-UOM-01`–`07`. |
| F01-03, P2 | The existing masters are editable. Historical eligibility, unit and currency protections require the corresponding persisted history and dependent policies. | The roadmap requires the historical invariants as entry and exit criteria at their first dependent increment. |
| F01-04, P2 | The existing suite exercised direct user permissions. An account deactivated with the native administration endpoint still had an authenticated session in the lifecycle regression. | Native role and user-role changes, grant restoration and administration lookups are replayed with the existing session. Cookie validation sees account deactivation. The tests assert persisted warehouse state after denied writes. `01R-SEC-01`–`05` and `01R-SCOPE-04`–`07`. |
| F01-05, P2 | In Chrome, the plain price editor sent a Vietnamese decimal string directly to the invariant service field and the save returned `InvalidDecimal`. Tax and factor list columns displayed invariant strings. | The shared editor and list formatter use request-culture separators and preserve digits. HTTP retains exact invariant strings. Price display uses configured precision and currency, independent of edits and storage. UOM validation uses LocalText. Browser tests interact with price, tax and factor screens in both cultures. `01R-I18N-01`–`07`, `01R-UOM-07`. |
| F01-06, P3 | The review called for durable test provenance across the findings and prior-increment regressions. | Record the tested Git revision, assembly hash, environment, raw receipt hashes and cleanup with specific limitations. |

## Historical master data

`F01-03` (P2) is **DEFERRED_WITH_MANDATORY_GATE** for enforcement against historical records. WHMS-01R can protect current product and conversion setup and capture exact quantities and factors in an active transaction. WHMS-02A must establish stable base UOM, historical eligibility, and base currency protection when it creates durable transaction history. WHMS-02C must verify base currency and amount protection for valued history. WHMS-02D and the document increments must write and consume frozen line snapshots. See the [domain contract](../domain/UOM_CURRENCY_LOCALIZATION.md#master-data-invariants-and-dependent-gates) and [increment criteria](../roadmap/INCREMENTS.md).

Owner decisions due in dependent increments include the effect of `Physical` edits for products with history if the flag governs inventory eligibility, and Q-08 tax basis, rounding and valuation bounds. Any migration that changes the meaning of historical base UOM or currency requires separate Owner approval.

## Local replay

Use the pinned .NET SDK, Node and npm, PowerShell 7, SQL Server Express LocalDB, SQLCMD and installed Google Chrome. The browser runner installs the pinned Playwright test dependencies into its disposable directory.

```powershell
$report = Join-Path ([IO.Path]::GetTempPath()) ('mywhms-01r-' + [guid]::NewGuid().ToString('N'))
./scripts/build/Invoke-BuildSmoke.ps1 -ReportDirectory (Join-Path $report 'build')
./tests/masterdata/Invoke-MasterDataAcceptance.ps1 -WarehouseSecurity -Browser `
    -ApplicationDirectory (Join-Path $report 'build/published') `
    -ReportDirectory (Join-Path $report 'acceptance')
./tests/masterdata/Invoke-MasterDataAcceptance.ps1 -BaselineOnly `
    -ReportDirectory (Join-Path $report 'baseline-01a')
python tests/porting/Test-SourceInventory.py
python scripts/vendor/vendor.py verify --ref HEAD
python -m unittest discover -s scripts/vendor -p test_vendor.py
git diff --check origin/main...HEAD
```
