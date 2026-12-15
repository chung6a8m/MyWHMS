# WHMS-PG source map

**Audit baseline:** `03f70f882282daaafd5065207a0a6017d27d3df5`, reviewed for the 2026-12-13 (UTC+07) PostgreSQL workstream. This document describes that baseline, not runtime results from later `v2` changes. [Decision](../decisions/PG-01-POSTGRESQL-CI-FIRST.md) · [Contract](WHMS-PG.md) · [Roadmap](../roadmap/WHMS-PG-ROADMAP.md).

## Audit boundary and count definitions

The baseline has **28 DefaultDB migration source files; 24 contain `Execute.Sql`; 92 lexical `Execute.Sql(...)` call sites; 52 distinct historical trigger names**. Separately, Row attributes contain **31 `Expression("CONVERT(...` sites across 11 Row files**. Counts come from committed source at the full SHA above, excluding `vendor`, generated output and later PostgreSQL files.

Reproduce the inventory by enumerating `git ls-tree -r --name-only <baseline>` and reading each file with `git show <baseline>:<path>`. Count `Execute\.Sql\s*\(` occurrences in `src/MyWHMS.Web/Migrations/DefaultDB/*.cs`. Extract names following `CREATE TRIGGER`, `CREATE OR ALTER TRIGGER` or `ALTER TRIGGER`, with optional `dbo.` qualification/brackets, and count distinct names across history. Count `Expression\("CONVERT\(` in application `*Row.cs` files. The per-file inventory below reconciles these totals.

These are review-surface counts. A lexical call may be dialect-aware, conditional or contain multiple statements. Repeated trigger names describe historical replacements. Neither 92 calls nor 52 names means that many defects or that many currently active triggers. The normalized-username migration alone has three lexical calls, including a Firebird-specific branch; its PostgreSQL behavior must be executed rather than inferred from the count.

## Migration inventory

SQL Server retains every file below unchanged. PG-01 may select only the first five shared foundation migrations after real PostgreSQL qualification. Later PG ownership identifies the schema/invariant to implement in a separate forward PostgreSQL stream; it does not authorize replaying the historical T-SQL.

