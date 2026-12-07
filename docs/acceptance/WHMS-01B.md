# WHMS-01B master data acceptance

Source mapping starts with the [WHMS-01A parity register](../porting/FEATURE_PARITY_MATRIX.md). The application uses native Serenity grids, dialogs, handlers and permissions. Sergen `10.12.1` produced the 16 starting modules from the isolated migrated schema. The relevant Serenity serialization, save handler and generator source blobs match release commit `1ff34a2e903ae8c06a76a7d2699fe62137633873`.

## Contract exercised locally

| Test | Expected |
|---|---|
| `01B-MIG-01` | A fresh database and a true WHMS-01A upgrade have the new schema and seed rows. Repeat leaves version history and sentinel data intact. The schema oracle rejects the baseline. |
| `01B-MASTER-01` | Native routes persist named masters, products, parties and contacts. Contact filters match the selected parent. Unauthorized requests and deletion of referenced rows fail. |
| `01B-UOM-01` | Alternate units use a positive and exact decimal factor. The base unit has factor one and an alternate conversion cannot redefine it. Captured values retain their original factor when setup changes. Overflow, unsupported units and inexact base quantities fail. |
| `01B-NUMBER-01` | Number allocation uses the same SQL transaction as the save. Concurrent commits have distinct numbers. Rollback releases the allocation. The sequence endpoint only exposes read operations. |
| `01B-SETTINGS-01` | A single company row supplies editable base currency, display decimals and business time zone. Tax rate is a decimal. A second singleton and mutable sequence requests are rejected. |
| `01B-I18N-01` | Vietnamese is the default and English remains available. The product grid uses request culture and configured precision/currency. Edit values travel as invariant decimal strings and round-trip exactly. |

## Reproduce

Use .NET SDK `10.0.404`, .NET and ASP.NET Core `10.0.15`, Node `24.23.0`, npm `11.21.3`, PowerShell 7 and SQL Server Express LocalDB. The receipt records the tested HEAD, SQL version, assembly hash, source drift, raw fixture output and cleanup. The SQL verification uses a new LocalDB instance and synthetic data.

```powershell
$report = Join-Path ([IO.Path]::GetTempPath()) ('mywhms-01b-' + [guid]::NewGuid().ToString('N'))
./scripts/build/Invoke-BuildSmoke.ps1 -ReportDirectory (Join-Path $report 'build')
./tests/masterdata/Invoke-MasterDataAcceptance.ps1 `
    -ApplicationDirectory (Join-Path $report 'build/published') `
    -ReportDirectory (Join-Path $report 'acceptance')
```

The .NET UOM helper returns a snapshot of the input quantity/unit, base unit, factor and base quantity. The document modules will persist those values at confirmation. This increment exercises capture, consistency and the decimal boundaries. Document audit timestamps, business dates, currency locking after transaction history and tax valuation rules remain in their dependent increments. Until Q-08 resolves the valuation rounding policy, the helper rejects conversion results outside the supported scale.
