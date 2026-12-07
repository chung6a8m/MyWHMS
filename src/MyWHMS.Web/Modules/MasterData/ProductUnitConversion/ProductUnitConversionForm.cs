namespace MyWHMS.MasterData.Forms;

[FormScript(InferKey = true)]
[BasedOnRow(typeof(ProductUnitConversionRow), CheckNames = true)]
public class ProductUnitConversionForm
{
    public int? ProductId { get; set; }
    public int? UnitMeasureId { get; set; }
    public string? FactorText { get; set; }
}
