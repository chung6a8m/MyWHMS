# WHMS-02R inventory core hardening

**LOCAL VERIFIED — 2026-12-07.** Tested application and qualification inputs at `999c322e92d60999ed76a4de28092d4c0266603d`. The evidence commit changes documentation only.

Reviewed and fetched baseline `b754950d4d03dec69b7fc19fc64f0a5d6ef77fe0` matched `origin/main`, including WHMS-02A through WHMS-02D from PRs #9–#12. All work used the existing checkout. Hosted CI is **OUT_OF_SCOPE**. Owner acceptance and authorization to merge are pending. WHMS-03A entry requires independent review of the dispositions and the applicable [Owner decision](../decisions/OPEN_DECISIONS.md).

## Source mapping

The pinned Indotalent reference `10d2fb5782cc1a371040a88f02de265c455dd643` maps stock movements and parent status through `InventoryTransactionService`, with receipt and issue handling in its workflow-specific partials. WHMS-02R hardens the existing Serenity services and their immutable posting records. The mappings for order lines, purchase price, Goods Receive and fulfillment remain in the WHMS-03A entry contract. [Source parity register](../porting/FEATURE_PARITY_MATRIX.md) · [Purchase receipt entry contract](../domain/PURCHASE_RECEIPT_ENTRY.md)

## Finding dispositions

| Finding | Real SQL baseline counterexample | Observed candidate result and durable checks |
|---|---|---|
| F02-01 (P2) | A valued WHMS-02C `GoodsReceive/1` with an active reservation survived 02D. The newly confirmed stock document also got ID 1 and Post failed with `InventoryReplayConflict`. The attempted GUID had no rows. | Namespace 0 retains the prior valued operation and reservation. After direct 02C upgrade, Create and Confirm produce ID 1 and Post uses namespace 1, preserving old quantity/value `5.000001/10.000002` and reserved `1.000001`, with the new receipt independently at `2/6`. The staged 02D upgrade preserves all prior facts and verifies retried legacy receipts and a new reversal linked to a legacy posting. Concurrent Create yields two distinct document IDs. |
| F02-02 (P2) | Matching GUIDs let both Post and Reverse replay with revision 0. | Both commands require the original input revision and return their historical result. The suite rejects stale or invalid revisions, another GUID on a committed document, a reused GUID on a different document, and a changed reversal reason. Concurrent and fresh-process retry return the original receipt, with one posting and one compensation when reversed. A Post retry after reversal returns Posted while SQL still records Reversed at its later revision. |
| F02-03 (P2) | A SQL transaction reset Posted to Draft, then changed its frozen quantity from 2 to 3. The baseline probe rolled back. | SQL rejects header reset, fact edits, revision-only changes, invalid confirmation, forged base-unit factor, unrelated binding and ledger extension. Valid actions retain frozen facts. The document oracle checks lifecycle and signed ledger correspondence, base UOM and quantity, cost, negative reason, reservation and original ledger references, operation identity and reversal linkage. Both targeted mutations failed the oracle with 51068 and kept the original fingerprints intact. |
| F02-04 (P2) | The child Create and Update sessions bypassed the parent's lifecycle lock. Each committed the dependency before the parent moved to an unauthorized warehouse. Update also removed an unauthorized old dependency. | The second SQL session waits for the first. After a parent change commits, child Create or Update denies access and persists no relationship change. After parent rollback the child may proceed. Replacement checks both parent scopes. Revocation waits through child commit or rollback, then denies the next request. Child Post commit blocks parent reversal, while rollback leaves the child Confirmed and allows exact compensation of the parent. The fixture checks persisted states, revisions, grants, operation counts and relationships. |

For command and authorization boundaries, see the [document lifecycle](../domain/DOCUMENT_LIFECYCLE.md), [ledger](../domain/STOCK_LEDGER.md) and [security architecture](../architecture/SECURITY_ARCHITECTURE.md).

## Local results

- The baseline run recorded 12 assertions demonstrating the four review findings. The candidate passed 483 fresh inventory assertions, including all 423 WHMS-02A–02D assertions and 60 WHMS-02R assertions. The 02D and direct 02C upgrade fixtures added 7 and 3 passing assertions respectively. The fresh-process recovery run passed all four existing assertions.
- Fresh, 02D upgrade, direct 02C upgrade and repeat converged on 12 recorded migrations through `20261207070000` at compatibility level 150. Independent quantity, reservation, valuation, document and namespace oracles passed. Eleven persisted table fingerprints matched across the staged upgrade on the pre-migration columns, and across restart, oracle-mutation rollback and repeat on the applicable candidate columns. Disposable qualification databases, instances and scratch directories were removed.
- The foundation suite passed 450 checks, comprising 312 HTTP, 99 real SQL and 39 grouped Chrome checks. Archived qualification passed locked restore, Release build, TypeScript, Sergen 10.12.1, generated-source and dependency-lock checks, and a 490-file publish. Application isolation recorded zero vendor paths in evaluated build inputs and outputs. All 10 provenance cases, four vendor regressions, pinned vendor verification and the Indotalent source inventory passed.
- A preliminary candidate encountered SQL error 1205 during two unrelated concurrent Creates. The deadlock graph showed the frozen-line trigger scanning the dependency index and acquiring shared locks on the other transaction's header. The final migration seeks affected headers by their primary key. Both Creates and the concurrent Post replay passed at the tested SHA. Binding checks use locking ledger reads. Production isolation configurations remain in WHMS-06B.

