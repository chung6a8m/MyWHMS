using MyWHMS.Common;

namespace MyWHMS.MasterData.Columns;

[ColumnsScript(InferKey = true)]
[BasedOnRow(typeof(ProductUnitConversionRow), CheckNames = true)]
public class ProductUnitConversionColumns
{
    [EditLink, DisplayText(TextKey = "Db.Shared.RecordId"), AlignRight]
    public int? Id { get; set; }
    public string? ProductNumber { get; set; }
    public string? UnitMeasureName { get; set; }
    [ExactDecimalFormatter, AlignRight, Sortable(false)]
    public string? FactorText { get; set; }
}