| Historical migration source | SQL calls | Declared historical trigger names | PG owner |
|---|---:|---|---|
| [20141103_1400_Initial](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20141103_1400_Initial.cs) | 0 | — | PG-01 candidate |
| [20141111_1130_Permissions](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20141111_1130_Permissions.cs) | 0 | — | PG-01 candidate |
| [20160515_0726_UserPreferences](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20160515_0726_UserPreferences.cs) | 0 | — | PG-01 candidate |
| [20161029_1300_ExceptionLog](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20161029_1300_ExceptionLog.cs) | 0 | — | PG-01 candidate |
| [20261105_1200_NormalizedUsernameAndEmail](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261105_1200_NormalizedUsernameAndEmail.cs) | 3 | — | PG-01 candidate |
| [20261207_0100_MasterData](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_0100_MasterData.cs) | 1 | — | PG-02 |
| [20261207_0200_WarehouseAccess](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_0200_WarehouseAccess.cs) | 1 | — | PG-02 |
| [20261207_0300_QuantityLedger](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_0300_QuantityLedger.cs) | 3 | `TR_InventoryLedger_Immutable`, `TR_InventoryOperation_Immutable` | PG-03 |
| [20261207_0400_Reservations](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_0400_Reservations.cs) | 3 | `TR_InventoryNegativePolicyAudit_Immutable` | PG-03 |
| [20261207_0500_InventoryValuation](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_0500_InventoryValuation.cs) | 4 | `TR_CompanySettings_InventoryTimeZone`, `TR_InventoryValueAdjustment_Immutable` | PG-03 |
| [20261207_0600_InventoryDocuments](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_0600_InventoryDocuments.cs) | 3 | `TR_InventoryDocumentLine_Frozen` | PG-03 |
| [20261207_0700_InventoryHardening](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_0700_InventoryHardening.cs) | 5 | `TR_InventoryDocumentLine_Frozen`, `TR_InventoryDocument_Lifecycle`, `TR_InventoryLedger_BoundDocument` | PG-03 |
| [20261207_0800_InventoryDocumentBindingFacts](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_0800_InventoryDocumentBindingFacts.cs) | 1 | `TR_InventoryDocument_SealFacts` | PG-03 |
| [20261207_0900_InventoryReceiptAmounts](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_0900_InventoryReceiptAmounts.cs) | 5 | `TR_InventoryDocumentReceiptAmount_Confirmed`, `TR_InventoryDocumentReceiptAmount_Immutable`, `TR_InventoryDocument_SealFacts` | PG-03 |
| [20261207_1000_Purchasing](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_1000_Purchasing.cs) | 7 | `TR_PurchaseOrderLine_Frozen`, `TR_PurchaseOrder_Lifecycle`, `TR_PurchaseReceiptLine_Frozen`, `TR_PurchaseReceipt_Immutable`, `TR_PurchaseReceipt_Lifecycle` | PG-04 |
| [20261207_1100_Sales](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_1100_Sales.cs) | 9 | `TR_InventoryLedger_SalesOwnership`, `TR_InventoryReservation_SalesFacts`, `TR_SalesDelivery_Immutable`, `TR_SalesDelivery_Lifecycle`, `TR_SalesOrderLine_Frozen`, `TR_SalesOrder_Lifecycle`, `TR_SalesReservationClaim_Immutable` | PG-05 |
| [20261207_1200_TerminalSalesReservations](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_1200_TerminalSalesReservations.cs) | 3 | `TR_InventoryReservationOrder_SalesRelease`, `TR_InventoryReservation_SalesRelease` | PG-05 |
| [20261207_1300_InventoryTransfers](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_1300_InventoryTransfers.cs) | 7 | `TR_InventoryDeficit_TransferDispatch`, `TR_InventoryDocument_Lifecycle`, `TR_InventoryDocument_SealFacts`, `TR_InventoryDocument_TransferFacts`, `TR_InventoryOperation_ManagedTransfer`, `TR_InventoryValueAdjustment_TransferReceipt` | PG-05 |
| [20261207_1400_WarehouseTransfers](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_1400_WarehouseTransfers.cs) | 5 | `TR_PurchaseReceipt_Lifecycle`, `TR_WarehouseTransferCommand_Binding`, `TR_WarehouseTransfer_Lifecycle`, `TR_WarehouseTransfer_StockDocument` | PG-05 |
| [20261207_1500_InventoryAdjustments](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_1500_InventoryAdjustments.cs) | 5 | `TR_InventoryDeficit_Scrapping`, `TR_InventoryDocument_AdjustmentFacts`, `TR_InventoryDocument_Lifecycle`, `TR_InventoryOperation_ManagedAdjustment` | PG-05 |
| [20261207_1600_StockAdjustments](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_1600_StockAdjustments.cs) | 5 | `TR_StockAdjustment_Audit`, `TR_StockAdjustment_Document`, `TR_StockAdjustment_DocumentLine`, `TR_StockAdjustment_Facts` | PG-05 |
| [20261207_1700_InventoryCountVariance](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_1700_InventoryCountVariance.cs) | 5 | `TR_InventoryDocumentCountVariance_Facts`, `TR_InventoryDocument_CountVariance`, `TR_InventoryDocument_Lifecycle`, `TR_InventoryOperation_ManagedCountVariance` | PG-05 |
| [20261207_1800_StockCounts](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_1800_StockCounts.cs) | 6 | `TR_StockCountAudit_Binding`, `TR_StockCountLine_Frozen`, `TR_StockCount_Lifecycle`, `TR_StockCount_OperationId`, `TR_StockCount_VarianceDocument` | PG-05 |
| [20261207_1900_StockCountPostingWatermark](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_1900_StockCountPostingWatermark.cs) | 1 | `TR_StockCount_PostingWatermark` | PG-05 |
| [20261207_2000_CommercialReturns](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_2000_CommercialReturns.cs) | 6 | `TR_CommercialReturn_Binding`, `TR_CommercialReturn_Document`, `TR_CommercialReturn_Line`, `TR_InventoryDocument_Lifecycle` | PG-05 |
| [20261207_2100_WarehouseAttachments](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_2100_WarehouseAttachments.cs) | 2 | `TR_WarehouseAttachment_Immutable` | PG-06 |
| [20261207_2200_PersonalTodos](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_2200_PersonalTodos.cs) | 1 | — | PG-06 |
| [20261207_2300_PersonalProfiles](../../src/MyWHMS.Web/Migrations/DefaultDB/DefaultDB_20261207_2300_PersonalProfiles.cs) | 1 | — | PG-06 |

