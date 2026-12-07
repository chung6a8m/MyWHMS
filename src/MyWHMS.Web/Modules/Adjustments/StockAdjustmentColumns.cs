namespace MyWHMS.Adjustments.Columns;

[ColumnsScript(InferKey = true), BasedOnRow(typeof(StockAdjustmentRow), CheckNames = true)]
public sealed class StockAdjustmentColumns
{
    [EditLink, Width(145)]
    public string? Number { get; set; }

    [Width(180)]
    public int? Kind { get; set; }

    [Width(180)]
    public string? ScrapWarehouseName { get; set; }

    [Width(115), SortOrder(1, true)]
    public DateTime? DocumentDate { get; set; }

    [Width(110)]
    public int? State { get; set; }
}
