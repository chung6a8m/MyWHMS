namespace MyWHMS.MasterData.Columns;

[ColumnsScript(InferKey = true)]
[BasedOnRow(typeof(CustomerContactRow), CheckNames = true)]
public class CustomerContactColumns
{
    [EditLink, DisplayText(TextKey = "Db.Shared.RecordId"), AlignRight]
    public int? Id { get; set; }
    [EditLink]
    public string? Number { get; set; }
    public string? Name { get; set; }
    public string? Description { get; set; }
    public string? JobTitle { get; set; }
    public string? PhoneNumber { get; set; }
    public string? EmailAddress { get; set; }
    [Hidden, QuickFilter]
    public int? CustomerId { get; set; }
    public string? CustomerNumber { get; set; }
}