## Runtime and metadata portability

| Source | Baseline observation | Required qualification |
|---|---|---|
| [MyWHMS.Web.csproj](../../src/MyWHMS.Web/MyWHMS.Web.csproj), [Startup](../../src/MyWHMS.Web/Initialization/Startup.cs) | PostgreSQL runner is referenced, but Npgsql application reference/factory registration is absent/commented. SQL Server and SQLite factories are registered. | PG-01 driver/runtime registration, matching dialect, retained-provider rejection/regression and both lockfiles. |
| [DataMigrations](../../src/MyWHMS.Web/Modules/Common/AppServices/DataMigrations.cs), [Program](../../src/MyWHMS.Web/Initialization/Program.cs) | Runner selection and provider/dialect validation already exist; discovery scans shared assembly migrations with DefaultDB tags and includes untagged migrations. Default convention schema is null. Program supports the real migration command. | PG-01 exact type/ID selection before execution, `dbo` version/schema resolution and fresh/repeat real process evidence. |
| [BusinessUnitOfWork](../../src/MyWHMS.Web/Modules/Common/BusinessUnitOfWork.cs), [InventoryLocks / InventoryWrites](../../src/MyWHMS.Web/Modules/Inventory/Services/InventoryLocks.cs) | Active Serenity transaction identity is enforced; stock locking uses transaction-owned `sys.sp_getapplock`; nested writes use `SAVE TRANSACTION` and `XACT_STATE()`. | PG-03A provider-specific lock/savepoint/error semantics, whole-command rollback/retry, first-row and concurrency tests. |
| [DocumentNumberAllocator](../../src/MyWHMS.Web/Modules/MasterData/Services/DocumentNumberAllocator.cs), [ProductUnitSnapshots](../../src/MyWHMS.Web/Modules/MasterData/Services/ProductUnitSnapshots.cs) | `UPDATE ... OUTPUT inserted` allocates numbers; SQL Server lock hints protect UOM snapshots. | PG-02 atomic numbering, typed return values and transaction-bound snapshots; PG-03 historical freezes. |
| [WarehouseScope](../../src/MyWHMS.Web/Modules/WarehouseSecurity/Services/WarehouseScope.cs), [InventoryMasterData](../../src/MyWHMS.Web/Modules/Inventory/Services/InventoryMasterData.cs) | `HOLDLOCK`/`UPDLOCK`/`XLOCK`, index hints and `TOP` participate in authorization and frozen master-data checks. | PG-02 scope/revocation races; PG-03 product/currency/timezone freeze and transaction equivalence. |
| [QuantityPosting](../../src/MyWHMS.Web/Modules/Inventory/Services/QuantityPosting.cs), [InventoryValuation](../../src/MyWHMS.Web/Modules/Inventory/Services/InventoryValuation.cs), [InventoryReservations](../../src/MyWHMS.Web/Modules/Inventory/Services/InventoryReservations.cs) | Explicit `dbo` SQL, type casts, UTC/date handling and ordered multirow effects coexist with domain arithmetic. | PG-03 exact quantity/value/reservation types, serialization, independent oracles, rejection/rollback and replay. |
| [InventoryDocuments](../../src/MyWHMS.Web/Modules/Inventory/Services/InventoryDocuments.cs), [InventoryReversals](../../src/MyWHMS.Web/Modules/Inventory/Services/InventoryReversals.cs), [InventoryOperationIdentity](../../src/MyWHMS.Web/Modules/Inventory/Services/InventoryOperationIdentity.cs) | Persisted revision/source bindings, timestamps, frozen facts and exact replay/reversal checks. | PG-03C managed document primitives and guards; PG-04/05 consumer-specific dependencies. |
| [PurchaseOrders](../../src/MyWHMS.Web/Modules/Purchasing/Services/PurchaseOrders.cs), [PurchaseReceipts](../../src/MyWHMS.Web/Modules/Purchasing/Services/PurchaseReceipts.cs), [PurchasingDetails](../../src/MyWHMS.Web/Modules/Purchasing/PurchasingDetails.cs) | `SCOPE_IDENTITY`, lock hints, `TOP`, `CONVERT`, cumulative amount queries and typed document reads. | PG-04 full PO/receipt milestone, Q-12/Q-10, identity/read formatting, security, concurrency and independent fulfillment/valuation oracle. |
| [SalesOrders](../../src/MyWHMS.Web/Modules/Sales/Services/SalesOrders.cs), [SalesDetails](../../src/MyWHMS.Web/Modules/Sales/SalesDetails.cs), [TransferWorkflow](../../src/MyWHMS.Web/Modules/Transfers/Services/TransferWorkflow.cs) | Identity return, locking, exact string projections and workflow-specific reads are provider-sensitive. | PG-05 sales/delivery and transfers, source ownership, reservation release, exact in-transit value and dependency reversal. |
| [StockAdjustmentReader](../../src/MyWHMS.Web/Modules/Adjustments/StockAdjustmentReader.cs), [StockCountWorkflow](../../src/MyWHMS.Web/Modules/StockCounts/Services/StockCountWorkflow.cs), [CommercialReturnReader](../../src/MyWHMS.Web/Modules/Returns/CommercialReturnReader.cs) | SQL Server-specific projections and workflow reads supplement the database guard families. | PG-05 adjustment/count/return schema, exact read values, stale snapshot and source/value safeguards. |
| [WarehouseReports](../../src/MyWHMS.Web/Modules/Reports/WarehouseReports.cs), [WarehouseDocumentPrintData](../../src/MyWHMS.Web/Modules/Reports/WarehouseDocumentPrintData.cs), [WarehouseDocumentWorkbookDetails](../../src/MyWHMS.Web/Modules/Reports/WarehouseDocumentWorkbookDetails.cs) | Raw projections, date conversion, aggregation and row limits feed reports, dashboard, print and export. | PG-06 exact typed read models, limits, warehouse authorization, output parity and oracle reconciliation. |
| [WarehouseAttachments](../../src/MyWHMS.Web/Modules/Attachments/Services/WarehouseAttachments.cs), [PersonalTodos](../../src/MyWHMS.Web/Modules/Todo/PersonalTodos.cs), [PersonalProfiles](../../src/MyWHMS.Web/Modules/Membership/PersonalProfile/PersonalProfiles.cs) | `OUTPUT inserted`, SQL Server lock hints, scalar conversions and ownership guards. | PG-06 attachment admission/ownership/immutability, private Todo and profile behavior. |
| [AccountPage](../../src/MyWHMS.Web/Modules/Membership/Account/AccountPage.cs), [SessionStatus](../../src/MyWHMS.Web/Modules/Membership/Account/AccountPage.Session.cs), [SessionContext](../../src/MyWHMS.Web/Modules/Common/Authentication/SessionContext.cs), [MobileBootstrapController](../../src/MyWHMS.Web/Modules/Mobile/MobileBootstrapController.cs) | Authentication shares identity tables; optional session warehouse refresh and Mobile API can read business/scope data. | PG-01 bounded login/read/signout and early capability rejection; PG-02 scope refresh; PG-06 complete session/mobile parity. |

