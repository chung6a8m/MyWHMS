# WHMS-03A purchase order and goods receipt acceptance

**CLOSED (LOCAL VERIFIED) — 2026-12-07.** Candidate `1e4f9807ca9256ac0cd880da4e2c8a8a7790fc43` passed on Windows `10.0.26300`, PowerShell `7.7.0`, SQL Server Express LocalDB `15.0.4382.1` at compatibility level 150, and Chrome `158.0.8127.108`. The Owner authorized laptop-based closeout and merge. Hosted CI is outside the closeout basis.

[PR #14](https://github.com/chung6a8m/MyWHMS/pull/14) merged at `fb3114d193ad52c634c75e42f8674a9dd06899ba`. The merge tree matches PR HEAD `a957a54085f079c45e95149e8f5044792b4bc204`. The tested-to-merge application and fixture inputs are identical.

See the [entry design and source mapping](WHMS-03A-DESIGN.md), [entry cases](WHMS-03A-ENTRY.md) and [Owner approval](../decisions/OWNER_DECISIONS.md#whms-03a-workflow-scope-approved-2026-12-07).

## Results and evidence

- Inventory passed 671 fresh checks (496 WHMS-02R, 28 amount posting, 147 purchasing), 12 candidate upgrade checks, and eight separate-process restart checks. The staged path replayed two receipts on the 0800 baseline and preserved the pre-purchasing 11-table fingerprints. Fresh and repeat reached 15 migrations through `20261207100000`. The run preserved 17 stock, purchasing and sequence fingerprints across restart and repeat and detected two document and three purchase oracle mutations. The independent oracle reconciled 31 effective receipt lines. LocalDB, qualification databases and scratch inputs were cleaned up.
- The foundation and purchase suite passed 514 checks. The 450 prior checks comprise 312 HTTP, 99 SQL contract and 39 browser groups. WHMS-03A added 60 authenticated HTTP checks and four Chrome workflow groups. Both browser locales and the lost-response retry were exercised on the qualified publish.
- Locked restore, Release build, TypeScript, generated sources, Sergen `10.12.1` and a 502-file publish passed. Sergen produced 25 files in an isolated schema scaffold trial. The shipped Rows and commands add scoped joins, exact transport and transaction-bound lifecycle logic, and ServerTypes are generated. Evaluated compiler and publish inputs contained zero vendor paths. Source inventory, four vendor regressions and ten provenance checks passed.
- An independent sub-agent reviewed warehouse scope, transition/retry binding, Q-12 arithmetic and reversal guards. The review found an input validation gap for a reversal reason. The candidate rejects control characters before preserving and submitting the operation identity, consistent with the server rule. The later test-only change added explicit seed expectations for the two new numbering rows after the original pre-purchasing oracle failed at 51017. Both inventory and foundation passed on the new revision.

The tested `MyWHMS.Web.dll` SHA-256 is `51671269CB7D354E287E706F114FDB5D72A64013E98D2B827BA3C8C62BB26659`. The laptop evidence archive is `%TEMP%/mywhms-03-qualification/WHMS-03A-LOCAL-VERIFIED.zip` with SHA-256 `5ED3E3319EE0A9F183206D8DA7E46040D4CFD82055D381D2DC0FBC07F5624246`. Its 263 file checksums were verified.

| File inside archive | SHA-256 |
|---|---|
| `build/publish-provenance.json` | `854FF45E0E32D66931D32B9249DD7D70CD7B392456D0DEAAE10CB257A537EE7A` |
| `inventory/inventory-acceptance.json` | `68C391D7FB4F9CF5BD27920B5BB1CD9E0C400C287A8D88AFE0017010795BD282` |
| `foundation/master-data-acceptance.json` | `E845131C9D88B0B9110C59895E34F4B8E0EB0FDF03DBC59B47CE3BA1117F0578` |
| `foundation/browser/purchasing/browser.json` | `0546E0F6356109F9A0365C8DA0CB8936F2612BEEF83BA9BB85346950947968FC` |

## Cases and fixtures

| Acceptance IDs | Fixture and observation |
|---|---|
| STATE-01, CLOSE-01 | `PurchaseWorkflowContracts` checks the revision and transition matrix. Short close retains the original allocations and the commercial residual, with equal inventory fingerprints before and after the final order transition. |
| ALLOC-01–04, UOM-01, TAX-01 | `InventoryReceiptAmountContracts` and `PurchaseWorkflowContracts` cover the 100/3 allocation, 20.000000 value for 12 base units with 1.666667 descriptive cost, zero price, midpoint allocation, upper precision boundaries, alternate conversion edits, historical base-unit and currency checks, independent multi-line totals and one subtotal tax. |
| CONC-01–02, TXN-01 | Separate connections race for receipt capacity and exercise Post versus Close/Cancel and Reverse versus Close under commit and rollback. SQL failures at lifecycle binding and outer transaction rollback preserve the recorded state and allow exact retries. |
| REV-01–02 | Reversal rejects a non-suffix receipt and verifies original signed compensation, reallocation after reversal, dependent documents, later valuation, deficit and reservation protection. |
| IDEMP-01, REC-01 | Separate-process replay returns the same revisions, operation identities and allocated amounts, even after reversal. Wrong payload, permission and scope cases reject. The browser fixture drops a committed posting response and reloads before submitting the original tuple. |
| SEC-01, UI-01 | `PurchaseSecurityMatrix` exercises authenticated Serenity routes, distinct action permissions, warehouse-scoped list/detail/selection, same-session grant and permission revocation, and denied-write SQL checks. `purchasing.mjs` exercises the real Vietnamese and English pages, exact decimal payloads, confirmation, partial receipt, committed value, lost acknowledgment, reversal and short close. |
| MIG-01, ORACLE-01 | The inventory runner applies the fresh, staged 02R upgrade, direct 02C upgrade and repeat paths. It verifies price-only facts and binding replay, independent quantity/reservation/valuation/document/purchasing oracles and isolated oracle mutations. |

The approved workflow uses one warehouse per PO and receipt. The receipt rejects repeated source lines within one document. Cross-warehouse receipt races and multiple allocations to the same source line within one document are outside this workflow. Reports and printed documents remain in WHMS-05B. Production deployment qualification remains in WHMS-06B.

## Qualification commands

Run the archive build with the pinned .NET SDK 10.0.404, Node 24.23.0 and npm 11.21.3. Use PowerShell 7, SQL Server 2019 LocalDB, SQLCMD and installed Chrome. The baseline publishes come from committed archives prepared with `Invoke-BuildSmoke.ps1 -Qualification -BaselineRef`.

```powershell
./scripts/build/Invoke-BuildSmoke.ps1 -Qualification -ReportDirectory "$reports/candidate"
./tests/inventory-core/Invoke-InventoryAcceptance.ps1 -Increment WHMS-03A `
    -ApplicationDirectory "$reports/candidate/published" `
    -PreviousHead 1a1a6abf9dd3337051e23cce75d09415ea19b478 -PreviousApplicationDirectory "$reports/baseline-02c/published" `
    -DocumentBaselineDirectory "$reports/baseline-02d/published" -BindingBaselineDirectory "$reports/baseline-0700/published" `
    -PurchasingBaselineDirectory "$reports/baseline-0800/published" -ReportDirectory "$reports/inventory"
./tests/masterdata/Invoke-MasterDataAcceptance.ps1 -WarehouseSecurity -Browser -Purchasing `
    -AdditionalMigration 20261207030000,20261207040000,20261207050000,20261207060000,20261207070000,20261207080000,20261207090000,20261207100000 `
    -ApplicationDirectory "$reports/candidate/published" -ReportDirectory "$reports/foundation"
./tests/masterdata/Test-AcceptanceProvenance.ps1
python tests/porting/Test-SourceInventory.py
python scripts/vendor/vendor.py verify --ref HEAD
python -m unittest discover -s scripts/vendor -p test_vendor.py
```
