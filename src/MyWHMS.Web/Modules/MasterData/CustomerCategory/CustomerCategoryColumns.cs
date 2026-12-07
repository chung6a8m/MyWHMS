namespace MyWHMS.MasterData.Columns;

[ColumnsScript(InferKey = true)]
[BasedOnRow(typeof(CustomerCategoryRow), CheckNames = true)]
public class CustomerCategoryColumns
{
    [EditLink, DisplayText(TextKey = "Db.Shared.RecordId"), AlignRight]
    public int? Id { get; set; }
    [EditLink]
    public string? Name { get; set; }
    public string? Description { get; set; }
}
