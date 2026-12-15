# WHMS-PG-03A Task 1 — Source audit and transaction order

**Candidate audit; runtime NOT_VERIFIED.** Exact remote source `62164383fe0e42d4cc8731a6e9be22b5c0c45e28`, tree `ee995354375ae9b02df78cc59c93e4f25705ef7c`. PG02 implementation `40d41f9da5cedc38451eb6f4f3d3ffebab248494` remains the original tested source. [Entry](WHMS-PG-03A.md) · [Acceptance](../acceptance/WHMS-PG-03A.md). The source observations below are from reading the cited files at this SHA through the GitHub connector, not from executing their SQL. This is a first pass over the inventory/workflow core and selected shared callers, not a compiler-generated or exhaustive transitive call graph.

## Resource and transaction ownership

`BusinessUnitOfWork` captures native transaction identity at creation and observes native commit/rollback before consumer callbacks. BusinessServiceEndpoint binds native UnitOfWork in OnActionExecuting; native endpoints remain completion owners. The existing InventoryLocks.Acquire and InventoryWrites.Atomic take connection-only arguments in Inventory/Services/InventoryLocks.cs (blob `8bb5db5479c93234c8f98e1dac0c3cf0a36957f7`, lines 7–36). SQL Server uses transaction-owned sp_getapplock, Shared/Exclusive, 10,000 ms, InventoryBusy for a negative return; Atomic uses SAVE TRANSACTION and conditional XACT_STATE()=1 rollback. Do not change the SQL Server path merely to add PG support. Helpers cannot prove lifetime from a connection alone; Task 2 must keep the captured active owner explicit at the new PG boundary without promoting stale handles.

The current source keys are formed invariantly except UUID D format (already invariant):

| Family | Literal resource format | Source |
|---|---|---|
| Operation | Inventory:Operation:{operationId:D} | InventoryOperationIdentity.Lock 7–8 |
| Posting document identity | Inventory:Document:{source byte}:{documentType}:{documentId} | QuantityPosting.Post 52–55 |
| Lifecycle | Inventory:Lifecycle:{id} | InventoryDocuments 503–506 |
| Reversal | Inventory:Reversal:{originalOperationId:D} | InventoryReversals.Reverse 30 |
| Reservation | Inventory:ReservationOrder:{orderId} | InventoryReservations 143 |
| Balance | Inventory:Balance:{warehouseId}:{productId} | QuantityPosting 197–204; Reservations 166–172; Reversals 60–64; StockCountWorkflow 259 |
| Policy | Inventory:NegativePolicy:{warehouseId} | NegativeStockPolicy 19,52,81 |
| PO / SO | Purchasing:Order:{id}; Sales:Order:{id} | PurchaseOrders 170,186; SalesOrders 183,199 |
| Transfer | Inventory:WarehouseTransfer:{id} | TransferWorkflow 182 |
| Adjustment | Inventory:StockAdjustment:{id} | StockAdjustmentWorkflow 142–144,212 |
| Count | Inventory:StockCount:{id} | StockCountWorkflow 165,383 |

PG design candidate, frozen as a proposed engineering encoding for independent review: SHA-256 of strict UTF-8 bytes of `MyWHMS.InventoryLock/v1` followed by one NUL byte and the exact canonical resource string; interpret the first eight digest bytes as a signed big-endian Int64. Use a typed bigint parameter and transaction-level advisory shared/exclusive locks, never session locks. No culture-dependent formatting, Unicode normalization or case folding is added to resource identity. Existing callers must still establish canonical identity equal to their actual business/database equality semantics before enabling any workflow. Hash collisions can only introduce extra contention when identical resources always map identically; this is not a proof of collision freedom. `TransactionContract.KeyCases` freezes 19 literal values from an independent Python standard-library calculation; the .NET reference probe checks those literals, not the candidate implementation. Keep 10-second inventory lock budget, with actual cancellation, failure and cleanup probes. Same logical resource must exclude competing owners even before a balance row exists.

