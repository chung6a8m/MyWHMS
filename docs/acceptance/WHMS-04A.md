# WHMS-04A warehouse transfer acceptance

**CLOSED (LOCAL VERIFIED) — 2026-12-07.** The Owner authorized local evidence on the laptop for this increment and approved the [transfer policy](../decisions/OWNER_DECISIONS.md#whms-04a-transfer-approved-2026-12-07). The [entry contract](WHMS-04A-ENTRY.md) records the source mapping, state, permissions and expected cases.

## Scope

Two-stage dispatch and full receipt use immutable stock operations. Quantity and exact dispatch value remain in transit per transfer until receipt. Destination deficits reject receipt. Both warehouse scopes apply to each action and to historical command inspection and replay. Receipt reversal restores transit and must precede dispatch reversal under Q-10.

## Verified results

The qualified application and fixtures use commit `e49719d5f5b4e67fb72d3b3df1ab4618545b1b1a`. Release build, type generation, TypeScript and publish checks passed for 522 published files. The assembly SHA-256 is `EAA73D3E43F4678EE731CAB907E2EF2DF969FAF5092BE4A47EBFC0137E981EDC`.

- SQL Server Express LocalDB `15.0.4382.1` passed 895 fresh assertions, including 70 transfer assertions, 39 transfer assertions on populated upgrade and 19 separate-process replay assertions, including eight transfer assertions. The fresh, populated 1200 upgrade, direct historical upgrade and repeat checks passed. Independent SQL checked effective state, line values and command bindings and caught the injected receipt amount drift.
- The local foundation runner passed 634 grouped HTTP and Chrome checks, including 23 transfer HTTP cases and five transfer Chrome groups in Vietnamese and English. Chrome `158.0.8127.108` verified frozen UOM, exact in-transit and receipt values, lost receipt acknowledgment and exact retry, ordered reversal, and draft lifecycle access when catalog lookup fails. It recorded zero transfer console or page errors. Master-data and warehouse contracts passed.
- The focused fresh SQL reruns passed 895 assertions each with no captured deadlock. The final qualification also passed the opposite-direction dispatch and receipt race with exact conservation and four bindings. Independent static review found no remaining merge blocker.

Local receipts are under `%TEMP%/mywhms-04a-qualification`.

| Receipt | SHA-256 |
|---|---|
| `candidate-e49719d/publish-provenance.json` | `A58DAB19E30B22F485D295ADEFE2D3FE355F69F69FEE57770790D0A7F25069E1` |
| `inventory-e49719d/inventory-acceptance.json` | `31917D0994108190F60A2B82F94CA809B5BEB23AE9682DCFB5361A1533571A18` |
| `foundation-e49719d/master-data-acceptance.json` | `43D32B02B195512E7DE953D2810D469F8F74B24A259081B3938CD167C0E2DBBA` |
| `foundation-e49719d/browser/transfers/browser.json` | `07DE84755BC6FDE507E3B9AB26BFC2B6C6A273CFE4CF2635973D8B30A31B5A8C` |

Hosted CI and independent main runtime execution are outside the Owner-authorized closeout basis. This receipt qualifies the scoped transfer workflow. Full functional G-PARITY and G-DEPLOY remain pending.

## Local failures found during qualification

| Observed failure | Correction |
|---|---|
| For a valid carried value of 100,000,000,000,000,000,000, multiplying the SQL decimal amount by 10¹² before casting raised SQL Server 8115. | Migration 1300 and the independent document oracle convert to integer micro-units before the next multiplication. A real receipt fixture exercises the original counterexample. |
| An opposite-direction dispatch race on candidate `4964269` failed with SQL 1205. The deadlock graph showed both sessions holding an exclusive inventory-document primary-key lock and reading the other row in `TR_PurchaseReceipt_Lifecycle`. | Migration 1400 skips purchase-history validation when neither the old nor the new rowset contains a goods receipt. The purchase checks and query hints are unchanged. |
| After that correction, the focused race on candidate `66b9bdd` committed both dispatches and exposed a second SQL 1205 on opposite receipts. `TR_InventoryDocument_TransferFacts` read an unrelated receipt amount while both sessions held exclusive keys in `PK_InventoryDocumentReceiptAmount`. | Migration 1300 uses document and line key seeks for amount validation, including the corresponding dispatch ledger movement. It still compares the exact signed amounts on each related line. |
| Preliminary test runs found the old document oracle did not recognize `TransferIn` as a positive movement, the master-data oracle did not account for the new sequence, and optional browser environment variables could become empty strings. | Updated the independent oracles and unset an absent browser script through PowerShell's environment provider. The localized transfer browser check uses the visible sidebar label and captures screenshots after animations finish. |

## Reproduction

Use .NET SDK 10.0.404, pinned Node 24.23.0, SQL Server Express LocalDB 2019 and Chrome. Qualify the candidate and historical publishes with `scripts/build/Invoke-BuildSmoke.ps1 -Qualification`. Use the historical SHA list from the [WHMS-03R receipt](WHMS-03R.md) and the WHMS-03R closeout commit `713290100ca9c558908f69cac315bebc49fa90c2` for the 1200 baseline. Run `tests/inventory-core/Invoke-InventoryAcceptance.ps1 -Increment WHMS-04A` with the candidate, the six earlier publishes and `-TransferBaselineDirectory` for the 1200 publish. Run `tests/masterdata/Invoke-MasterDataAcceptance.ps1 -WarehouseSecurity -Browser -Purchasing -Sales -Transfers` with the candidate and `-AdditionalMigration` listing `20261207030000` through `20261207140000` at increments of `10000`.