Environment: Windows `10.0.26300`, PowerShell `7.7.0`, SQL Server Express LocalDB `15.0.4382.1`, .NET SDK `10.0.404`, Node `24.23.0`, npm `11.21.3`, Chrome `158.0.8127.108` and Python `3.14.1`. Tested application DLL SHA-256 is `80ABDB7D1CF24C421D90529ABE53DB33935B50C2204A9408913BFFBCAD52BD51`.

## Raw evidence

The laptop archive is `%TEMP%/mywhms-02r-a1aba67cc73d4227bbe395921f5eb1fa/WHMS-02R-raw-evidence.zip`. Its SHA-256 is `508092C56FC6E3F32354448410D96604B937B4FF075068001E4A5FBA3F7CF52C`. It contains the test, migration, SQL oracle, table fingerprint, build, browser and cleanup receipts with a 246-file checksum manifest.

| File inside archive | SHA-256 |
|---|---|
| `inventory/inventory-acceptance.json` | `60B4C17BB33A690FC3485DB70F7791CFE6D744CC875C26429D7AB69526CC3635` |
| `inventory/fixture-baseline.stdout.log` | `61FD09F90271B3899E9B3E164F015F002B6E580C36C275C1956EA5CA65CEB4F0` |
| `inventory/fixture.stdout.log` | `AEDF1EB486905A1C51652863DE29E29B44FE8871B1F238083C9A3E4854DF2F1F` |
| `inventory/fixture-direct-upgrade.stdout.log` | `387E7C109B96D391E4ACDF30374751D8152ACFCB9F9958A1C00E252BC2AD715B` |
| `inventory/fixture-upgrade.stdout.log` | `DCF7B9804021A1BAD85528FC135B68C6E6E1BB9D982FA763C818605BD1FE93A2` |
| `inventory/fixture-restart.stdout.log` | `77BA77A7FF6EBA3388ED495600C4A86CB4D493E9E1AF79A6B8236A2CD9B5DE17` |
| `foundation/master-data-acceptance.json` | `8D20B65E4237B7E50D36CFFE9D629BFAE3D57998CEE412C2BF0F9BA6B6C3BAE1` |
| `build/publish-provenance.json` | `484E9C5CBDBEB7A8C54E68A0339FB0CC75529C06C42804694A821F80B9409DE8` |
| `deadlock-counterexample/deadlock.log` | `6A459402A57196C363641CACA3E1864AB2AD6E397F880A220074568F824CE010` |

## Local qualification commands

Use the pinned Node 24.23.0 and npm 11.21.3, .NET SDK 10.0.404, PowerShell 7, LocalDB, SQLCMD and installed Chrome. The two baseline publishes were each qualified in the existing checkout with `Invoke-BuildSmoke.ps1 -Qualification` at WHMS-02C merge `1a1a6abf9dd3337051e23cce75d09415ea19b478` and WHMS-02D merge `b754950d4d03dec69b7fc19fc64f0a5d6ef77fe0`. The qualification runner uses Git archives and disposable SQL databases.

```powershell
./scripts/build/Invoke-BuildSmoke.ps1 -Qualification -ReportDirectory "$reports/candidate"
$inventory = @{
    Increment = 'WHMS-02R'
    ApplicationDirectory = "$reports/candidate/published"
    PreviousHead = '1a1a6abf9dd3337051e23cce75d09415ea19b478'
    PreviousApplicationDirectory = "$reports/baseline-02c/published"
    DocumentBaselineDirectory = "$reports/baseline-02d/published"
}
./tests/inventory-core/Invoke-InventoryAcceptance.ps1 @inventory -ReportDirectory "$reports/inventory"
./tests/masterdata/Invoke-MasterDataAcceptance.ps1 -WarehouseSecurity -Browser `
    -AdditionalMigration 20261207030000,20261207040000,20261207050000,20261207060000,20261207070000 `
    -ApplicationDirectory "$reports/candidate/published" -ReportDirectory "$reports/foundation"
./tests/masterdata/Test-AcceptanceProvenance.ps1
python tests/porting/Test-SourceInventory.py
python scripts/vendor/vendor.py verify --ref HEAD
python -m unittest discover -s scripts/vendor -p test_vendor.py
git diff --check origin/main...HEAD
```

Run the focused baseline probes using the same inventory parameters with `-BaselineOnly`, leaving out `ApplicationDirectory` and using a fresh report directory.
