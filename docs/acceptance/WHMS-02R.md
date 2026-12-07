# WHMS-02R inventory core hardening

**Initial qualification — 2026-12-07.** The original local run tested application and qualification inputs at `999c322e92d60999ed76a4de28092d4c0266603d`. The original evidence commit changed documentation only. The review follow-up is recorded below.

Reviewed and fetched baseline `b754950d4d03dec69b7fc19fc64f0a5d6ef77fe0` matched `origin/main`, including WHMS-02A through WHMS-02D from PRs #9–#12. All work used the existing checkout. Hosted CI is **OUT_OF_SCOPE**. Owner accepted the local evidence and independent static review on 2026-12-07 and authorized merge and closeout. **CLOSED (LOCAL VERIFIED / OWNER ACCEPTED)** at merge `5d5f93d85acde78ff4b111c149cdc321e544addd`. See the [closeout receipt](evidence/WHMS-02R-CLOSEOUT.md) for exact provenance, review disposition and limitations. At 02R closeout, WHMS-03A entry was pending the applicable Owner decision. Q-12 was subsequently [approved](../decisions/Q-12-PURCHASE-RECEIPT-ROUNDING.md); see [03A entry acceptance](WHMS-03A-ENTRY.md). This does not change the recorded 02R qualification.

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

## Original local results

- The baseline run recorded 12 assertions demonstrating the four review findings. The candidate passed 483 fresh inventory assertions, including all 423 WHMS-02A–02D assertions and 60 WHMS-02R assertions. The 02D and direct 02C upgrade fixtures added 7 and 3 passing assertions respectively. The fresh-process recovery run passed all four existing assertions.
- Fresh, 02D upgrade, direct 02C upgrade and repeat converged on 12 recorded migrations through `20261207070000` at compatibility level 150. Independent quantity, reservation, valuation, document and namespace oracles passed. Eleven persisted table fingerprints matched across the staged upgrade on the pre-migration columns, and across restart, oracle-mutation rollback and repeat on the applicable candidate columns. Disposable qualification databases, instances and scratch directories were removed.
- The foundation suite passed 450 checks, comprising 312 HTTP, 99 real SQL and 39 grouped Chrome checks. Archived qualification passed locked restore, Release build, TypeScript, Sergen 10.12.1, generated-source and dependency-lock checks, and a 490-file publish. Application isolation recorded zero vendor paths in evaluated build inputs and outputs. All 10 provenance cases, four vendor regressions, pinned vendor verification and the Indotalent source inventory passed.
- A preliminary candidate encountered SQL error 1205 during two unrelated concurrent Creates. The deadlock graph showed the frozen-line trigger scanning the dependency index and acquiring shared locks on the other transaction's header. The final migration seeks affected headers by their primary key. Both Creates and the concurrent Post replay passed at the tested SHA. Binding checks use locking ledger reads. Production isolation configurations remain in WHMS-06B.

Environment: Windows `10.0.26300`, PowerShell `7.7.0`, SQL Server Express LocalDB `15.0.4382.1`, .NET SDK `10.0.404`, Node `24.23.0`, npm `11.21.3`, Chrome `158.0.8127.108` and Python `3.14.1`. Tested application DLL SHA-256 is `80ABDB7D1CF24C421D90529ABE53DB33935B50C2204A9408913BFFBCAD52BD51`.

## Original raw evidence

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

## F13-01 review follow-up

