# WHMS-02A quantity ledger

**LOCAL VERIFIED — 2026-12-07.** The Owner authorized closeout and merge on the verified laptop results. Hosted checks are outside the acceptance basis.

## Scope and source mapping

The Indotalent reference at `10d2fb5782cc1a371040a88f02de265c455dd643` stores mutable movements in `Core/Domain/Entities/InventoryTransaction.cs`. `Core/Application/Features/InventoryTransactionManager/InventoryTransactionService.cs` and `Queries/GetInventoryStockList.cs` count confirmed movements using the product's current `Physical` flag. The MyWHMS posting service appends movements and updates a balance in one transaction. It captures base UOM and base currency and preserves historical eligibility under the [Owner decision](../decisions/OWNER_DECISIONS.md#whms-02a-inventory-eligibility-approved-2026-12-07). [Source parity register](../porting/FEATURE_PARITY_MATRIX.md)

The service is exercised with synthetic documents and has no HTTP route, grid, or direct CRUD. Until the reservation and negative-stock policy arrives in 02B, quantity postings reject an outflow that would leave negative stock. Cost valuation and document lifecycle are later increments.

## Implementation plan

1. Qualify SQL Server 2019 at compatibility level 150 for transaction-owned locks, lock contention, signed `decimal(19,6)` and overflow. Exercise the migration through the native Serene `migrate` command on disposable SQL databases. Verify fresh, true upgrade from 01R with sentinel, and repeat.
2. Add operation identity and source document uniqueness, an append-only ledger, and a balance keyed by warehouse/product. Add database references from inventory to the product base UOM and physical eligibility and from operation history to company base currency. Historical references survive zero balances.
3. Post through the caller's active `BusinessUnitOfWork`. Check functional permission and all affected warehouse grants before replay, lock operation and source identity, then settings, products in ascending ID order and balance keys in warehouse/product order. Validate the complete set and update balance within the same transaction. An equivalent retry returns the existing operation. A conflicting retry fails. Settings and product update handlers acquire an exclusive master lock before checking history, then return localized validation for a prohibited edit.
4. Use separate SQL sessions and independent aggregation to verify exact quantities, first-row races, invalid and duplicate operations, rollback, authorization and both orderings of first-post versus master edits. Re-run the foundation build, migration, security, UOM and localization regressions. Record raw results with the tested revision before opening the PR.

## Q-03 local engine preflight

The minimum SQL Server configuration qualified for this increment is SQL Server 2019 at database compatibility level 150. In an isolated SQL Server 2019 Express LocalDB `15.0.4382.1` probe, SQL stored `±9999999999999.999999` and `0.000001` exactly. Both signed overflow limits and arithmetic above the maximum returned SQL error 8115 without changing stored values. Two connections verified shared/update/exclusive locks on a clustered key and transaction-owned `sp_getapplock` contention and release on rollback. The probe passed 34 checks and removed its database and instance. Raw local log `MyWHMSQ03_c4e8ca87da2c.log` has SHA-256 `E0F15E549E89C31EF3B621B51E31ABA611D5F64129FFD016D31CA1C95088768B`. The application migration and races are tested separately. Production engine configuration and deployment assurance remain in WHMS-06B. [SQL Server lock behavior](https://learn.microsoft.com/en-us/sql/relational-databases/sql-server-transaction-locking-and-row-versioning-guide?view=sql-server-ver15) · [Transaction-owned application locks](https://learn.microsoft.com/en-us/sql/relational-databases/system-stored-procedures/sp-getapplock-transact-sql)

## Observed inventory results

The laptop ran the build and committed tests from `ff705db091ec51350cfab8554bf2b3973d02b2e4` on Windows `10.0.26300`, PowerShell `7.7.0`, .NET SDK `10.0.404`, Node `24.23.0`, npm `11.21.3`, Sergen `10.12.1` and LocalDB `15.0.4382.1` at compatibility level 150. The tested application and fixture inputs are identical in the closeout commit, whose changes are confined to documentation.

| Gate and test | Expected | Observed |
|---|---|---|
| G-MIG, `02A-MIG` | Baseline rejects the inventory oracle. Fresh, upgrade and repeat succeed and preserve data. | Baseline error 51030. Each candidate path recorded eight versions through `20261207030000`. Upgrade preserved its warehouse sentinel. Repeat preserved all three stock table fingerprints. |
| G-QTY, `02A-LEDGER` | Exact quantities and base units agree with independent persisted aggregation. | SQL reconciled 21 ledger rows with nine balance rows, totaling `18.262348` on each side. Validated scale, range, zero balance and immutable ledger and operation rows. |
| G-IDEMP and G-CONC, `02A-IDEMP` and `02A-CONC` | Equivalent replay has one effect. Competing first insert, depletion and replay serialize. | Same-operation replay preserved a single posting. Conflicting payload and source identity failed. SQL observed the competing sessions wait and then apply one valid outcome. |
| G-TXN, `02A-TXN` | Outer rollback clears posting and dependent state. Internal write failure never leaves a partial posting in a committable caller transaction. | Both passed. The savepoint rolled back the failed operation while preserving an unrelated caller write. |
| G-UOM, `02A-HIST` | First posting and edits agree on current product eligibility, base UOM and currency. Durable history survives zero and fences later edits. | 57 assertions passed across master-first and post-first outcomes, zero balance, rollback, display settings and direct SQL foreign-key enforcement. |
| G-SEC, `02A-SEC` | Authorize actual and submitted warehouse scope and native `Warehouse:Post` permission for each write and replay. | Mixed, revoked and missing scopes and the missing permission were denied. Altered replay from another warehouse left the original posting intact. |

The local inventory fixture passed 143 assertions. Locked restore, build, TypeScript and Sergen, generated files and dependency locks, 490-file publish, source mapping, vendor checks and 10 provenance cases passed. Independent static review found that a new covering index could split product locks between index keys. Both product UOM paths now seek the same clustered key, and the migrated tests exercised that correction.

The migrated foundation regression passed 450 checks, comprising 312 HTTP, 99 real SQL and 39 grouped Chrome checks. It covered the native master data and warehouse endpoints, localized decimal interaction, transaction ownership and the prior conversion/factor races. The `masterdata/master-data-acceptance.json` SHA-256 is `D72FB7FF59EF02F37E50AB65631ECCCB0A9943EAC19E0322C24F0637A8C578EA`.

The staging runner removed its databases, LocalDB instance and scratch directory. Local raw evidence is under `%TEMP%/mywhms-02a-ff705db`. The `inventory/inventory-acceptance.json` SHA-256 is `B9F84B04A1E3BA18E01CF169FA5F0F1919133F0A6298F139E473C10394D772DB`. The `inventory/fixture.stdout.log` SHA-256 is `92D74310091FE34813C1F04506F5D11A90731D81FB31750E1AA5341EFDDD2F1F`. The `build/publish-provenance.json` SHA-256 is `CCE122408D83C18CABA2E2820736E990DB3AB1CF65ED84FB3EA75F2760EF6D36`.
