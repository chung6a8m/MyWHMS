# WHMS-06A cross-module assurance

**LOCAL VERIFIED for cross-module assurance and the delivered parity changes — 2026-12-08.** Full G-PARITY remains **NOT_VERIFIED**. The original qualification tested application and fixtures at `f73e0d9e56e36ef669a5eba4f3ab09e9aebf8c8c`, based on `main` at `5dc2a067a3ca1519dbbef50a38ecc0d0d2b70965`. The original closeout commit `25e9f5bdd2055f313a5750051490936ba163dfd1` changes only documentation relative to that tested revision. Hosted CI is outside this laptop closeout.

The [entry cases](WHMS-06A-ENTRY.md) define the golden chain and the laptop qualification. The [parity trace](WHMS-06A-PARITY.md) records the pinned source behavior, tested target entry points and remaining differences.

## Qualified changes

- The golden chain exercises two partial receipts, sales allocation and two deliveries, a two-stage transfer, a customer return, a negative adjustment, scrap and a count with linked compensation. A separate varied-cost product verifies six-place issue rounding and full depletion at the exact remaining value.
- Saved dialogs offer browser print for ten purchase, sales and warehouse document types. The print route checks View, Export and current warehouse grants. A transfer receipt URL identifies its committed receipt revision and retains its original date and value after reversal and re-receipt. The existing purchase and sales return print paths remain part of the regression suite.
- Personal Todo exports saved list summaries and saved checklist items as localized workbooks. The export uses the account in the current session, confirms active ownership, and preserves user-entered text and item order.
- The warehouse dashboard totals physical purchase and sales lines by partner group or category, document state and entered unit. Scope and date filters apply before aggregation. The response transports exact decimal quantities as text.

## Laptop results

Windows 10.0.26300, PowerShell 7.7.0, .NET SDK 10.0.404, Node 24.23.0, npm 11.21.3, SQL Server Express LocalDB 15.0.4382.1 at compatibility level 150, and Chrome 158.0.8127.108.

| Cases | Observed evidence | Result |
|---|---|---|
| 06A-GOLD-01–04 | 84 real SQL assertions and six separate-process replay assertions. The dispatch held 30 units worth VND 300,000 in transit. The final stock after count compensation was 62 units in A at VND 620,000 and 28 units in B at VND 280,000, with zero reservations. Exact replay preserved the 11 golden operation identities and the 40 SQL fingerprint groups. | PASS |
| 06A-BASE-01 | 1,730 passing inventory assertions in 24 fixture processes, including golden and replay. Independent oracles exercised 35 mutation scenarios. Fresh, populated staged, direct-upgrade and repeat paths reached 27 migrations through `20261207220000`; historical paths preserved 36 and 40 fingerprint groups. | PASS |
| 06A-BASE-02 | 1,299 HTTP/SQL assertion lines, 155 grouped Chrome checks across ten suites, and 57 separate master-data and 42 warehouse-security contract assertions. The three qualification LocalDB instances were removed and their registrations independently confirmed absent. | PASS |
| 06A-PARITY-01 | The source inventory matched 705 pinned records. The local suite passed 32 document-print HTTP checks and saved both added PDF samples. Text extraction and page bounds passed for all ten PDFs, including the eight return regressions. The same run qualified localized Todo download and owner isolation, and the partner-classification aggregates and their warehouse filters. | PASS for the mapped checks and delivered outputs |
| G-PARITY | Document grid and line workbooks, most master-grid spreadsheet actions, the cross-order recent line feed, and some self-service profile outputs still lack a qualified equivalent or an approved disposition. | NOT_VERIFIED |
| G-DEPLOY | Linux deployment and restore drill are tracked in WHMS-06B. | NOT_VERIFIED |

The local PASS covers G-BOOT, G-VENDOR, G-MIG, G-SEC, G-QTY, G-VAL, G-RES, G-NEG, G-STATE, G-IDEMP, G-TXN, G-CONC, G-REV, G-UOM, G-I18N and G-REC within the exercised cases. The locked Release build, TypeScript, Sergen drift and vendor isolation checks passed for the 551-file candidate publish. Vendor verification checked 4,858 Serenity files and both local reference pins.

## Evidence and retry provenance

Twenty groups passed in the integrated run. The Inventory stage reported a copied directory missing under the default Windows temporary path. The Foundation stage stopped at the npm pin after files went missing from the temporary toolchain directory. Both groups passed on the same HEAD with separate temporary roots. The Inventory retry matched the original publish manifest and assembly hashes. The Foundation retry used Node and npm recovered from the checksum-verified pinned Windows distribution. The combined receipt verifies 22 of 22 groups and retains the original failed receipt and both successful retry receipts.

The earlier print preflight at `ce789861ab4ec18c4b7b5bf3457be46ce0c06367` found that the Windows short-date override affected an en-US print. The tested fix uses the selected culture's standard format. HTTP and Chrome confirmed the original and replacement transfer receipts, including authorization after same-session grant revocation. Independent static review also identified the missing-ID error mapping and the need for a stable historical receipt link, both covered by the final HTTP cases.