## Observed order and nesting (not a global precedence proof)

In the table, W is warehouse row then active Users row then matching grant row; P is sorted Product parent; C is CompanySettings; B is sorted (warehouse, product) logical balance; L is document lifecycle; O is operation identity; R is reservation order; N is negative policy. Outer authorization checks can occur before locks and again after reads. All paths use one UOW; nested calls must not acquire a second owner. Existing SQL Server hints and queries remain unchanged. Exact paths are under src/MyWHMS.Web/Modules.

| Source and line anchors | Observed sequence / Atomic scopes |
|---|---|
| Inventory/Services/QuantityPosting.cs 41–84,145–172,197–204,276– | W → O → posting-document → replay scope recheck when necessary → sorted R → N → C → sorted P → sorted B → InventoryQuantityPost |
| Inventory/Services/InventoryReservations.cs 29–78,93–134,156–172 | W → R → possible other-warehouse recheck on replay → sorted P and B; InventoryReservationConfirm / InventoryReservationRelease |
| Inventory/Services/InventoryReversals.cs 15–72,160– | Read original → W → reversal O → original-operation reversal key → sorted R → C → sorted P → sorted B → InventoryReversal |
| Inventory/Services/InventoryDocuments.cs 44–56,68–87,106–164,210–277,285–376,479–510 | Create/receipt parent before child when applicable; update/confirm/cancel LockAndAuthorize sorted parents then L then W; Confirm C→P/UOM; Post/Reverse O then outer InventoryDocPost/InventoryDocReverse nests QuantityPosting/InventoryReversal; variance O,N,C,P before newly created L and nested posting. Other scopes InventoryDocCreate, InventoryTransferReceipt, InventoryDocUpdate, InventoryDocConfirm, InventoryDocCountVariance |
| Inventory/Services/NegativeStockPolicy.cs 14–52 | W → exclusive N → optional P → InventoryNegativePolicySet; posting takes shared sorted N |
| Purchasing/Services/PurchaseOrders.cs 24–48,80–116,143–189 | New W; existing PO key and row UPDLOCK then W; Confirm C, tax row, ordered P/UOM; PurchaseOrderSave/Confirm |
| Purchasing/Services/PurchaseReceipts.cs 13–65,84–149 | PO parent → receipt L → W; Save nests InventoryDocCreate/Update in PurchaseReceiptSave; PostAmountReceipt callback and Reverse nested inventory document flow; Inspect also uses parent/receipt owner |
| Sales/Services/SalesOrders.cs 26–50,82–140,152–218 | SO key and row → W → reservation sequence candidate and R → C/tax/P/UOM; SalesOrderConfirm nests InventoryReservationConfirm; SalesOrderFinish nests release; SalesOrderSave |
| Sales/Services/SalesDeliveries.cs 13–63,72–123 | SO parent → delivery L → W → document operation; SalesDeliverySave nested document creation/update; Post/Reverse/Inspect delegate to InventoryDocuments |
| Transfers/Services/TransferWorkflow.cs 43–74,105–163,176–235 | Transfer key → dispatch L → receipt L if present (writes) → both W → O (operation commands) → WarehouseTransferChange nested document flow; Receive may C before creation/post of new receipt; Save outer WarehouseTransferSave; shared Inspect/LockAuthorized does not take same exclusive document locks |
| Adjustments/Services/StockAdjustmentWorkflow.cs 36–82,95–152 | W/new document or existing L → workflow key when write → W; StockAdjustmentSave/Change wraps nested document methods; shared Retrieve/Inspect differs from write |
| StockCounts/Services/StockCountWorkflow.cs 31–64,87–173,177–259,304 | Count key → optional variance L → W → O for operation; StockCountSave/Change; Confirm C,P,B; Post N,C,P,B then nested PostStockCountVariance (including new document L); lock all counted keys even missing balance/zero variance |
| Returns/Services/CommercialReturns.cs 27–83,93–120,169–193 | Source L → return L → W; CommercialReturnCreate nests document Create; Confirm/Cancel/Post/Reverse/Inspect delegate to document paths |
| WarehouseSecurity/Services/WarehouseScope.cs 93–218 | RequireActiveConnection; PG ReadCommitted provider and SHOW server check; distinct sorted warehouse IDs; shared warehouse for normal write, update for changes; shared active account and one matching grant ordered Id. All-warehouse case skips warehouse row |
| Inventory/Services/InventoryMasterData.cs 9–65; MasterData/Services/ProductUnitSnapshots.cs 73–87,128–153 | PG parent FOR SHARE capture/lock; FOR UPDATE change; conversion FOR SHARE. RequireReadCommitted checks provider and server; no-history stage guard remains seven-version exact |
| MasterData/Product/RequestHandlers/ProductSaveHandler.cs 35–60; ProductUnitConversion save/delete; Settings/CompanySettings save | Same parent protocol (P or C exclusive), current history admission, conversion mutation. No inventory history introduced in A |
| Administration/PermissionUpdateLock.cs 10–23; grant native save/delete and warehouse update/delete handlers | PG Users/Roles parent FOR UPDATE before replacement; native grant row updates/deletes conflict with scope row lock; warehouse change goes through RequireForWarehouseChange; user disable through native user save. Retain original PG02 race proofs |
| MasterData/Services/DocumentNumberAllocator.cs 19–43 | Bound UOW, ReadCommitted, atomic counter UPDATE RETURNING (PG) / OUTPUT (SQL), NumberSequenceUnavailable |
| Purchasing/PurchasingEndpoints.cs; Sales/SalesEndpoints.cs; Transfers/WarehouseTransferEndpoint.cs; Adjustments/StockAdjustmentEndpoint.cs; StockCounts/StockCountEndpoint.cs; Returns/CommercialReturnEndpoint.cs | All audited endpoints inherit BusinessServiceEndpoint; command and transactional retrieve/inspect use caller UOW, no new generic endpoint retry. WarehouseAttachments has a separate explicit Begin(write) upload owner at line 102 and uses scope in AuthorizeOwner at line 168; it remains unported |

