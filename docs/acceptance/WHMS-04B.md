# WHMS-04B adjustment and scrap acceptance

**CLOSED (LOCAL VERIFIED) — 2026-12-07.** The [entry contract](WHMS-04B-ENTRY.md) records the source mapping, account permissions, warehouse scope and expected business cases.

## Scope

Positive and negative adjustments support a warehouse per line. Scrap applies one header warehouse to all lines. Positive adjustment uses the frozen, explicit base-unit acquisition cost. Negative adjustment and scrap use moving average and protect reserved stock. Only the negative-adjustment path can create or deepen a deficit under Q-04. Each committed revision records the authenticated actor, action and UTC time. Posting and reversal also bind the managed stock operation. A historical retry preserves the original receipt and audit.

## Verified results

Both local qualification suites recorded passing inputs at `9565e97e7c99f4890f5e4e73194cf42d06770ee0`. Release build, generated types, TypeScript and publish verification passed. The application assembly SHA-256 is `D1833BA891966BCF6FED75E95C155E40F7F2A422006742298B2E4F1A73363B71`.

- SQL Server Express LocalDB `15.0.4382.1` passed 928 fresh assertions, including 33 adjustment cases, 33 adjustment assertions on a populated 1400 upgrade and 22 separate-process replay assertions, including three adjustment checks. Fresh, direct historical upgrade, repeat and independent SQL oracles passed. The adjustment oracle rejected an injected amount mutation. The restart checks compare historical operation receipts and adjustment audit counts. The shared stock fingerprint covers the inventory and commercial facts.
- The foundation runner passed 661 grouped HTTP and Chrome checks, including 24 adjustment HTTP cases and three adjustment browser groups. Chrome `158.0.8127.108` exercised Vietnamese and English, frozen UOM, explicit zero and nonzero cost, exact lost-Post recovery, a single scrap warehouse, signed moving-average values, compensation and the audit display. It recorded zero adjustment console or page errors. Master-data and warehouse contracts passed.
- Independent review checked the source, audit and warehouse authorization paths. The final oracle and full regression passed after the SQL Server 2019 compatibility correction.

Raw receipts are under `%TEMP%/mywhms-04b-qualification`.

| Receipt | SHA-256 |
|---|---|
| `candidate-9565e97/publish-provenance.json` | `3818C2D651451067EA05D9CEF4FC05D8FC082154582D41093DB685C3BA6088A3` |
| `inventory-9565e97/inventory-acceptance.json` | `45A4FD45AC2029743CC45C8DDBE7DF00F3D1C709BF4DB03FA824D6E416562693` |
| `foundation-9565e97/master-data-acceptance.json` | `CE306A8E10F8F02AF4DC36B2847AFC9309CC5D056A4E0CA469810D2560729A52` |
| `foundation-9565e97/browser/adjustments/browser.json` | `36CBE1D518FF3AEA984DDE7B7671F5C66844E099E79BDF1606F7E753384E9565` |

Hosted CI and independent main runtime execution are outside the approved laptop closeout basis.

## Qualification findings

- A legacy timestamp assertion used LocalDB's clock to bracket a timestamp captured by .NET. A probe reproduced a 14.022 ms lag at the SQL upper bound while currency and business date matched. The fixture now brackets the call with the same trusted .NET time source used by stock posting. SQL still independently checks the UTC range, document date, business date and currency.
- Independent review identified that a foreign key from immutable audit rows to the active user table would block native account removal. The audit now retains the authenticated numeric actor ID, using the established negative-policy audit model. A fixture deletes an isolated account and checks that the existing adjustment audit is preserved.
- The populated warehouse oracle reproduced SQL Server error 8624 when checking a warehouse delete under default ODBC `sqlcmd` settings. On the same database the original oracle passed with quoted identifiers enabled, and passed under the original client settings after rebuilding only the new scrap warehouse index without a filter. Migration 1600 uses the unfiltered key index and keeps the warehouse foreign key. The oracle still tests the original delete restriction and grant cascade.

## Reproduction

Use `scripts/build/Invoke-BuildSmoke.ps1 -Qualification` with the pinned .NET and Node runtimes. Run `tests/inventory-core/Invoke-InventoryAcceptance.ps1 -Increment WHMS-04B` with the inputs from [WHMS-04A](WHMS-04A.md) and `-AdjustmentBaselineDirectory` pointing to the qualified 1400 application at `e49719d5f5b4e67fb72d3b3df1ab4618545b1b1a`. Run `tests/masterdata/Invoke-MasterDataAcceptance.ps1 -WarehouseSecurity -Browser -Purchasing -Sales -Transfers -Adjustments` with the candidate and `-AdditionalMigration` listing `20261207030000` through `20261207160000` at increments of `10000`.
