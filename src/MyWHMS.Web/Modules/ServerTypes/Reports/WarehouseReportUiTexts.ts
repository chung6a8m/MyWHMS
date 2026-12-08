import { proxyTexts } from "@serenity-is/corelib";

export const WarehouseReportUiTexts: {
    asKey(): typeof WarehouseReportUiTexts;
    asTry(): typeof WarehouseReportUiTexts;
    readonly AllWarehouses: string;
    readonly Apply: string;
    Column: {
        asKey(): typeof WarehouseReportUiTexts.Column;
        asTry(): typeof WarehouseReportUiTexts.Column;
        readonly Available: string;
        readonly BusinessDate: string;
        readonly Currency: string;
        readonly DocumentDate: string;
        readonly DocumentNumber: string;
        readonly DocumentType: string;
        readonly In: string;
        readonly LedgerId: string;
        readonly Net: string;
        readonly Number: string;
        readonly OnHand: string;
        readonly Out: string;
        readonly Party: string;
        readonly PostedAtUtc: string;
        readonly Product: string;
        readonly Quantity: string;
        readonly Reserved: string;
        readonly State: string;
        readonly Subtotal: string;
        readonly Tax: string;
        readonly Total: string;
        readonly Unit: string;
        readonly Value: string;
        readonly Warehouse: string;
    };
    DashboardClassification: {
        asKey(): typeof WarehouseReportUiTexts.DashboardClassification;
        asTry(): typeof WarehouseReportUiTexts.DashboardClassification;
        readonly CustomerCategory: string;
        readonly CustomerGroup: string;
        readonly Name: string;
        readonly Title: string;
        readonly Type: string;
        readonly Unit: string;
        readonly VendorCategory: string;
        readonly VendorGroup: string;
    };
    DocumentType: {
        asKey(): typeof WarehouseReportUiTexts.DocumentType;
        asTry(): typeof WarehouseReportUiTexts.DocumentType;
        readonly Adjustment: string;
        readonly Delivery: string;
        readonly GoodsReceive: string;
        readonly InventoryReversal: string;
        readonly Issue: string;
        readonly NegativeAdjustment: string;
        readonly PositiveAdjustment: string;
        readonly PurchaseReturn: string;
        readonly SalesReturn: string;
        readonly Scrapping: string;
        readonly StockCountVariance: string;
        readonly Transfer: string;
        readonly TransferIn: string;
        readonly TransferOut: string;
    };
    readonly Empty: string;
    readonly Export: string;
    readonly FromDate: string;
    readonly InvalidDateRange: string;
    readonly LoadFailed: string;
    readonly Loading: string;
    readonly Movements: string;
    readonly Next: string;
    readonly NoDashboardAccess: string;
    readonly NoWarehouseScope: string;
    readonly OpenPurchases: string;
    readonly OpenReports: string;
    readonly OpenSales: string;
    readonly Overview: string;
    readonly Pagination: string;
    readonly PostedMovements: string;
    readonly Previous: string;
    readonly Print: string;
    readonly PrintReceipt: string;
    readonly Purchasing: string;
    readonly RecentOrderDate: string;
    readonly RecentPurchaseLines: string;
    readonly RecentSalesLines: string;
    readonly RecentUnitPrice: string;
    readonly Report: string;
    readonly Results: string;
    readonly Sales: string;
    readonly Search: string;
    readonly ShowingRows: string;
    State: {
        asKey(): typeof WarehouseReportUiTexts.State;
        asTry(): typeof WarehouseReportUiTexts.State;
        readonly Cancelled: string;
        readonly Closed: string;
        readonly Confirmed: string;
        readonly Draft: string;
    };
    readonly Stock: string;
    readonly StockItems: string;
    readonly Title: string;
    readonly ToDate: string;
    readonly Transactions: string;
    readonly UnavailableWarehouse: string;
    readonly Unvalued: string;
    readonly UnvaluedItems: string;
    readonly Warehouse: string;
    readonly Warehouses: string;
} = /*#__PURE__*/ proxyTexts({}, 'Site.WarehouseReports.', {
    Column: {},
    DashboardClassification: {},
    DocumentType: {},
    State: {}
}) as any;