## Row expression inventory

All 31 sites below use `CONVERT` in Row expressions at the baseline. Their purpose includes preserving exact decimals and bigint/string identities; replacement must preserve that external contract. A SQL dialect abstraction must be checked against the actual query, not assumed to rewrite an arbitrary literal expression.

| Row source | Sites | Owning milestone |
|---|---:|---|
| [StockAdjustmentRow.cs](../../src/MyWHMS.Web/Modules/Adjustments/StockAdjustmentRow.cs) | 2 | PG-05 |
| [ProductRow.cs](../../src/MyWHMS.Web/Modules/MasterData/Product/ProductRow.cs) | 1 | PG-02 |
| [ProductUnitConversionRow.cs](../../src/MyWHMS.Web/Modules/MasterData/ProductUnitConversion/ProductUnitConversionRow.cs) | 1 | PG-02 |
| [PurchaseOrderRow.cs](../../src/MyWHMS.Web/Modules/Purchasing/PurchaseOrderRow.cs) | 6 | PG-04 |
| [PurchaseReceiptRow.cs](../../src/MyWHMS.Web/Modules/Purchasing/PurchaseReceiptRow.cs) | 3 | PG-04 |
| [CommercialReturnRow.cs](../../src/MyWHMS.Web/Modules/Returns/CommercialReturnRow.cs) | 3 | PG-05 |
| [SalesDeliveryRow.cs](../../src/MyWHMS.Web/Modules/Sales/SalesDeliveryRow.cs) | 3 | PG-05 |
| [SalesOrderRow.cs](../../src/MyWHMS.Web/Modules/Sales/SalesOrderRow.cs) | 6 | PG-05 |
| [TaxRow.cs](../../src/MyWHMS.Web/Modules/Settings/Tax/TaxRow.cs) | 1 | PG-02 |
| [StockCountRow.cs](../../src/MyWHMS.Web/Modules/StockCounts/StockCountRow.cs) | 3 | PG-05 |
| [WarehouseTransferRow.cs](../../src/MyWHMS.Web/Modules/Transfers/WarehouseTransferRow.cs) | 2 | PG-05 |

