namespace MyWHMS.Sales.Columns;

[ColumnsScript(InferKey = true), BasedOnRow(typeof(SalesOrderRow), CheckNames = true)]
public sealed class SalesOrderColumns
{
    [EditLink, Width(140)]
    public string? Number { get; set; }
    [Width(160)]
    public string? WarehouseName { get; set; }
    [Width(200)]
    public string? CustomerName { get; set; }
    [Width(110), SortOrder(1, true)]
    public DateTime? OrderDate { get; set; }
    [Width(130)]
    public int? State { get; set; }
}

[ColumnsScript(InferKey = true), BasedOnRow(typeof(SalesDeliveryRow), CheckNames = true)]
public sealed class SalesDeliveryColumns
{
    [EditLink, Width(140)]
    public string? Number { get; set; }
    [Width(140)]
    public string? SalesOrderNumber { get; set; }
    [Width(160)]
    public string? WarehouseName { get; set; }
    [Width(110), SortOrder(1, true)]
    public DateTime? DocumentDate { get; set; }
    [Width(130)]
    public int? State { get; set; }
}