### Risks to prove, not established defects

1. SQL Server lock acquisition results and PostgreSQL failed-transaction behavior are not interchangeable. PostgreSQL rollback-to-savepoint can release locks acquired after that savepoint. Nested posting, reversal, stock count, transfer, and sales reservation paths must prove which locks persist; no helper may claim an after-savepoint lock is still held. Keep caller pre-savepoint state and ensure whole command rolls back on unrecoverable failure.
2. Existing order is not one global linear order: document post enters L before W/O, direct posting enters W before O/posting key; replay/parent/transfer/count paths can request additional resources under earlier locks. The actual reachable conflicts require a reviewed call graph and wait observations. For example, transfer Receive may hold C before later nested N; ordinary posting N precedes C. Do not treat this as an observed deadlock or blindly reorder SQL Server. Later consumer admission is blocked until the composed path proves consistent order.
3. Repeated shared/exclusive requests need explicit mode/ordering policy; do not silently upgrade from shared to exclusive on another key order. First-row probe must assert independent state when the original row is absent.
4. Native exception wrapper and read/inspect callers must be exhaustively enumerated before Task 4 integration. CatalogNameCases already observes original 23505 + UX_UnitMeasure_Name with native localized UniqueViolation, so preserve that path. Known PG02 FK/CHECK/not-null/numeric failures must not become generic duplicate/busy errors. No new domain error policy here.
5. Existing UOW active check does not itself establish server ReadCommitted; PG02 ProductUnitConfiguration and WarehouseScope check both provider property and SHOW transaction_isolation. Preserve that dual admission. Cancellation or connection loss during commit is not known rollback; persistent reconciliation belongs to PG03C.

## Independent planned vector and diagnostics

