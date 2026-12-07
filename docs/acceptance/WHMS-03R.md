# WHMS-03R commercial workflow hardening acceptance

**CLOSED (LOCAL VERIFIED / OWNER ACCEPTED) — 2026-12-07.** Round-one fixes were qualified at `3ec0f7c528a5e23e627abe9aeb357082fffce486`. The evidence commit changes documentation only. [independent static review round 2](https://github.com/chung6a8m/MyWHMS/pull/16#pullrequestreview-6219139130) accepted the three fixes at `47a300b3e403b8155f27fba2dfe1db9c0130604a`; the Owner authorized merge on that exact HEAD and closeout excluding hosted CI. [PR #16](https://github.com/chung6a8m/MyWHMS/pull/16) merged at `b7f3cff699d86a29420a9332f9d05790bdfa5ca6` with the same reviewed Git tree. See the [closeout receipt](evidence/WHMS-03R-CLOSEOUT.md) for provenance and acceptance boundaries.

The reviewed baseline is `f64f199ec3286f21bceede72b3b7b4a09c039ee7` through migration 1100. [WHMS-03A](WHMS-03A.md) and [WHMS-03B](WHMS-03B.md) retain their Owner-approved local closeouts. WHMS-03R is separately closed on the Owner-authorized local evidence and independent static re-review. Hosted CI was explicitly waived for this closeout; neither hosted nor main runtime PASS is claimed.

## Findings and case mapping

| Finding | Baseline observation | Candidate evidence |
|---|---|---|
| F03-01 | Chrome confirmed revision 1 with persisted quantity 10 in the orders and 1 in the stock documents while the user had entered 15. All four moved to Confirmed at revision 2. | **Fixed locally.** DIRTY-01–06 inspect requests, entered values, acknowledged and competing revisions and SQL state. Each of warehouse, tax, unit, price, source line, row addition and row removal independently gates Confirm where applicable. |
| F03-02 | A delayed PO or SO lookup left the previous source line accessible through Add line. The two orders shared line ID 1 and had different products. | **Fixed locally.** LOOKUP-01–06 use request barriers, including out-of-order replies, source loss, input discard and revocation in the same session. The SQL observer checks that no child was created for the abandoned source. |
| F03-03 | Chrome reissued the exact tentative Post after a competing commit and retained the losing identity after the server reported a replay conflict. | **Fixed locally.** REC-01 remains in the original suites. REC-02–09 cover lost Reverse acknowledgement, an unsent Post, an HTTP 503, a validation rollback, competing bindings, same-session revocation, legacy and malformed entries, and exact replay with the normalized reason. SQL verifies committed and rejected identities, quantities, acquisition amounts, valuation and reservation. |
| F03-04 | With all triggers enabled, SQL 1100 accepted two quantity mutations on terminal sales orders, two header release mutations and a two-row quantity mutation. The probe rolled back each attempt. | **Fixed locally.** The five enabled-trigger probes were rejected with 51118 on fresh, populated 1100 upgrade and repeat. Inventory Core and Sales cover legitimate consumption, reversal, termination, legacy allocations and the Post/Reverse versus Close commit and rollback races. The independent release oracle returned 51926 when the fixture deliberately bypassed the quantity guard. |

The [finding dispositions](WHMS-03R-DESIGN.md) identify the affected code and transaction boundaries.

## Round-one review results

The published application at `c9c1306b55bea91181090efc71b2389927f59d8b` supplied the RED runs for reviewed PR HEAD `c04c1ec1a53778d331e556cc1cfa5c1c4b81c33f`. The [review verification receipt](evidence/WHMS-03R-REVIEW-1.json) records the observed browser requests, persisted revisions, independent SQL assertions and publish SHA.

| Finding | Reviewed candidate | Fixed candidate |
|---|---|---|
| F16-LEGACY-REC | For both Post and Reverse, the two browser dialogs returned Unknown and offered no way to continue. | Chrome exercised replacement completion and an earlier command arriving before the replacement, for both actions in each dialog. The late losing request received `InventoryReplayConflict`. SQL observes one original movement, one linked compensation when applicable, and no operation for either losing tuple. |
| F16-STALE-UNLOCK | Late parent responses restored Add line, Save Draft and Confirm after a committed Cancel and a failed refresh. | Both dialogs retain disabled old controls after the delayed response. Reload uses the acknowledged ID. SQL verifies Cancelled with exactly one revision advance. |
| F16-UPGRADE-SEAL | In an isolated populated 1100 database, two terminal allocations changed from ReleasedQuantity 2 to 1 while their release markers and zero remaining quantities stayed intact. The reviewed 1200 applied, and the independent oracle rejected the sealed records with 51926. | 1200 rejects release-only drift with 51118. Version history remains at 1100, neither guard is installed and all 23 fingerprints remain intact across rejection. The intact fixture then upgrades successfully and passes the same independent oracle. |

The full round-one qualification passed 825 fresh Inventory checks, 12 candidate upgrade checks, 11 separate-process replay checks, eight independent oracle mutations and 705 Foundation, HTTP and Chrome checks. The prior named browser cases were preserved. The 48 additional checks are ten browser groups and 38 independent SQL assertions. The clean archive build, TypeScript, Sergen, Foundation Practice, provenance, source inventory and vendor checks passed.

The tested DLL SHA-256 is `51A793B5CA899ACC2AB3FB462C4973618179B38DF50BE8865140119531B79136`. The round-one laptop archive is `%TEMP%/mywhms-03r-review/WHMS-03R-review-1-evidence.zip` with SHA-256 `017997B2A9742C5913A06446F22A6F6DFEA73E37CCF755BC6DDAFC9DC6CCE5F8`. The laptop run reports all 417 checksums in the archive manifest verified. The independent reviewer inspected the committed JSON receipts, not the full laptop ZIP or its raw checksums; no independent runtime rerun was performed.

## Original candidate results and raw evidence

The original candidate qualification covered application, migration and test inputs at `c9c1306b55bea91181090efc71b2389927f59d8b`.

- The fresh Inventory suite passed 825 checks, including the previous 813 and 12 new checks for the competing Sales Delivery Post and Sales Order Close. The staged and direct paths passed the previous 12 candidate upgrade checks. The separate-process fixture passed all 11 original restart and replay checks. Fresh, staged, direct and repeat paths reached migration `20261207120000`. The populated 1100 upgrade, replay and repeat preserved the applicable 23 table fingerprints. All eight independent oracle mutations returned their expected errors.
- Foundation, authenticated HTTP and Chrome passed 657 checks. The case-name comparison preserved all 583 existing occurrences. WHMS-03R added 40 Chrome groups and 34 independent SQL checks for browser activity across purchasing and sales. The browser qualification exercised Vietnamese and English, same-session revocation and browser reload. The baseline browser reports contain eight counterexamples across all four dialog types.
- Locked restore, Release build and publish, TypeScript and Sergen 10.12.1 generated-source comparisons passed. The qualified publish contains 518 files and 40 application ES modules. The build inputs and artifacts excluded vendor files. The Foundation Practice, three cleanup checks, ten provenance checks, source inventory, strict vendor verification and four vendor regressions passed.

Windows `10.0.26300`, PowerShell `7.7.0`, .NET SDK `10.0.404`, Node `24.23.0`, npm `11.21.3`, SQL Server Express LocalDB `15.0.4382.1` and Chrome `158.0.8127.108` were used. The tested application DLL SHA-256 is `782D5467113F2226E67959D11F1823BACCA41BF500CA90A075B3E5D927DF7EA2`.

The laptop archive is `%TEMP%/mywhms-03r-qualification/WHMS-03R-raw-evidence.zip`. SHA-256 `2E512D6868A100F026063836C7BB751836B8716B7942AA7BF57C6722839A4D38`. All 394 checksums in `manifest.sha256` were verified after packaging. The RED browser and SQL fixtures were run at test input SHA `a381b1f1b22c668d6de02a352601735a3de9e2f4` using the qualified 1100 baseline publish. The only subsequent test change adds the competing delivery Post and sales order Close case.

| Receipt inside the archive | SHA-256 |
|---|---|
| `build/publish-provenance.json` | `BFD587E897047FC2BF0651FC22F747D140F454B0D7FEDBCA51375EB40D90DE2F` |
| `inventory/inventory-acceptance.json` | `253E0964221D95A00BF68BB2D36B47E7F9F44A7989612AAB3A0F3B7BEFF246E9` |
| `foundation/master-data-acceptance.json` | `354044474CFF61CDE9250A782A6204CBF298848CDD5898992DA5879FE82DEE35` |
| `foundation/browser/purchasing/browser.json` | `E597190A076E02259558C53CCFBAD44F05F4560C213911BDF049A0AFB4F049A9` |
| `foundation/browser/sales/browser.json` | `4DE960E80E8FB91376CCF07AFC496DC1D44A246F490969B809A4A2793875440E` |
| `baseline-sql/baseline-terminal-guard.log` | `87B7DBB2A0608349F739DF9286565AA438FE720D2961AB7295F54777ADBDC64C` |

## Migration and review notes

- Migration 1200 leaves existing rows in place and adds enabled guards for sales-owned release facts. An inconsistent terminal marker, terminal remainder or released quantity that disagrees with effective posted deliveries stops migration for reconciliation. Apply migration 1200 with the matching application build. An older application that sets the release action before moving reservation quantities can receive a guard rejection on Close or Cancel after 1200.
- A pending entry written by 1100 has no account binding. After current scoped inspection, an operator can explicitly replace an unresolved entry at the same eligible revision. The new operation uses a fresh identity and the same server revision fence. The dialog keeps the earlier tuple until the outcome is established. A replacement Reverse takes a newly entered reason.

## Reproduction commands

Use .NET SDK 10.0.404, Node 24.23.0, npm 11.21.3, PowerShell 7, SQL Server 2019 LocalDB, SQLCMD and Chrome. Build each baseline with `Invoke-BuildSmoke.ps1 -Qualification -BaselineRef`. Use candidate `Invoke-BuildSmoke.ps1 -Qualification` from the clean application and test revision. The archive source audit compares generated files against the selected archive index, including when building a historical ref from a later checkout.

| Baseline publish | SHA |
|---|---|
| 02C | `1a1a6abf9dd3337051e23cce75d09415ea19b478` |
| 02D | `b754950d4d03dec69b7fc19fc64f0a5d6ef77fe0` |
| 0700 | `999c322e92d60999ed76a4de28092d4c0266603d` |
| 0800 | `3ff2d936a36dd2f2fae10a46e6164bc488be6950` |
| 03A | `1e4f9807ca9256ac0cd880da4e2c8a8a7790fc43` |
| 1100 | `f64f199ec3286f21bceede72b3b7b4a09c039ee7` |

```powershell
./tests/inventory-core/Invoke-InventoryAcceptance.ps1 -TerminalGuardBaseline `
    -PreviousApplicationDirectory "$reports/baseline-1100/published" -ReportDirectory "$reports/baseline-sql"
$migrations = 20261207030000,20261207040000,20261207050000,20261207060000,20261207070000,
    20261207080000,20261207090000,20261207100000,20261207110000
./tests/masterdata/Invoke-MasterDataAcceptance.ps1 -CommercialHardeningBaseline -WarehouseSecurity -Browser -Purchasing -Sales `
    -AdditionalMigration $migrations -ApplicationDirectory "$reports/baseline-1100/published" `
    -ReportDirectory "$reports/baseline-browser"
./tests/inventory-core/Invoke-InventoryAcceptance.ps1 -Increment WHMS-03R `
    -ApplicationDirectory "$reports/candidate/published" `
    -PreviousHead 1a1a6abf9dd3337051e23cce75d09415ea19b478 -PreviousApplicationDirectory "$reports/baseline-02c/published" `
    -DocumentBaselineDirectory "$reports/baseline-02d/published" -BindingBaselineDirectory "$reports/baseline-0700/published" `
    -PurchasingBaselineDirectory "$reports/baseline-0800/published" -SalesBaselineDirectory "$reports/baseline-03a/published" `
    -CommercialBaselineDirectory "$reports/baseline-1100/published" -ReportDirectory "$reports/inventory"
./tests/masterdata/Invoke-MasterDataAcceptance.ps1 -WarehouseSecurity -Browser -Purchasing -Sales `
    -AdditionalMigration ($migrations + 20261207120000) -ApplicationDirectory "$reports/candidate/published" `
    -ReportDirectory "$reports/foundation"
./tests/foundation/Invoke-FoundationPractice.ps1 -ReportDirectory "$reports/foundation-practice"
./tests/foundation/Test-FoundationCleanup.ps1
./tests/masterdata/Test-AcceptanceProvenance.ps1
python tests/porting/Test-SourceInventory.py
python scripts/vendor/vendor.py verify --ref HEAD
python -m unittest discover -s scripts/vendor -p test_vendor.py
```