## Database guards and owning qualification

The migration table provides the concrete historical names and source files. Carry their invariant into PostgreSQL; the physical trigger/function design may differ. Compare the effective historical contract, including replacements in later migrations, rather than porting an obsolete earlier definition in isolation.

| Guard family / source span | Owning qualification | Required behavioral proof |
|---|---|---|
| Master data/warehouse keys, constraints and scope (`0100`/`0200`) | PG-02, with history-dependent additions in PG-03 | Uniqueness/FK/check constraints, transaction-bound scope and UOM/numbering; no permission race or invalid snapshot. |
| Ledger/operation/value-adjustment/negative-policy immutability and timezone freeze (`0300`–`0500`) | PG-03B | Reject forbidden direct updates/deletes and multirow mutations; exact balances/valuation, history freeze, deficit settlement and rollback. |
| Frozen document lines, lifecycle, bound ledger, sealed facts and authoritative receipt amounts (`0600`–`0900`, later lifecycle extensions) | PG-03C; later consumers PG-04/05 | Old/new owner checks, complete sealed movement sets, revision/state transition, matching source identity, exact retry and compensation. |
| PO/receipt header/line/fact/lifecycle guards (`1000`, receipt lifecycle refinement `1400`) | PG-04 | Q-12 cumulative amount and latest effective PO-line ordering, terminal-state rules, no overreceipt or partial commit, preserved original signed amounts. |
| Sales ownership, reservation facts/claims and terminal release (`1100`/`1200`) | PG-05 sales/delivery | Origin-line reservation ownership, release without historical rewrite, closed-order constraints and concurrent terminal commands. |
| Managed inventory transfer and warehouse transfer binding (`1300`/`1400`) | PG-05 transfer | Exact dispatch/receipt/in-transit amounts, both-warehouse scope, dependent reversal and command/stock-document consistency. |
| Adjustment/scrapping management, frozen facts and audit (`1500`/`1600`) | PG-05 adjustment | Negative eligibility and reservation protection; matching document/line/audit facts; exact atomic reversal. |
| Count-variance management, audit/lifecycle/operation IDs and posting watermark (`1700`–`1900`) | PG-05 stock count | Reject stale snapshots including offsetting movements; exact zero-stock-cost/variance value; audit-only completion and bound operation. |
| Commercial return binding/document/line and shared lifecycle (`2000`) | PG-05 returns | Source/UOM identity, remaining original quantity/value, dependent-first reversal and unchanged order fulfillment. |
| Attachment immutability (`2100`); Todo/profile keys/checks (`2200`/`2300`) | PG-06 | Attachment ownership/admission and immutable facts; private Todo and account/profile behavior. |

