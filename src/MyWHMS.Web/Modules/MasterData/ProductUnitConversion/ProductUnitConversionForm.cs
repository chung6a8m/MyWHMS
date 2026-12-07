using MyWHMS.Common;

namespace MyWHMS.MasterData.Forms;

[FormScript(InferKey = true)]
[BasedOnRow(typeof(ProductUnitConversionRow), CheckNames = true)]
public class ProductUnitConversionForm
{
    public int? ProductId { get; set; }
    public int? UnitMeasureId { get; set; }
    [ExactDecimalEditor("0.000000001", "9999999999.999999999", 9)]
    public string? FactorText { get; set; }
}
