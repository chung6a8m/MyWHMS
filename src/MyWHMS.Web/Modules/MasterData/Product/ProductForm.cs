namespace MyWHMS.MasterData.Forms;

[FormScript(InferKey = true)]
[BasedOnRow(typeof(ProductRow), CheckNames = true)]
public class ProductForm
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    public bool? Physical { get; set; }
    public string? UnitPriceText { get; set; }
    public int? BaseUnitMeasureId { get; set; }
    public int? ProductGroupId { get; set; }
}
