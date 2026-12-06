# Preliminary feature parity matrix

The Indotalent source pin is `master` at `10d2fb5782cc1a371040a88f02de265c455dd643` and is available as an Owner-approved local-only reference. Paths below are research targets under Core/Domain/Entities and Core/Application/Features. Exact behavior and UI/test coverage are NOT_ANALYZED for every row. See [baseline lock](../../vendor/baselines.lock.json) and [rights review](../../vendor/THIRD-PARTY-NOTICES.md).

| Source entity / feature manager | Target | Increment |
|---|---|---|
| Company, NumberSequence, Tax | Settings | 01B |
| Warehouse, UnitMeasure, Product, ProductGroup | MasterData | 01B |
| Customer, CustomerCategory, CustomerGroup, CustomerContact | MasterData | 01B |
| Vendor, VendorCategory, VendorGroup, VendorContact | MasterData | 01B |
| InventoryTransaction | Ledger/balance | 02A–C |
| PurchaseOrder, PurchaseOrderItem, GoodsReceive | Purchasing | 03A |
| SalesOrder, SalesOrderItem, DeliveryOrder | Sales | 03B |
| TransferIn, TransferOut | Inventory | 04A |
| NegativeAdjustment, PositiveAdjustment, Scrapping | Inventory | 04B |
| StockCount | Inventory | 04C |
| SalesReturn, PurchaseReturn | Sales/Purchasing | 05A |
| InventoryTransactionManager, DashboardManager, reports | Reporting | 05B |
| FileDocument, FileImage | Attachments | 05C |
| Todo, TodoItem, security/token/logging features | Assess utilities; native membership/security replacement | 01A/05C |

Owner-approved enhancements: warehouse scope, reservation, configurable negative stock, warehouse moving average, document correction, multiple UOM, localization, currency/precision/date. Track separately with acceptance gates; no claim that baseline implements them. Add route/source SHA, rule IDs, target, test IDs, status and evidence per use case during 01A.
