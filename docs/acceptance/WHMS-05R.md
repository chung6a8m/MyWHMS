# WHMS-05R business parity hardening and qualification

**Pending local qualification, independent review and Owner acceptance.** This increment addresses four findings against reviewed `main` commit `dd1b9a84f9a83145a61de42b29552b1f60d0cfe9`. Qualification uses the full application schema through migration 2200. Hosted CI is outside the scope of the review. [Findings and evidence](evidence/WHMS-05R-REVIEW.md)

## Local qualification

Use a clean, committed checkout with .NET SDK 10.0.404, PowerShell 7, Node 24.23.0, npm 11.21.3, SQLCMD, SQL Server Express LocalDB 2019 or later, and Chrome. Run from the repository root. The pinned local Indotalent and Serenity Docs references are used under the existing source and vendor gates. Use a fresh report directory, and optionally point `-BuildsDirectory` at previously qualified builds. The runner rechecks all publish files before use.

```powershell
$evidence = Join-Path $env:LOCALAPPDATA 'MyWHMS/Evidence/05R-local'
./tests/qualification/Invoke-Whms05R.ps1 `
    -BuildsDirectory (Join-Path $evidence 'builds') `
    -ReportDirectory (Join-Path $evidence 'qualification')
```

The build runner uses locked restore, Release compilation, TypeScript and Sergen drift checks, and a clean Git archive for each qualified publish. Inventory acceptance runs the inherited chain from WHMS-02C through WHMS-04R, its direct WHMS-02C upgrade, the populated 05B → 05C → candidate path, fresh and repeat migrations, independent SQL oracles, historical fingerprints and command replay in separate processes. HTTP acceptance runs the master data and warehouse security matrix with all commercial and warehouse suites, reports and dashboard, attachments, and private Todo. The Chrome fixtures write browser receipts and print PDF samples under the HTTP report directory. The separate Foundation Practice and source/vendor checks are included in `qualification.json`.

## Acceptance gates

| Gate | Evidence | Status |
|---|---|---|
| G-BOOT, G-VENDOR | Locked Release, Sergen and TypeScript, clean publish, Foundation Practice, pinned source inventory and vendor verification | NOT_VERIFIED on the integrated candidate |
| G-MIG, G-REC | Fresh, populated historical upgrades, migration repeat, separate process replay, and disposable cleanup | NOT_VERIFIED on the integrated candidate |
| G-QTY, G-VAL, G-RES, G-NEG, G-STATE, G-IDEMP, G-TXN, G-CONC, G-REV, G-UOM | Inherited Inventory Core and warehouse/commercial contracts, return mutation tests, SQL reconciliation and fingerprints | NOT_VERIFIED on the integrated candidate |
| G-SEC, G-I18N | HTTP and both Chrome cultures, direct return-print authorization, XLSX XML and attachment round trips | NOT_VERIFIED on the integrated candidate |
