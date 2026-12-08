# WHMS-06A cross-module assurance

**CLOSED (LOCAL VERIFIED / OWNER ACCEPTED) — 2026-12-08.** The Owner authorized [PR #25](https://github.com/chung6a8m/MyWHMS/pull/25) merge at reviewed HEAD `70489471ba345e4f7873d7a4cd306c3f9eca2e19` on the reported full local qualification, affected-suite regression and independent static review round 3, excluding hosted CI. All seven F25-02 cases and G-PARITY passed on the laptop. The [F25-02 closeout](#f25-02-parity-closeout) records full qualification at `8c9f6f69`; the [F25-03 follow-up](#f25-03-transfer-workbook) records affected-suite qualification at `07437021`, not another 22-group run. See the [Owner-accepted closeout and merge provenance](evidence/WHMS-06A-CLOSEOUT.md). G-DEPLOY remains NOT_VERIFIED.

The initial cross-module qualification covered the golden scenario and the first parity outputs. The original qualification tested application and fixtures at `f73e0d9e56e36ef669a5eba4f3ab09e9aebf8c8c`, based on `main` at `5dc2a067a3ca1519dbbef50a38ecc0d0d2b70965`. The original closeout commit `25e9f5bdd2055f313a5750051490936ba163dfd1` changes only documentation relative to that tested revision. Hosted CI is outside this laptop closeout.

The [entry cases](WHMS-06A-ENTRY.md) define the golden chain and the laptop qualification. The [parity trace](WHMS-06A-PARITY.md) records the pinned source behavior, tested target entry points and the F25-02 mapping.

## Qualified changes

- The golden chain exercises two partial receipts, sales allocation and two deliveries, a two-stage transfer, a customer return, a negative adjustment, scrap and a count with linked compensation. A separate varied-cost product verifies six-place issue rounding and full depletion at the exact remaining value.
- Saved dialogs offer browser print for ten purchase, sales and warehouse document types. The print route checks View, Export and current warehouse grants. A transfer receipt URL identifies its committed receipt revision and retains its original date and value after reversal and re-receipt. The existing purchase and sales return print paths remain part of the regression suite.
- Personal Todo exports saved list summaries and saved checklist items as localized workbooks. The export uses the account in the current session, confirms active ownership, and preserves user-entered text and item order.
- The warehouse dashboard totals physical purchase and sales lines by partner group or category, document state and entered unit. Scope and date filters apply before aggregation. The response transports exact decimal quantities as text.

## Initial laptop results

Windows 10.0.26300, PowerShell 7.7.0, .NET SDK 10.0.404, Node 24.23.0, npm 11.21.3, SQL Server Express LocalDB 15.0.4382.1 at compatibility level 150, and Chrome 158.0.8127.108.

| Cases | Observed evidence | Result |
|---|---|---|
| 06A-GOLD-01–04 | 84 real SQL assertions and six separate-process replay assertions. The dispatch held 30 units worth VND 300,000 in transit. The final stock after count compensation was 62 units in A at VND 620,000 and 28 units in B at VND 280,000, with zero reservations. Exact replay preserved the 11 golden operation identities and the 40 SQL fingerprint groups. | PASS |
| 06A-BASE-01 | 1,730 passing inventory assertions in 24 fixture processes, including golden and replay. Independent oracles exercised 35 mutation scenarios. Fresh, populated staged, direct-upgrade and repeat paths reached 27 migrations through `20261207220000`; historical paths preserved 36 and 40 fingerprint groups. | PASS |
| 06A-BASE-02 | 1,299 HTTP/SQL assertion lines, 155 grouped Chrome checks across ten suites, and 57 separate master-data and 42 warehouse-security contract assertions. The three qualification LocalDB instances were removed and their registrations independently confirmed absent. | PASS |
| 06A-PARITY-01 | The source inventory matched 705 pinned records. The local suite passed 32 document-print HTTP checks and saved both added PDF samples. Text extraction and page bounds passed for all ten PDFs, including the eight return regressions. The same run qualified localized Todo download and owner isolation, and the partner-classification aggregates and their warehouse filters. | PASS for the mapped checks and delivered outputs |
| G-PARITY at the initial revision | The remaining outputs moved into the seven F25-02 cases below. | NOT_VERIFIED at that revision |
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

## F25-02 parity closeout

**LOCAL VERIFIED / G-PARITY PASS — 2026-12-08.** Tested candidate `8c9f6f693a3920455a1fb15fdcaa4b5e12a5d5c6`. All 22 local qualification groups passed, including locked publish, generated-source drift checks, fresh and upgrade migrations, warehouse security, the golden chain, exact replay and the inherited workflow checks. The combined receipt binds the inventory, HTTP and Chrome, Foundation and provenance phases to the same tested candidate. Hosted CI is outside this qualification. G-DEPLOY remains tracked in WHMS-06B. [F25-02 review](https://github.com/chung6a8m/MyWHMS/pull/25#discussion_r4835066107) · [Source trace and case contracts](WHMS-06A-PARITY.md#implementation-and-qualification-cases) · [Feature parity register](../porting/FEATURE_PARITY_MATRIX.md#whms-06a-parity-cases)

| Case | Laptop evidence | Result |
|---|---|---|
| 06A-RECENT-LINES-01 | Independent SQL matched both scoped top-30 confirmed-line feeds, including tied dates and exact quantities and prices. HTTP checked active grants, missing View and live revocation. Chrome opened the exact PO and SO from both localized feeds. | PASS |
| 06A-DOCUMENT-XLSX-01 | SQL reconciled the filtered header rows for all twelve document variants. HTTP verified UI paging independence, View and Export, anonymous denial and same-session warehouse revocation. Chrome downloaded filtered workbooks from the eight workflow grids. | PASS |
| 06A-DOCUMENT-XLSX-02 | SQL reconciled saved lines for all twelve variants, including audit-only counts and historical transfer receipt revisions. Exact decimal and currency text, formula-looking input, and authorization passed. Chrome downloaded all twelve saved line workbooks. The retained downloads for the two document cases include 23 valid XLSX files. | PASS |
| 06A-MASTER-XLSX-01 | Chrome downloaded 32 workbooks across the 16 master and settings grids in vi-VN and en-US. The fixtures compared saved data and filtered results and covered exact prices, taxes and unit conversions, party contacts, and Warehouse View, Export and grants. | PASS |
| 06A-PROFILE-01 | SQL, HTTP and Chrome verified separate first and last names and the per-account company label against native session ownership. Fresh, populated upgrade and repeat migration paths preserved native account facts. | PASS |
| 06A-PROFILE-02 | PNG/JPEG validation, rejected replacement, owner isolation, inactive-session denial and byte-for-byte avatar retrieval passed. A new browser session reloaded the saved avatar. | PASS |
| 06A-PROFILE-03 | Both Chrome profile downloads contained exactly the three localized headings and one saved row. HTTP confirmed formula-like text stays literal and verified forged selectors plus anonymous and inactive denial. | PASS |

The locked candidate contained 563 publish files. The inventory suite recorded 1,730 passing SQL-backed assertions in 24 fixture processes, including 84 golden and 6 replay checks. Fresh history has 28 migrations through `20261207230000`. The application acceptance log records 1,986 passing HTTP, SQL and browser assertion lines. The separately counted Chrome receipts contain 198 groups across 12 suites. Master data and warehouse security also ran 57 and 42 SQL contract assertions, respectively. Independent text extraction and page-bound checks passed on all ten downloaded PDFs.

| Evidence | SHA-256 |
|---|---|
| `MyWHMS.Web.dll` | `0069D954A8A08C0D55364271A58003B0FF5226FF7C2FAA95002ED28C651ADEC4` |
| Publish provenance | `53F35403A650AAAA9E16C7C598C9B86AFCB434A3518053F11264B5C08082EF7C` |
| 22-group qualification receipt | `12E82E297BA22ECB823CB9CBE2A4A2A6453519E0EB18D64268A0AB038EE65EF9` |
| Inventory acceptance receipt | `1DC1F71500D6DF7AD93026524573F2F435C13901244891E6DE646668A4CC3941` |
| HTTP, SQL and Chrome acceptance receipt | `04893C3265930F7DF8B2916A0837A0CAE3E772B07712AADE5C7C69030AAC8107` |
| Foundation receipt | `7DC7BA759DED2DC47B8195587D84ECD48E143CFBD85A98A3850D8EF5AB7ECBF6` |
| Raw laptop ZIP | `85A7B4CCCB779A9772B55F767CFA76D7BDBBCAC07E69830FFBD31BC90164EA26` |
| ZIP checksum manifest | `B0C28F13F9EBAF8C92B8EF80D2C6B5470C1BF830C2875271AF0BD5B157E3F738` |

All 1,055 entries were rehashed from the archive at `%LOCALAPPDATA%/MyWHMS/Evidence/06A-parity/WHMS-06A-G-PARITY-8c9f6f693a39-raw.zip`. The archive includes the candidate and baseline manifests, migration and runtime receipts, Chrome downloads and workbook inspection. The closeout commit changes documentation only relative to the tested candidate.

## F25-03 transfer workbook

**LOCAL VERIFIED — 2026-12-08** at 07437021cf0d9729dbf308b6480f4ed4eedc4817. The reviewed revision prepared a filtered workbook with dispatch state **In transit** at r3 and an effective **Posted** receipt at r4 after Receive committed between the header and history queries.

The export rechecks every selected transfer revision and both warehouse IDs after reading receipt history. A changed selection returns the localized `InventoryDocumentRevisionConflict`, so the operator can reload and export again. The check uses ordinary reads and the existing grant validation while preserving the native list filters, sort order, row limit and transfer workflow lock order. [F25-03 finding](https://github.com/chung6a8m/MyWHMS/pull/25#discussion_r4835619846)

| Deterministic LocalDB interleaving | Result |
|---|---|
| Read Dispatched r3, then commit Receive r4 before reading receipts | The first export requested retry. A fresh HTTP XLSX had a Received r4 dispatch row and a Posted r4 receipt row. |
| Read Received r4, then commit ReverseReceipt r5 before reading receipts | The first export requested retry. A fresh HTTP XLSX had an In transit r5 dispatch row and the original r4 receipt marked Reversed. |

The locked Release publish had 563 files. The full HTTP, SQL and Chrome acceptance passed 2,001 assertion lines, including 11 for F25-03. Chrome receipts recorded 198 grouped checks across 12 suites, including 8 transfer checks. The separate master-data and warehouse-scope contracts passed 57 and 42 assertions. The follow-up reran the application and browser qualification. The original 22-group qualification remains recorded at its F25-02 revision.

| Evidence | SHA-256 |
|---|---|
| Candidate assembly | `4631F60E2CD7325D599015323268A15D0566986F75B7B1986234A073DFF19C51` |
| Publish provenance | `FC07CEA58C0D09DA1E4C3421E3D73EECE94F380C30D8C297BBEF27478023641A` |
| Application acceptance receipt | `35B16301DEC1D11A563AE73545A01062B9A26D72F10C183309900D97B52DC106` |
| Raw laptop ZIP | `D2CB0DA819556B90C357833E6D2CE5A0518EEB349D900F8EA98599779EA48212` |
| ZIP checksum manifest | `32DEE3ED7891AABDA6F73F77219AC2EDD5C837AC5EC2E63EE2CD632042977A02` |

All 145 entries were rehashed from `%LOCALAPPDATA%/MyWHMS/Evidence/06A-review/WHMS-06A-F25-03-07437021cf0d-raw.zip`. The archive includes the reported workbook mismatch on the reviewed revision, both interleavings on the fixed candidate and the Chrome receipts.

## Reproduce the laptop run

Use a committed checkout, PowerShell 7, .NET SDK 10.0.404, Node 24.23.0, npm 11.21.3, SQLCMD, SQL Server Express LocalDB and Chrome. The vendor and source inventory checks use the approved local-only references. Supply a new report directory to preserve earlier attempts. The build cache is optional. Reused builds must pass full SHA and file-inventory verification.

```powershell
$evidence = Join-Path $env:LOCALAPPDATA 'MyWHMS/Evidence/06A-parity'
./tests/qualification/Invoke-Whms05R.ps1 -Increment WHMS-06A `
    -BuildsDirectory (Join-Path $evidence 'builds') `
    -ReportDirectory (Join-Path $evidence ('qualification-' + [guid]::NewGuid().ToString('N')))
```