| Artifact | SHA-256 |
|---|---|
| MyWHMS.Web.dll | `7B37A1CDCE6902679F136B16694F1DC8C2240C71F71443C248848135272B42CF` |
| Publish provenance | `F1D4D08D36926EB4C5E5257777A816AAFCA0B4579B4463FF0D29394AC952D570` |
| Integrated qualification receipt | `6504B37C8010A71335A14BC41CC668CA37DCCA7048475F6209CB2A11FB20968C` |
| Successful Inventory receipt | `8A89C07EC50EBF91BF99D3CA446232DDD6EAC740A3E5A83A57273AC8D1A472B7` |
| Successful Foundation receipt | `BE2A792EF3FBEF7F1708B3A610AB53D664310B3F9C43BDFC8EFBB93FCCF8A095` |
| Raw ZIP | `03F9B4AD8B57036DD5B4732A05606C43B9D09E36727A91FDFF64E61159080CFE` |
| ZIP checksum manifest | `AE2E05BBB902271332DE70CA5FCCD4FB9352E52C8D182455FE7A362B4EF46C93` |

The raw archive is `%LOCALAPPDATA%/MyWHMS/Evidence/06A-local/WHMS-06A-f73e0d9e56e3-raw-evidence.zip`. All 998 entries listed in its manifest were rehashed from the archive. It includes the evidence for both retry stages and the independent PDF extraction checks.

## PR #25 review follow-up

**F25-01 — LOCAL VERIFIED** at `ba1395ab5227f4713561a7cf869283e71d15d91a`. The normal transfer dialog lists durable Receive revisions with receipt date and current receipt status for users holding View, Export and both warehouse grants. The transfer number and committed receipt revision identify each print. A fresh Chrome session selected two reversed same-day receipts from the history and checked each original date, amount and revision. HTTP verified empty history without Export and denied history and direct print after destination-grant revocation. Posting, compensation and the existing effective receipt action retain their prior behavior. [F25-01 review](https://github.com/chung6a8m/MyWHMS/pull/25#discussion_r4835066098) · [F25-01 acceptance case](WHMS-06A-ENTRY.md)

The focused Windows run passed a clean Release build and a 551-file publish, Sergen and TypeScript drift checks, 354 HTTP/SQL assertions, 46 Chrome checks including seven transfer groups, and 57 master-data plus 42 warehouse-scope SQL contract assertions. LocalDB 15.0.4382.1 passed fresh, populated upgrade and repeat migrations. Chrome 158.0.8127.108 saved the transfer PDF, whose extracted revision label, amount and page bounds passed independent checks. The disposable LocalDB registration was confirmed absent after cleanup. This follow-up reran the affected suites. The original 22/22 qualification remains recorded at its tested SHA.

| Follow-up evidence | SHA-256 |
|---|---|
| `MyWHMS.Web.dll` | `CFC54752AADE31162693CB58D0ACE4DDF06E2B0C62A035EE0609D36F23300651` |
| HTTP and SQL receipt | `6932ADC7AFAA2D946534F4CF62A96865B3DE4ACA6031825EA9BE43EE84E162F0` |
| Raw ZIP | `21E06185603CE611E4D736C5776C35EDB95A08F0459AE22DDC203A0AEDBD4D27` |

The tested-revision archive is `%LOCALAPPDATA%/MyWHMS/Evidence/06A-review/WHMS-06A-F25-ba1395ab5227-raw.zip`. All 58 manifest entries were rehashed. The archive includes the preceding failed preflight against the application without receipt discovery and the successful focused replay.

**F25-02 — acceptance backlog recorded.** Seven implementation and qualification cases cover the four remaining parity gaps in the authoritative register. All seven remain **NOT_VERIFIED**. WHMS-06B entry requires full WHMS-06A closure, including disposition of every open G-PARITY case. [F25-02 review](https://github.com/chung6a8m/MyWHMS/pull/25#discussion_r4835066107) · [Implementation and qualification cases](WHMS-06A-PARITY.md#implementation-and-qualification-cases) · [Feature parity register](../porting/FEATURE_PARITY_MATRIX.md#whms-06a-open-parity-cases)

## Reproduce the laptop run

Use a committed checkout, PowerShell 7, .NET SDK 10.0.404, Node 24.23.0, npm 11.21.3, SQLCMD, SQL Server Express LocalDB and Chrome. The vendor and source inventory checks use the approved local-only references. Supply a new report directory to preserve earlier attempts. The build cache is optional. Reused builds must pass full SHA and file-inventory verification.

```powershell
$evidence = Join-Path $env:LOCALAPPDATA 'MyWHMS/Evidence/06A-local'
./tests/qualification/Invoke-Whms05R.ps1 -Increment WHMS-06A `
    -BuildsDirectory (Join-Path $evidence 'qualified-builds') `
    -ReportDirectory (Join-Path $evidence ('qualification-' + [guid]::NewGuid().ToString('N')))
```
