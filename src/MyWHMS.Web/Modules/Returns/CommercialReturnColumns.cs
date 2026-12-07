namespace MyWHMS.Returns.Columns;

[ColumnsScript(InferKey = true), BasedOnRow(typeof(CommercialReturnRow), CheckNames = true)]
public sealed class CommercialReturnColumns
{
    [EditLink, Width(135), SortOrder(2, true)]
    public string? Number { get; set; }

    [Width(160)]
    public string? Kind { get; set; }

    [Width(155)]
    public string? SourceNumber { get; set; }

    [Width(170)]
    public string? WarehouseName { get; set; }

    [Width(115), SortOrder(1, true)]
    public DateTime? DocumentDate { get; set; }

    [Width(110)]
    public int? State { get; set; }
}