## Test and CI map

| Existing evidence machinery | Portability boundary / required use |
|---|---|
| [RuntimeFixture](../../scripts/build/runtime/RuntimeFixture.cs), [runtime entry](../../scripts/build/runtime/Invoke-RuntimeSmoke.ps1), [SQL container entry](../../scripts/build/Invoke-SqlContainerSmoke.ps1) | SQL Server provider, catalog queries, fixed 28-version oracle and four-version upgrade baseline. Preserve this route; add a separate real PostgreSQL fixture with its independent five-version/schema contract for PG-01. Existing runner-registration probes alone never prove PostgreSQL execution. |
| [InventoryFixture](../../tests/inventory-core/Contracts/InventoryFixture.cs), [inventory entry](../../tests/inventory-core/Invoke-InventoryAcceptance.ps1), [CurrentBusinessContract](../../scripts/build/CurrentBusinessContract.ps1) | SQL Server fixtures/oracles and provider-specific expected errors. Carry business assertions forward by PG-03/04/05, adapt setup/catalog/error expectations explicitly, and preserve original historical replay versus current-only distinctions. |
| [Inventory schema oracle](../../tests/inventory-core/Assert-InventorySchema.sql), [valuation oracle](../../tests/inventory-core/Assert-ValuationSchema.sql), [purchase oracle](../../tests/inventory-core/Assert-PurchaseSchema.sql), [purchase mutation](../../tests/inventory-core/Mutate-PurchaseOracleAmount.sql) | Independent SQL reconciliation and adversarial mutations are part of assurance; port the expected invariant rather than merely translating SQL or dropping provider-specific error checks. |
| [Master-data acceptance](../../tests/masterdata/Invoke-MasterDataAcceptance.ps1), [warehouse HTTP matrix](../../tests/masterdata/Http/WarehouseSecurityMatrix.cs), [purchasing browser](../../tests/masterdata/Browser/purchasing.mjs), [reports browser](../../tests/masterdata/Browser/reports.mjs) | Reuse provider-neutral UI/HTTP intent where applicable, but review SQL fixture dependencies and data oracles. PG-02 scope, PG-04/05 business, PG-06 full outputs. |
| [Session HTTP](../../tests/session/Invoke-SessionHttp.ps1), [session browser](../../tests/session/Browser/session.mjs), [mobile browser](../../tests/session/Browser/mobile.mjs) | PG-01 only bounded identity/session basics; full account/scope expiry/recovery and Mobile API belong to PG-06. |
| [Foundation workflow](../../.github/workflows/whms-00b-smoke.yml), [vendor workflow](../../.github/workflows/g-vendor.yml) | Baseline has two OS entries each: four job instances, no aggregate `validate`; push filters currently include only `main`. Retain jobs/Default calls, add `v2` push coverage and PostgreSQL CI; record actual candidate outcomes separately. |

## Implementation and evidence limits

This map is static baseline evidence. It neither adds PostgreSQL runtime support nor declares any SQL Server statement defective. [PG-00](../acceptance/WHMS-PG-00.md) tracks review; [PG-01](../acceptance/WHMS-PG-01.md) requires real provider, migration, HTTP, typed-value, CI and provenance results. Future increments expand the capability boundary only after their mapped schema/guard/service tests. Historical SQL Server receipts retain their original tested SHA and provider; production remains subject to Q-11/WHMS-06B.


## PG02 independent contract and harness extension

The static baseline inventory above keeps its original meaning. [PG02 acceptance](../acceptance/WHMS-PG-02.md), [engineering specification](WHMS-PG-02.md) and [impact plan](../acceptance/evidence/WHMS-PG-02-IMPACT.md) add the current-stage contract without editing historical DefaultDB migrations.

