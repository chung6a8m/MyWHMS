namespace MyWHMS.Settings.Columns;

[ColumnsScript(InferKey = true)]
[BasedOnRow(typeof(NumberSequenceRow), CheckNames = true)]
public class NumberSequenceColumns
{
    [EditLink, DisplayText(TextKey = "Db.Shared.RecordId"), AlignRight]
    public int? Id { get; set; }
    [EditLink]
    public string? SequenceKey { get; set; }
    public string? Prefix { get; set; }
    public int? LastValue { get; set; }
}
