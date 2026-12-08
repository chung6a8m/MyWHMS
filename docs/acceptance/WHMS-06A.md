# WHMS-06A cross-module assurance

The [entry cases](WHMS-06A-ENTRY.md) define the golden chain and the laptop qualification. The [parity trace](WHMS-06A-PARITY.md) records the pinned source behavior, tested target entry points and remaining differences.

## Reproduce the laptop run

Use a committed checkout, PowerShell 7, .NET SDK 10.0.404, Node 24.23.0, npm 11.21.3, SQLCMD, SQL Server Express LocalDB and Chrome. The vendor and source inventory checks use the approved local-only references. Supply a new report directory to preserve earlier attempts. The build cache is optional. Reused builds must pass full SHA and file-inventory verification.

```powershell
$evidence = Join-Path $env:LOCALAPPDATA 'MyWHMS/Evidence/06A-local'
./tests/qualification/Invoke-Whms05R.ps1 -Increment WHMS-06A `
    -BuildsDirectory (Join-Path $evidence 'qualified-builds') `
    -ReportDirectory (Join-Path $evidence ('qualification-' + [guid]::NewGuid().ToString('N')))
```
