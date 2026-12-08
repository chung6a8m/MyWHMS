namespace MyWHMS.Reports;

[NestedLocalTexts(Prefix = "Site.WarehouseReports.")]
public static class WarehouseReportUiTexts
{
    public static readonly LocalText Title = "Warehouse reports";
    public static readonly LocalText Report = "Report";
    public static readonly LocalText Stock = "Stock";
    public static readonly LocalText Movements = "Stock movements";
    public static readonly LocalText Transactions = "Inventory transactions";
    public static readonly LocalText Purchasing = "Purchasing";
    public static readonly LocalText Sales = "Sales";
    public static readonly LocalText Warehouse = "Warehouse";
    public static readonly LocalText AllWarehouses = "All accessible warehouses";
    public static readonly LocalText UnavailableWarehouse = "Unavailable warehouse";
    public static readonly LocalText Search = "Search";
    public static readonly LocalText FromDate = "From date";
    public static readonly LocalText ToDate = "Through date";
    public static readonly LocalText InvalidDateRange = "The end date must be on or after the start date.";
    public static readonly LocalText Apply = "Apply filters";
    public static readonly LocalText Export = "Export XLSX";
    public static readonly LocalText Print = "Print";
    public static readonly LocalText PrintReceipt = "Print receipt";
    public static readonly LocalText Results = "Report results";
    public static readonly LocalText Loading = "Loading warehouse data…";
    public static readonly LocalText LoadFailed = "Could not load warehouse data. Try again.";
    public static readonly LocalText Empty = "No results match the applied filters.";
    public static readonly LocalText ShowingRows = "Rows {0}–{1}";
    public static readonly LocalText Pagination = "Report pages";
    public static readonly LocalText Previous = "Previous";
    public static readonly LocalText Next = "Next";
    public static readonly LocalText Overview = "Warehouse overview";
    public static readonly LocalText OpenReports = "View warehouse reports";
    public static readonly LocalText NoDashboardAccess = "Your available pages are in the navigation menu.";
    public static readonly LocalText NoWarehouseScope = "No warehouses are available to your account.";
    public static readonly LocalText Warehouses = "Warehouses";
    public static readonly LocalText StockItems = "Stock positions";
    public static readonly LocalText OpenPurchases = "Open purchase orders";
    public static readonly LocalText OpenSales = "Open sales orders";
    public static readonly LocalText PostedMovements = "Posted movements";
    public static readonly LocalText RecentPurchaseLines = "Recent confirmed purchase order lines";
    public static readonly LocalText RecentSalesLines = "Recent confirmed sales order lines";
    public static readonly LocalText RecentOrderDate = "Order date";
    public static readonly LocalText RecentUnitPrice = "Unit price";
    public static readonly LocalText UnvaluedItems = "Unvalued positions";
    public static readonly LocalText Unvalued = "Unvalued";

    public static class DashboardClassification
    {
        public static readonly LocalText Title = "Order quantities by partner classification";
        public static readonly LocalText Type = "Classification";
        public static readonly LocalText Name = "Group or category";
        public static readonly LocalText Unit = "Order unit";
        public static readonly LocalText VendorGroup = "Vendor group";
        public static readonly LocalText VendorCategory = "Vendor category";
        public static readonly LocalText CustomerGroup = "Customer group";
        public static readonly LocalText CustomerCategory = "Customer category";
    }

    public static class Column
    {
        public static readonly LocalText Warehouse = "Warehouse";
        public static readonly LocalText Product = "Product";
        public static readonly LocalText Unit = "Base unit";
        public static readonly LocalText OnHand = "On hand";
        public static readonly LocalText Reserved = "Reserved";
        public static readonly LocalText Available = "Available";
        public static readonly LocalText Value = "Inventory value";
        public static readonly LocalText In = "Inbound";
        public static readonly LocalText Out = "Outbound";
        public static readonly LocalText Net = "Net movement";
        public static readonly LocalText LedgerId = "Ledger entry";
        public static readonly LocalText Quantity = "Quantity";
        public static readonly LocalText DocumentType = "Document type";
        public static readonly LocalText DocumentNumber = "Source document";
        public static readonly LocalText BusinessDate = "Posting business date";
        public static readonly LocalText DocumentDate = "Document date";
        public static readonly LocalText PostedAtUtc = "Posting time (UTC)";
        public static readonly LocalText Number = "Number";
        public static readonly LocalText Party = "Business partner";
        public static readonly LocalText State = "Status";
        public static readonly LocalText Subtotal = "Subtotal";
        public static readonly LocalText Tax = "Tax";
        public static readonly LocalText Total = "Total";
        public static readonly LocalText Currency = "Currency";
    }

    public static class DocumentType
    {
        public static readonly LocalText GoodsReceive = "Goods receipt";
        public static readonly LocalText Delivery = "Sales delivery";
        public static readonly LocalText PurchaseReturn = "Purchase return";
        public static readonly LocalText SalesReturn = "Sales return";
        public static readonly LocalText TransferOut = "Transfer dispatch";
        public static readonly LocalText TransferIn = "Transfer receipt";
        public static readonly LocalText InventoryReversal = "Inventory reversal";
        public static readonly LocalText PositiveAdjustment = "Positive adjustment";
        public static readonly LocalText NegativeAdjustment = "Negative adjustment";
        public static readonly LocalText Scrapping = "Scrap";
        public static readonly LocalText StockCountVariance = "Stock count variance";
        public static readonly LocalText Issue = "Stock issue";
        public static readonly LocalText Transfer = "Stock transfer";
        public static readonly LocalText Adjustment = "Stock adjustment";
    }

    public static class State
    {
        public static readonly LocalText Draft = "Draft";
        public static readonly LocalText Confirmed = "Confirmed";
        public static readonly LocalText Closed = "Closed";
        public static readonly LocalText Cancelled = "Cancelled";
    }
}
