namespace MyWHMS.StockCounts.Columns;

[ColumnsScript(InferKey = true), BasedOnRow(typeof(StockCountRow), CheckNames = true)]
public sealed class StockCountColumns
{
    [EditLink, Width(145)]
    public string? Number { get; set; }

    [Width(200)]
    public string? WarehouseName { get; set; }

    [Width(115), SortOrder(1, true)]
    public DateTime? DocumentDate { get; set; }

    [Width(130)]
    public int? State { get; set; }
}