| Source | PG02 mapping and verification boundary |
|---|---|
| [CatalogContract.cs](../../tests/postgres/CatalogContract.cs) | Seven exact IDs/types, eight Name expression indexes, function and literal Unicode vector, 17 new tables/seeds, source prefixes, complete fixture and external ledgers, and closed owner-aligned diagnostic sets |
| [FoundationContract.cs](../../tests/postgres/FoundationContract.cs), [Receipt.cs](../../tests/postgres/Receipt.cs) | Preserve original five-version/140-row PG01 facts and default observation values; map changed current-stage expectations explicitly; focused results remain ineligible with a complete outstanding Full vector |
| [PostgresDatabase.cs](../../tests/postgres/PostgresDatabase.cs) | Separate generated owned database instances; stage-aware full catalog snapshots and optional identity state; CHECK/FK/CASCADE/nulls-not-distinct/function observations; unknown expression index rejection retained |
| [ApplicationProcess.cs](../../tests/postgres/ApplicationProcess.cs), [Invoke-PostgresSmoke.ps1](../../scripts/build/Invoke-PostgresSmoke.ps1) | Independently qualified current/baseline source, manifests, inventory and working/content roots; existing plain/disjoint/scratch guards before mutation; current assembly references only; measured copies and original-token cleanup |
| [ProviderCases.cs](../../tests/postgres/ProviderCases.cs), [HttpCases.cs](../../tests/postgres/HttpCases.cs) | Stage-specific seven-version selection, exact admitted catalog scripts/routes, restricted admin and ordinary Warehouse:View envelopes, PostgresCatalogs identity and account/query expectations; actual PG02 runtime remains pending |
| [FixtureRegressionCases.cs](../../tests/postgres/FixtureRegressionCases.cs) | Pure ContractProbe for real ledger validation and path/provenance admission; original real-SQL primary-error, unexpected-expression-index and bounded process-drain intent retained |

Task 1 changes contracts/harness only. The new runtime dispatchers fail incomplete until their owning tasks land; no synthetic probe constitutes migration, business, HTTP/browser, SQL Server or hosted qualification. The temporary baseline process is disposed after upgrade setup; its measured copy remains inside the original owned scratch slot until final guarded cleanup, as recorded in the implementation plan's resource ruling.

## PG02 hosted implementation map

The [candidate report](../acceptance/evidence/WHMS-PG-02-IMPLEMENTATION.md) supersedes the Task 1 runtime status above. Keep the earlier static counts tied to their audit revision.

| Area | Application source under src/MyWHMS.Web | Independent observation |
|---|---|---|
| Seven versions, upgrade, exact schema and stage | Migrations/Postgres 0100 and 0200, DataMigrations, PostgresSchemaContract | CatalogSchemaCases and the two-process qualified rebuild |
| Uniqueness and native search | CatalogNameEquality, CatalogNameUniqueBehavior, CatalogNameListHandler, named entity list handlers | CatalogNameCases, CatalogHttpNameCases and accent-lookup.mjs |
| Decimals, numbering and UOM | ProductRow, ProductUnitConversionRow, TaxRow, DocumentNumberAllocator, ProductUnitSnapshots, ProductSaveHandler, InventoryMasterData | CatalogCrudCases, CatalogNumberCases, CatalogUnitCases, live HTTP and exact-decimal.mjs |
| Authorization, role and scope | WarehouseScope, SessionContext, UserDataScript, RoleSaveHandler, DatabaseCapabilities, DatabaseCapabilityMiddleware and DashboardIndex | WarehouseScopeCases, CatalogHttpRoleCases, WarehouseSecurityMatrix and warehouse-scope.mjs |
| Native browser and export | Unchanged native page interactions and ListExcel routes | CatalogBrowserCases, CatalogBrowserScopeCases, CatalogBrowserWorkbookCases, CatalogWorkbookOracle, CatalogConsoleContract and the hashed shared error listener |
| Qualification | [PostgreSQL job and Windows successor](../../.github/workflows/whms-postgres.yml), the existing runtime/vendor matrices | [Impact plan](../../tests/qualification/pg02-impact.json), [coordinator](../../tests/qualification/Invoke-PG02SqlBusiness.ps1), HistoricalInventoryContracts and [external ledger](../acceptance/evidence/WHMS-PG-02-COMPOSITE.json) |

Inventory history on SQL Server is an actual regression obligation here. PostgreSQL posting and history storage start in PG-03. The current PostgreSQL history-free path is guarded by its admitted schema stage.
