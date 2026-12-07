# WHMS-03B sales order and delivery acceptance

**CLOSED (LOCAL VERIFIED) — 2026-12-07.** Candidate `e4a62aa42652f407613b6c03fdf9d7ef7810476c` passed on Windows `10.0.26300`, PowerShell `7.7.0`, .NET SDK `10.0.404`, Node `24.23.0`, npm `11.21.3`, SQL Server Express LocalDB `15.0.4382.1` at compatibility level 150, and Chrome `158.0.8127.108`. The Owner authorized laptop-based closeout and merge. Hosted CI is outside the closeout basis.

The [design and source mapping](WHMS-03B-DESIGN.md) record the upstream pin, approved single-warehouse lifecycle and target behavior. [Owner approval](../decisions/OWNER_DECISIONS.md#whms-03b-sales-and-delivery-workflow-approved-2026-12-07)

## Results and evidence

- Inventory passed 813 fresh SQL checks (671 earlier and 142 sales), 12 candidate upgrade checks and 11 separate-process restart checks. The staged upgrade ran 141 purchase fixture checks on the WHMS-03A publish, left 30 effective receipts and preserved the 17 pre-sales inventory and purchase fingerprints. Fresh, direct and staged upgrade, and repeat reached 16 migrations through `20261207110000`. The run preserved all 23 applicable fingerprints across restart and repeat.
- The sales oracle reconciled 23 sales orders, 19 reservation ownerships, 14 original shipment lines and four reversed lines, leaving 14 effective base units in the fixture. Both document and all six purchase and sales oracle mutations were detected. The sales mutations returned 51925, 51926 and 51928 for source, release and valuation corruption. The disposable qualification databases and scratch inputs were removed.
- The foundation, commercial HTTP and browser suite passed 583 checks. It preserved all 514 checks from WHMS-03A and added 65 authenticated HTTP checks and four Chrome workflow groups. Chrome reopened Vietnamese and English records and replayed a delivery after a simulated lost response. The prior purchasing browser replay passed with the shared document controls.
- Locked restore, Release build, TypeScript, Sergen `10.12.1`, generated-source comparison, source inventory, four vendor regressions and ten provenance checks passed. The native scaffold trial generated 25 files for the two reviewed sales tables. The qualified publish contains 518 files and 40 entry modules. Evaluated compiler, TypeScript and publish inputs contained zero vendor paths.

The tested `MyWHMS.Web.dll` SHA-256 is `759500369735ABD61ED82B1B8A86AF22F9063CE76A8BFF65C8974E64FFD6171D`. The laptop evidence archive is `%TEMP%/mywhms-03-qualification/WHMS-03B-LOCAL-VERIFIED.zip` with SHA-256 `0DDD36E6E4171C4E415A4882A6E4FDF5EA2824824EDF1654EAEE1B26028778A8`. Its 311 file checksums were verified.

| File inside archive | SHA-256 |
|---|---|
| `build/publish-provenance.json` | `2629F764B15E90FB64DCBA6BF31BBB5ABC4732609D297370D5E736CC969D6EA6` |
| `inventory/inventory-acceptance.json` | `8FE5B9604A3CAC2E7AA52EACAFB66B0D81E9070A5B2AED2EF49E9448729F707F` |
| `foundation/master-data-acceptance.json` | `85B93FAB4D214B2AF8438BD04D0EAF9DAED575457D7F8645969735129975FF61` |
| `foundation/browser/sales/browser.json` | `8E4D3E76943617806B347D825EFC42A26EDE74C7F5111492509B7A4B6A28670D` |

## Cases and fixtures

| Acceptance IDs | Fixture and observation |
|---|---|
| STATE-01–02, RES-01–03 | `SalesWorkflowContracts` exercises all-or-nothing confirmation, duplicate products aggregated by stock key, partial and full delivery, close and cancel with effective deliveries, outstanding deliveries blocking order termination, and release of only the unconsumed amount. |
| QTY-01, VAL-01, TAX-01, UOM-01 | The real SQL fixture observes the actual outbound quantity and moving-average value, exact frozen price, subtotal tax and conversion snapshots, conversion changes and overdelivery rejection. The stock value uses the warehouse cost. |
| CONC-01–02, TXN-01 | Independent connections race competing confirmations and post versus order termination. A failure while confirming rolls back the claim, order snapshots and balance reservation. |
| REV-01–02, IDEMP-01, REC-01 | Whole delivery reversal restores the exact originating lines and rejects an ending order or a later effective valuation. Separate-process replay returns the original command result with identical persisted effects. |
| SEC-01, UI-01 | `SalesSecurityMatrix` exercises action permissions, wrong warehouse, scoped selection and detail reads, same-session revocation, retry and independent SQL checks. `sales.mjs` exercises both languages, ordered quantity and tax, partial shipment at inventory cost, lost-response retry, reversal, release and reopen. |
| MIG-01, ORACLE-01 | The staged upgrade leaves effective purchasing history intact, preserves legacy reservation IDs and verifies collision handling. The independent sales oracle checks source identities, attributed delivery and reversal quantities, reservation state and warehouse value. Targeted mutations exercise the source, release and value predicates. |

The approved scope uses one warehouse per order. Each delivery has at most one line for each originating order line. Commercial returns, reports and printed documents have separate roadmap increments.

## Independent review

| Finding | Resolution at `e4a62aa42652f407613b6c03fdf9d7ef7810476c` |
|---|---|
| F03B-01 | The shared reservation API validates the durable sales claim under the reservation lock. Generic Confirm and Release fail for an SO allocation. The order-bound commands require the matching SO. Negative fixtures observe the rejection and unchanged reservations and stock. |
| F03B-02 | SQL compares each affected stock balance with the sum of remaining reservations across orders when sealing confirmation, termination, delivery and reversal. The negative fixture rejects a stale balance with error 51116 and verifies rollback and same-order retry. |

## Qualification commands

Use the pinned .NET, Node and npm versions, PowerShell 7, isolated SQL Server 2019 LocalDB, SQLCMD and installed Chrome. Start from the qualified WHMS-03A and earlier baseline publishes.

```powershell
./scripts/build/Invoke-BuildSmoke.ps1 -Qualification -ReportDirectory "$reports/candidate"
./tests/inventory-core/Invoke-InventoryAcceptance.ps1 -Increment WHMS-03B `
    -ApplicationDirectory "$reports/candidate/published" `
    -PreviousHead 1a1a6abf9dd3337051e23cce75d09415ea19b478 -PreviousApplicationDirectory "$reports/baseline-02c/published" `
    -DocumentBaselineDirectory "$reports/baseline-02d/published" -BindingBaselineDirectory "$reports/baseline-0700/published" `
    -PurchasingBaselineDirectory "$reports/baseline-0800/published" -SalesBaselineDirectory "$reports/baseline-03a/published" `
    -ReportDirectory "$reports/inventory"
./tests/masterdata/Invoke-MasterDataAcceptance.ps1 -WarehouseSecurity -Browser -Purchasing -Sales `
    -AdditionalMigration 20261207030000,20261207040000,20261207050000,20261207060000,20261207070000,20261207080000,20261207090000,20261207100000,20261207110000 `
    -ApplicationDirectory "$reports/candidate/published" -ReportDirectory "$reports/foundation"
./tests/masterdata/Test-AcceptanceProvenance.ps1
python tests/porting/Test-SourceInventory.py
python scripts/vendor/vendor.py verify --ref HEAD
python -m unittest discover -s scripts/vendor -p test_vendor.py
```
