namespace MyWHMS.Purchasing.Columns;

[ColumnsScript(InferKey = true), BasedOnRow(typeof(PurchaseOrderRow), CheckNames = true)]
public sealed class PurchaseOrderColumns
{
    [EditLink, Width(140)]
    public string? Number { get; set; }
    [Width(160)]
    public string? WarehouseName { get; set; }
    [Width(200)]
    public string? VendorName { get; set; }
    [Width(110), SortOrder(1, true)]
    public DateTime? OrderDate { get; set; }
    [Width(130)]
    public int? State { get; set; }
}

[ColumnsScript(InferKey = true), BasedOnRow(typeof(PurchaseReceiptRow), CheckNames = true)]
public sealed class PurchaseReceiptColumns
{
    [EditLink, Width(140)]
    public string? Number { get; set; }
    [Width(140)]
    public string? PurchaseOrderNumber { get; set; }
    [Width(160)]
    public string? WarehouseName { get; set; }
    [Width(110), SortOrder(1, true)]
    public DateTime? DocumentDate { get; set; }
    [Width(130)]
    public int? State { get; set; }
}
