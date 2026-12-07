namespace MyWHMS.MasterData.Columns;

[ColumnsScript(InferKey = true)]
[BasedOnRow(typeof(ProductRow), CheckNames = true)]
public class ProductColumns
{
    [EditLink, DisplayText(TextKey = "Db.Shared.RecordId"), AlignRight]
    public int? Id { get; set; }
    [EditLink]
    public string? Number { get; set; }
    public string? Name { get; set; }
    public string? Description { get; set; }
    public bool? Physical { get; set; }
    [DisplayText(TextKey = "Db.MasterData.Product.UnitPriceText"), AlignRight, Sortable(false)]
    public string? UnitPriceDisplay { get; set; }
    public string? BaseUnitMeasureName { get; set; }
    public string? ProductGroupName { get; set; }
}
