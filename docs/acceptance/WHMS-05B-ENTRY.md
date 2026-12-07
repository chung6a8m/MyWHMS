# WHMS-05B reports and dashboard entry

WHMS-05A closed and merged in [PR #21](https://github.com/chung6a8m/MyWHMS/pull/21). WHMS-05B covers operational reports, exports and a dashboard. The warehouse authorization and date rules carry forward. [05A closeout](WHMS-05A.md) · [Increment contract](../roadmap/INCREMENTS.md) · [Security architecture](../architecture/SECURITY_ARCHITECTURE.md)

## Source mapping

The local-only Indotalent checkout is pinned at `10d2fb5782cc1a371040a88f02de265c455dd643`. The source and routes below are inventoried under `05B-REPORT-01`. [Local-only pin](../../vendor/baselines.lock.json) · [Feature parity matrix](../porting/FEATURE_PARITY_MATRIX.md) · [Source inventory](../porting/INDOTALENT_SOURCE.tsv)

| Source paths in the local checkout | Observed behavior |
|---|---|
| `Core/Application/Features/InventoryTransactionManager/Queries/GetInventoryStockList.cs` and `GetInventoryTransactionList.cs` | Stock groups confirmed physical transaction records by warehouse and product, excluding system warehouses. Transaction queries serve the underlying movement and transaction lists. |
| `Presentation/ASPNET/FrontEnd/Pages/PurchaseReports/PurchaseReportList.cshtml.js` and `SalesReports/SalesReportList.cshtml.js` | Purchase and sales reports load source rows into their report grids. Commercial list and printable routes are recorded in the source inventory. |
| `Core/Application/Features/DashboardManager/Queries/GetCardsDashboard.cs`, `GetInventoryDashboard.cs`, `GetPurchaseDashboard.cs` and `GetSalesDashboard.cs` | Cards aggregate transactions and commercial activity. Inventory, sales and purchase series group data and sometimes convert fractional values to integers. |

## Design

- Stock reads the current transactional balance, with signed on-hand and available quantities, reserved quantity, known valuation and base UOM. Movement groups summarize posted ledger effects. Transactions retain posting order, the source and business date where permitted, UTC, source type and exact signed quantities and values. Keep unknown historical valuations visible. Use the ledger and its linked adjustments for independent reconciliation.
- Purchase and sales reports read their commercial order headers and distinguish their recorded order date, state, currency, subtotal, tax and total. Closed orders remain visible under scope. Use the original currency on rows whose order was confirmed before a currency change.
- Apply warehouse scope before filters, paging, grouping and export. A one-warehouse operator sees that warehouse's stock effects, including their part of a transfer. Transfer identity and source details require both warehouse scopes under Q-09. Authenticated users with no grants see no data. Reporting requires View. Spreadsheet and print require View and Export.
- Use one query reader for browser tables, downloadable XLSX and a localized browser-print document. Render authoritative decimals as text in XLSX so values beyond its numeric precision remain exact. Browser print can save the report as PDF through the browser. Apply the same filters to all rows in the export within the documented 10,000-row bound. Reject larger requests so the operator can narrow the report.
- Use an accessible table for each report and warehouse dashboard summary. The dashboard shows scoped order counts, stock positions with known or unknown value, and posted movement counts by warehouse. Place totals ahead of warehouse detail. Keep units attached to individual product quantities and use ordinal dates and the configured company display precision where appropriate. Reuse the native home route and keep a usable landing page for users without View.

## Planned acceptance cases

| Case | Expected behavior to verify |
|---|---|
| 05B-QTY-01 | Reconcile exact warehouse/product stock, reservation and signed availability against independent SQL. Group posted ledger movements by product and warehouse, including compensation. Verify that confirmed unposted documents have no ledger effect. |
| 05B-VAL-01 | Reconcile movement and stock values, including negative stock settlement and unknown-valued history. Verify decimal precision beyond floating-point transport and preserve known zero versus unknown value. |
| 05B-SEC-01 | View, Export and warehouse scope compose on lists, summaries, print and XLSX. Verify explicit out-of-scope filters, same-session grant revocation, transfer identity redaction and no cross-warehouse aggregate disclosure. |
| 05B-COM-01 | Verify purchasing and sales totals, tax, document date and the frozen commercial currency against persisted source rows. |
| 05B-I18N-01 | Verify localized report labels and exact decimal output in Vietnamese and English through the browser and exported files. Check native home rendering, filter results, mobile table navigation and keyboard-reachable report controls. |
