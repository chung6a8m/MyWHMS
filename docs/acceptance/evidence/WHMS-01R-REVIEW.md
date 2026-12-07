# WHMS-01R PR #8 review follow-up

The [independent review](https://github.com/chung6a8m/MyWHMS/pull/8#pullrequestreview-6215297903) examined `7f394ceb78508e8d212b489317276c89e1a3a514`. Both findings passed local qualification at implementation commit `8e9268199517029fdab657eb31685ce49da5e94d`. At that implementation replay the draft was pending independent review. The subsequent [round-2 review and owner-authorized merge closeout](WHMS-01R-CLOSEOUT.md) supersede that historical status; the implementation and final-head receipts remain distinct.

| Finding | Baseline observation | Fix and observed result |
|---|---|---|
| F8-TXN-OWN | The reviewed code accepted a completed unit of work with a live successor on the same wrapped connection, after both commit and rollback. The direct SQL fixture observed accepted warehouse authorization and UOM capture. A stale number allocation advanced the sequence inside the successor. | Bind the original provider transaction before handing off the native unit of work. All 17 ownership assertions passed. They cover rejection of unbound and stale handles, a working successor for authorization, capture and allocation, and persisted sequence and staged snapshot effects after commit or rollback. |
| F8-EVIDENCE | The reviewed runner recorded dirty-input status and the assembly hash. It could reach runtime without establishing that the publish belonged to the recorded SHA. | Qualification snapshots the committed build and test inputs at the recorded SHA. The build writes a full file inventory, and acceptance verifies both the supplied publish and its staged launch copy before .NET or LocalDB starts. The valid-copy case passed and all nine invalid cases were rejected. |

The archived clean build passed locked restore, Release compilation, Sergen 10.12.1, TypeScript, publish and generated-source drift checks. Qualification verified 490 published files, including 133 files under `wwwroot/esm`. Real SQL, HTTP and Chrome passed 450 runtime checks with zero failed or skipped, including 312 HTTP, 57 UOM and numbering SQL, 42 warehouse SQL and 39 grouped browser checks. The prior migration and vendor regressions, WHMS-01A mapping, `git diff --check` and disposable LocalDB cleanup also passed.

The environment used Windows 10.0.26300, PowerShell 7.7.0, .NET SDK 10.0.404, Node 24.23.0, npm 11.21.3, SQL Server Express LocalDB 15.0.4382.1, Chrome 158.0.8127.108 and Playwright 1.65.1. The baseline SQL reproduction used a Release build of the reviewed revision with SHA-256 `EF356DE67F9053EB4210F020E95ADCF77CBEF1352DF76C4DB20C14C7291CDD14`. That reproduction exercised internal contracts. The full HTTP replay exercised the native endpoint paths.

## Retained receipts

The evidence root on the verification machine is `%USERPROFILE%\.codex\evidence\MyWHMS\WHMS-01R\mywhms-01r-review-01730e80e6634c6a934961ac6517b422`. The exact PR-head replay has its own durable `CLOSEOUT.md` at that root. It records the tested commit, assembly, publish and raw evidence-index fingerprints. The independent reviewer can request the files for comparison.

| Relative path | SHA-256 |
|---|---|
| `transaction-red/MasterDataContracts.log` | `0C0385BB43C213283BD6DAA3833D5F51E60AF250F07D3D81A8B8C62330B8C557` |
| `transaction-red/WarehouseSecurityContracts.log` | `A93FAC4292DEEDECB880CE6A3346701214A1BC7CF2A0E5B605C1E422ABBA935F` |
| `transaction-red/cleanup.log` | `5397A0FEEB5745CC7E46D1A0C01E113B3E5ACAFDF98A7FC8A7B7570E92E49A97` |
| `review-candidate/build/publish-provenance.json` | `B968B3EBB07B7D982E77E222CFF91296BE5E66A3590342154D365C54B30850F6` |
| `review-candidate/SHA256.json` | `11A4F62CFC6A62D0A53AF8F1BC32D2B62D7A835998B557D9E795D97383A90E85` |

The implementation replay's assembly SHA-256 was `1A9B30A8C2FE505863A84E63AACC3D1B4C8D8651912978C37FCFE0B7D2C8A8F6`. Its evidence index includes the build and schema logs, accepted publish manifest, HTTP and SQL assertions, Chrome results and screenshots, and all ten provenance test outcomes. Held-back history and production gates keep their prior dispositions. Hosted CI remediation remains outside the scope of this review.
