namespace MyWHMS.Reports;

public sealed class WarehouseReportRequest : ServiceRequest
{
    public string Report { get; set; } = "Stock";
    public int? WarehouseId { get; set; }
    public string? FromDate { get; set; }
    public string? ToDate { get; set; }
    public string? ContainsText { get; set; }
    public int Skip { get; set; }
    public int Take { get; set; }
}

public sealed class WarehouseReportResponse : ServiceResponse
{
    public WarehouseReportColumn[] Columns { get; set; } = [];
    public WarehouseReportRow[] Rows { get; set; } = [];
    public bool HasMore { get; set; }
    public string Currency { get; set; } = "";
    public int DisplayDecimals { get; set; }
}

public sealed class WarehouseReportColumn
{
    public string Key { get; set; } = "";
    public string Title { get; set; } = "";
    public string Format { get; set; } = "";
}

public sealed class WarehouseReportRow
{
    public string?[] Values { get; set; } = [];
}

public sealed class WarehouseReportOptionsResponse : ServiceResponse
{
    public WarehouseReportWarehouse[] Warehouses { get; set; } = [];
}

public sealed class WarehouseReportWarehouse
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public sealed class WarehouseDashboardResponse : ServiceResponse
{
    public string Currency { get; set; } = "";
    public int DisplayDecimals { get; set; }
    public WarehouseDashboardRow[] Warehouses { get; set; } = [];
    public WarehouseDashboardClassification[] PartnerClassifications { get; set; } = [];
    public WarehouseDashboardOrderLine[] RecentPurchaseLines { get; set; } = [];
    public WarehouseDashboardOrderLine[] RecentSalesLines { get; set; } = [];
}

public sealed class WarehouseDashboardOrderLine
{
    public string OrderId { get; set; } = "";
    public string LineId { get; set; } = "";
    public string OrderNumber { get; set; } = "";
    public string OrderDate { get; set; } = "";
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = "";
    public string Partner { get; set; } = "";
    public string Product { get; set; } = "";
    public string Unit { get; set; } = "";
    public string Quantity { get; set; } = "";
    public string UnitPrice { get; set; } = "";
    public string Currency { get; set; } = "";
}

public sealed class WarehouseDashboardClassification
{
    public string Kind { get; set; } = "";
    public string Name { get; set; } = "";
    public int State { get; set; }
    public string Unit { get; set; } = "";
    public string Quantity { get; set; } = "";
}

public sealed class WarehouseDashboardRow
{
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = "";
    public string? InventoryValue { get; set; }
    public int UnvaluedItems { get; set; }
    public int StockItems { get; set; }
    public int OpenPurchaseOrders { get; set; }
    public int OpenSalesOrders { get; set; }
    public int PostedMovements { get; set; }
}
