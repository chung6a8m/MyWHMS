namespace MyWHMS.WarehouseSecurity.Columns;

[ColumnsScript(InferKey = true)]
[BasedOnRow(typeof(UserWarehouseGrantRow), CheckNames = true)]
public class UserWarehouseGrantColumns
{
    [EditLink, DisplayText(TextKey = "Db.Shared.RecordId"), AlignRight]
    public int? Id { get; set; }
    public string? Username { get; set; }
    public string? WarehouseName { get; set; }
    public bool? AllWarehouses { get; set; }
}