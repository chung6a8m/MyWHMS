namespace MyWHMS.Settings.Columns;

[ColumnsScript(InferKey = true)]
[BasedOnRow(typeof(CompanySettingsRow), CheckNames = true)]
public class CompanySettingsColumns
{
    [EditLink, DisplayText(TextKey = "Db.Shared.RecordId"), AlignRight]
    public int? Id { get; set; }
    [EditLink]
    public string? Name { get; set; }
    public string? Description { get; set; }
    public string? BaseCurrency { get; set; }
    public short? DisplayDecimals { get; set; }
    public string? BusinessTimeZone { get; set; }
    public string? Street { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? ZipCode { get; set; }
    public string? Country { get; set; }
    public string? PhoneNumber { get; set; }
    public string? FaxNumber { get; set; }
    public string? EmailAddress { get; set; }
    public string? Website { get; set; }
}
