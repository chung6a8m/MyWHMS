# WHMS-05R business parity hardening and qualification

**CLOSED (LOCAL VERIFIED / OWNER ACCEPTED) — 2026-12-08.** [Independent static review round 3](https://github.com/chung6a8m/MyWHMS/pull/24#pullrequestreview-6232577683) accepted all seven findings within scope and the Owner authorized merge at the exact reviewed HEAD. [Owner-accepted closeout](evidence/WHMS-05R-CLOSEOUT.md). The tested application and test revision is `62d7c72c77e6a23a4fbda539bed7ffac7c659dd9`, based on reviewed `main` commit `dd1b9a84f9a83145a61de42b29552b1f60d0cfe9`. Qualification uses the full application schema through migration 2200. Hosted CI is OUT_OF_SCOPE by Owner waiver; main runtime was not independently rerun. [Merged PR #24](https://github.com/chung6a8m/MyWHMS/pull/24) · [Findings and evidence](evidence/WHMS-05R-REVIEW.md#independent-review-round-2)

## Local qualification

The command and versions below describe the recorded 05R revision. For a new full run from the DEV-02B checkout, use the active checkout's exact toolchain, an owned version-2 cache in `-BuildsDirectory` and a separate short `-ScratchRoot`. The full runner prepares the same historical sources through the active-toolchain overlay and records new publish provenance. [Current qualification workflow](../engineering/WHMS-DEV-02.md#dev-02b--selected-execution-and-shared-artifacts)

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
| G-BOOT, G-VENDOR | Locked Release, Sergen and TypeScript, clean publish, Foundation Practice, pinned source inventory and vendor verification | PASS locally |
| G-MIG, G-REC | Fresh, populated historical upgrades, migration repeat, separate-process replay, and disposable cleanup | PASS locally |
| G-QTY, G-VAL, G-RES, G-NEG, G-STATE, G-IDEMP, G-TXN, G-CONC, G-REV, G-UOM | Inherited Inventory Core and warehouse/commercial contracts, return mutation tests, SQL reconciliation and fingerprints | PASS locally |
| G-SEC, G-I18N | HTTP and both Chrome cultures, direct return-print authorization, XLSX XML and attachment round trips | PASS locally |

## Observed results

- Locked restore and Release build used .NET SDK 10.0.404. TypeScript, Sergen 10.12.1 generated-source verification and clean-archive publish passed. The qualified publish contains 543 files. The source inventory verified 705 records, and vendor integrity verified 4,858 Serenity files and both local-only pins.
- SQL Server Express LocalDB `15.0.4382.1` qualified fresh, populated historical, direct WHMS-02C, and repeat paths. `VersionInfo` contains 27 entries, ending in `20261207200000`, `20261207210000` and `20261207220000`. The populated 2000 → 2200 path preserved 36 fingerprint groups. The 05C → candidate path and historical replay each preserved 40 groups. Inventory, HTTP and Foundation receipts record successful database and instance cleanup. A separate check confirmed all three LocalDB registrations were absent.
- Inventory recorded 1,640 passing assertion lines across 22 fixture processes, including 964 in the full fresh Inventory Core fixture and 67 in the warehouse hardening fixture. The commercial-return contract recorded 81 assertions and five separate-process replay assertions on each of three paths. Independent SQL executed 35 mutation scenarios, including five return history corruptions and one enabled-guard control.
- The round-2 main HTTP fixture recorded 1,244 HTTP/SQL assertion lines and 151 grouped Chrome checks across ten suites. The separate master-data and warehouse security contract fixtures recorded 57 and 42 additional assertion lines. Chrome `158.0.8127.108` ran the applicable `vi-VN` and `en-US` workflows. The return suites produced eight PDF samples that passed independent text and layout extraction.
- The attachment suite passed 102 WHMS-05R content assertions, including three PDF budget rejections and ten malformed sheet identity cases. The 17 PDF admission assertions checked SQL connection release under saturation, retryable HTTP responses, cancellation and timeout cleanup, unchanged SQL on rejection, same-session grant revocation, and an exact-byte round trip afterward. The process check confirmed zero remaining PDF workers. [Round-2 finding and evidence](evidence/WHMS-05R-REVIEW.md#independent-review-round-2)

## Closeout boundary

The reported local results above are accepted by the Owner; they were not independently replayed or checked against raw laptop artifacts. The final tested-to-reviewed delta is documentation-only, and the reviewed and merged trees match. See the [closeout receipt](evidence/WHMS-05R-CLOSEOUT.md) for provenance, final dispositions and evidence limits. Full G-PARITY and G-DEPLOY remain NOT_VERIFIED. WHMS-06A is next for entry design; physical printing and the interactive OS dialog, production Linux/capacity, and total PDF worker RSS are not qualified here.
