using MyWHMS.Common;

namespace MyWHMS.Settings.Columns;

[ColumnsScript(InferKey = true)]
[BasedOnRow(typeof(TaxRow), CheckNames = true)]
public class TaxColumns
{
    [EditLink, DisplayText(TextKey = "Db.Shared.RecordId"), AlignRight]
    public int? Id { get; set; }
    [EditLink]
    public string? Name { get; set; }
    public string? Description { get; set; }
    [ExactDecimalFormatter, AlignRight, Sortable(false)]
    public string? PercentageText { get; set; }
}
