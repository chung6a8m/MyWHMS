namespace MyWHMS.Transfers.Columns;

[ColumnsScript(InferKey = true), BasedOnRow(typeof(WarehouseTransferRow), CheckNames = true)]
public sealed class WarehouseTransferColumns
{
    [EditLink, Width(145)]
    public string? Number { get; set; }

    [Width(180)]
    public string? SourceWarehouseName { get; set; }

    [Width(180)]
    public string? DestinationWarehouseName { get; set; }

    [Width(115), SortOrder(1, true)]
    public DateTime? DocumentDate { get; set; }

    [Width(130)]
    public int? State { get; set; }
}
