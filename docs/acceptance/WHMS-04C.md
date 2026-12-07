# WHMS-04C stock count acceptance

**CLOSED (LOCAL VERIFIED) — 2026-12-07.** The [entry contract](WHMS-04C-ENTRY.md) records the pinned source mapping, Owner-approved rules, design and acceptance cases.

## Scope

Stock count freezes exact quantities, UOM, book inventory and each ledger watermark at confirmation. Counted stock remains available for ordinary movements. Posting locks and rechecks all counted keys, including matched quantities, and rejects a stale count. The whole mixed variance uses one stock operation and shared Q-10 reversal. A fully matched count completes with a durable command and audit and leaves the inventory ledger untouched.

## Verified results

Both qualification suites passed on the laptop at `16d29656331511c042ea3833052953b1088ca4bf` with matching inputs and successful cleanup. Release build, generated types, TypeScript and publish qualification passed for 530 files. The application assembly SHA-256 is `571D028C81BCE945637B748C158EA9A9F9967CF75DBAE3A744FA55B2BEB6CABD`.

- SQL Server Express LocalDB `15.0.4382.1` passed 964 fresh inventory assertions, including 36 count assertions, 36 count assertions on the populated 1600 upgrade, and 29 separate-process replay assertions, including seven count assertions. Fresh, historical upgrade and repeat preserved the expected stock data. The independent SQL reconciliation rejected an injected count amount mutation. Count cases cover stale matched and changed lines, compensated movements, concurrent posting, reservations, rollback, exact value and whole reversal.
- The foundation runner passed 685 grouped HTTP and Chrome checks, including 20 count HTTP cases and four count Chrome groups. Chrome `158.0.8127.108` exercised Vietnamese and English, explicit zero, mixed signs, audit-only posting, exact replay after a lost acknowledgement for both kinds of post, and whole reversal. It recorded zero count console or page errors. Master-data and warehouse contracts passed.
- Independent static review checked snapshot and valuation invariants, warehouse authorization, transaction boundaries and replay. The final regression suite passed after the cost-boundary correction below. The source inventory check passed against 705 records and the candidate had no vendor changes.

Raw receipts are under `%TEMP%/mywhms-04c-qualification`.

| Receipt | SHA-256 |
|---|---|
| `candidate-16d2965/publish-provenance.json` | `320A85BCAF3C2224117770FB322E44C236E1C7C44E5D1B5E002F1C215386A65B` |
| `inventory-16d2965-restored/inventory-acceptance.json` | `11D74916993974596F3A2D0DB6BF96E438DE724DE5709CA011414F68BDBC41FC` |
| `foundation-16d2965/master-data-acceptance.json` | `98C176196478BBD527145115C38CD8D85CF648B0E672E78ADE2AFD52807F9C91` |
| `foundation-16d2965/browser/counts/browser.json` | `DEF9273C00D0E8B4C02D5C4893FEF1134C1A9CEA9823AEA833E06DF10C8C4843` |

The approved closeout basis is the laptop qualification. Hosted CI and a separate runtime qualification on main fall outside that basis.

## Qualification findings

- The first count implementation derived descriptive unit cost from the already rounded variance amount. Adding `0.000001` to one unit valued at `9999999999999.999999` exposed a valid rounded amount and resulting average with an out-of-range reconstructed descriptive cost. The count now binds the authoritative amount independently and carries the original current average or explicit input cost as its descriptive cost. The regression uses the original boundary.
- The preliminary browser fixture included a header warehouse field in a positive-adjustment setup command. Serenity rejected the extra field during strict DTO deserialization. The fixture now sends its warehouse on the adjustment line and preserves the same stock seed.
- The first formal inventory attempt stopped during publish validation because shared dependency files had disappeared from temporary publish directories. The retry restores missing files from a fresh publish and compares each restored file to the original SHA-256 manifest. Qualification then validates each publication before running SQL.

## Reproduction

Use `scripts/build/Invoke-BuildSmoke.ps1 -Qualification` with the pinned runtimes. Run `tests/inventory-core/Invoke-InventoryAcceptance.ps1 -Increment WHMS-04C` with the inputs from [WHMS-04B](WHMS-04B.md) plus `-CountBaselineDirectory` for the qualified 1600 release at `9565e97e7c99f4890f5e4e73194cf42d06770ee0`. Run `tests/masterdata/Invoke-MasterDataAcceptance.ps1 -WarehouseSecurity -Browser -Purchasing -Sales -Transfers -Adjustments -Counts` with the candidate and `-AdditionalMigration` listing `20261207030000` through `20261207180000` at increments of `10000`.