The independent review at PR HEAD `c0aff88ef5c3327e8f50ce2230998201cbf7a669` accepted F02-01, F02-02 and F02-04 and identified a remaining F02-03 binding gap. On the qualified 0700 publish, the fixture staged and bound the cases below with SQL Server triggers and constraints enabled. Each probe checked the bound values inside its transaction and checked the original header, snapshots and movements after rollback. [Inline review finding](https://github.com/chung6a8m/MyWHMS/pull/13#discussion_r4821851914)

| F13-01 case | SQL Server 0700 observation |
|---|---|
| Goods Receive with acquisition cost 3 and ledger unit cost 4 | Bound as Posted at revision 3 with quantity 2 and value 6. |
| Original posting carrying another receipt's ledger reversal reference | Bound as Posted at revision 3 with that reference. |
| Reversal with NULL document date | Bound as Reversed at revision 4 with exact compensation. |
| Reversal with document date 2026-12-06 and business date 2026-12-07 | Bound as Reversed at revision 4 with exact compensation. |
| Draft cancellation with a staged snapshot | Bound as Cancelled at revision 2 with a frozen base quantity of 2 and NULL confirmed currency. |

Forward migration `20261207080000` supplements the existing lifecycle trigger at the transition that seals the facts. It applies the existing document oracle's rules for original movement references, receipt unit cost, reversal dates and unconfirmed cancellation snapshots. The migration leaves 0700 and durable rows unchanged. The original document oracle retains its predicates.

**LOCAL VERIFIED — 2026-12-07.** At tested SHA `849860f4602958d8c486ca19fc401db8cd1ff901`, SQL Server rejected all five probes at binding with error 51080. Rollback checks verified the original header, snapshots and movements and the absence of the attempted operation and ledger rows. A valid Draft cancellation retained empty snapshots, and a valid reversal bound the original movement with the current business date. The requalification evidence commit changes documentation only.

- 496 fresh inventory checks passed, preserving the previous 483 and adding 13 F13-01 checks. Twelve upgrade checks passed, including the two exact replays of valid 0700 receipts following migration 0800. The four separate-process recovery checks passed.
- Fresh, direct 02C upgrade, staged 02C/02D/0700 upgrade and repeat all recorded 13 migrations through `20261207080000`. The 11 durable table fingerprints matched across the 0700 to 0800 migration and the post-upgrade replay. Independent SQL oracles, both oracle mutations and cleanup passed. Three baseline publishes were rebuilt from their recorded Git SHAs in the same checkout for the final run.
- Locked restore, Release build, TypeScript, Sergen and the 490-file publish passed. Foundation passed 450 checks. All 10 provenance and four vendor regressions, the source inventory, pinned vendor integrity and application isolation passed. The qualification used the same Windows, LocalDB and tool versions listed above.

The follow-up archive is `WHMS-02R-F13-01-evidence.zip` in the laptop evidence directory `whms-02r-f13-01`. Its SHA-256 is `F12860489819081AFC5F17D058BD05E4973C699074F747341FAC8D7F7EAF6441`. All 282 file checksums in the archive were verified. The tested application DLL SHA-256 is `CB39DA2C596F78496C0FFE8D3A216177453B12C88AF45FEB58B3F639D37B865D`.

| File inside archive | SHA-256 |
|---|---|
| `baseline-reproduction/fixture-binding-baseline.stdout.log` | `FF20F68FE08FA609B780D7D2EA72948871D94E8A4534976F574EA1046780BE28` |
| `inventory/inventory-acceptance.json` | `5F351A200539F4280B74258D58AD7C76428BFDA5C00EB9397FE2EA8E863ED3D3` |
| `inventory/fixture.stdout.log` | `7BA41161BD56A306E0E1574BDAAC93D9AAB204D5C453636F9C008786BD9AD972` |
| `inventory/fixture-binding-upgrade.stdout.log` | `6C884323287A0E8EE7E42FE4D5F737B2BB3E5B908855393563799449F13F70D2` |
| `foundation/master-data-acceptance.json` | `C1B355D69B298007387F5DB8834AAF90C27E498B7A35639ED73CEA38CBD5493A` |
| `candidate-build/publish-provenance.json` | `D7A5532E13A2196871B0806BD60D490E038F2CAADA448D34CBA70A6311E17F3C` |

## Local qualification commands

Use the pinned Node 24.23.0 and npm 11.21.3, .NET SDK 10.0.404, PowerShell 7, LocalDB, SQLCMD and installed Chrome. The baseline publishes were each qualified in the existing checkout with `Invoke-BuildSmoke.ps1 -Qualification` at WHMS-02C merge `1a1a6abf9dd3337051e23cce75d09415ea19b478`, WHMS-02D merge `b754950d4d03dec69b7fc19fc64f0a5d6ef77fe0` and WHMS-02R 0700 qualification SHA `999c322e92d60999ed76a4de28092d4c0266603d`. The qualification runner uses Git archives and disposable SQL databases.

```powershell
./scripts/build/Invoke-BuildSmoke.ps1 -Qualification -ReportDirectory "$reports/candidate"
$inventory = @{
    Increment = 'WHMS-02R'
    ApplicationDirectory = "$reports/candidate/published"
    PreviousHead = '1a1a6abf9dd3337051e23cce75d09415ea19b478'
    PreviousApplicationDirectory = "$reports/baseline-02c/published"
    DocumentBaselineDirectory = "$reports/baseline-02d/published"
    BindingBaselineDirectory = "$reports/binding-baseline/published"
}
./tests/inventory-core/Invoke-InventoryAcceptance.ps1 @inventory -ReportDirectory "$reports/inventory"
./tests/masterdata/Invoke-MasterDataAcceptance.ps1 -WarehouseSecurity -Browser `
    -AdditionalMigration 20261207030000,20261207040000,20261207050000,20261207060000,20261207070000,20261207080000 `
    -ApplicationDirectory "$reports/candidate/published" -ReportDirectory "$reports/foundation"
./tests/masterdata/Test-AcceptanceProvenance.ps1
python tests/porting/Test-SourceInventory.py
python scripts/vendor/vendor.py verify --ref HEAD
python -m unittest discover -s scripts/vendor -p test_vendor.py
git diff --check origin/main...HEAD
```

Run the focused baseline probes using the same inventory parameters with `-BaselineOnly`, leaving out `ApplicationDirectory` and using a fresh report directory.