`tests/postgres/TransactionContract.cs` defines 91 source-authored obligations across 12 groups, 82 fixture and 9 hosted/composite obligations. The pure probe consumes the existing Receipt.Validate and deliberately rejects missing, failed, duplicate and unexpected rows. Its synthetic inputs never become native runtime assertions. Selections Locks, Savepoints, ErrorsRetry and Regression partition the planned fixture Full vector; Hosted is separate. The current PG01/PG02 runtime adapter deliberately rejects PG03A. Introduce explicit runtime admission and real fixtures in Task 2 only when the execution path exists; no stub PASS. The 19 signed key literals are now explicit. Timeout/cancellation mechanics, complete constraint/consumer map, exhaustive transitive call graph and independent review remain outstanding.

## CI and impact routing

Task 1 changes only planning docs, the test contract and pure probe hook. No app, migration, generated assets, dependency, publish profile, vendor or workflow changes. The current PG02 Full adapter executes --contract-probe before starting Full. The existing 591/140 runtime vectors remain fixed. The existing PG02 Windows coordinator checks the entire delta from 65cc659b (including the previous PG02 closeout and PG03A entry docs). The living template is extended by exact changed path/status, preserving earlier historical receipt/template blob identities. Both SQL current suites are still EXECUTE; no reused runtime result is relabeled. Do not claim a new PG03A qualification from these existing PG02 runs.

Before Task 2+ changes, materialize a new PG03A reviewed plan from the actual candidate and applicable evidence-tested SHA(s), not a blanket allowlist. Distinguish PG03A runtime fixture and hosted external join from PG02 Full/HTTP/Browser, preserve both existing OS matrices and Default profile, and retain all original receipts. Shared transaction/authorization/harness change selects affected PG02 and SQL current suites; if scope cannot be bounded expand. No new app schema or capabilities in A.

The current session has no Git checkout, .NET SDK, PowerShell or real PostgreSQL. Connector inspection established the listed source blobs, and Python standard-library SHA-256/struct computed the 19 literal signed reference keys. No C# compile, database, native lock/savepoint experiment, initial failing executable run or independent follow-up review occurred in this session. Retain pure CI receipts and any actual failures when available. Task 1 is a reviewable candidate, not closed; missing exhaustive call-site and constraint/key review remains explicitly outstanding.

### Structured error evidence carried from PG02 (not a new error mapper)

The existing independent CatalogContract names 17 non-PK unique definitions, 12 FKs and eight CHECKs. The direct SQL cases preserve SQLSTATE and exact named constraint, where supplied. Explicit anchors to preserve include:

| Native state | Exact known examples / required treatment |
|---|---|
| 23505 | UX_UnitMeasure_Name (native localized UniqueViolation already observed), UX_ProductUnitConversion_ProductId_UnitMeasureId, UX_UserWarehouseGrant_UserId_WarehouseId, UX_NumberSequence_SequenceKey; no blanket mapping of other names. |
| 23503 | FK_Product_BaseUnitMeasureId, FK_ProductUnitConversion_ProductId, FK_UserWarehouseGrant_WarehouseId; retain actual provider/constraint and existing service semantics. |
| 23514 | CK_Product_UnitPrice, CK_ProductUnitConversion_Factor, CK_CompanySettings_Singleton, CK_UserWarehouseGrant_Scope; never retry as a transient failure. |
| 23502 / 22003 | Actual required-column / exact numeric range failures, even when ConstraintName is absent. Preserve structured identity, no retry. |
| 55P03 / 40P01 / 40001 / 25P02 / 57014 | New PG03A probes must force actual timeout, deadlock, serialization, aborted and cancellation paths. Only a known rollback at the owner boundary may permit a bounded whole-command retry; unknown commit outcome is not a transient retry. |

Source: tests/postgres/CatalogContract.cs lines 81–121, CatalogSchemaCases.cs lines 279–391 and CatalogNameCases.cs lines 266–290. These names are from the original PG02 contract, not newly discovered runtime evidence. Future inventory constraints are not yet admitted; Task 4 must bind the exact probe and applicable domain mapping by source and observed native SQLSTATE. No new domain-specific mapping is asserted by this table.
