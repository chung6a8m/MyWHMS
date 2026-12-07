export interface WarehouseDashboardRow {
    WarehouseId?: number;
    WarehouseName?: string;
    InventoryValue?: string;
    UnvaluedItems?: number;
    StockItems?: number;
    OpenPurchaseOrders?: number;
    OpenSalesOrders?: number;
    PostedMovements?: number;
}