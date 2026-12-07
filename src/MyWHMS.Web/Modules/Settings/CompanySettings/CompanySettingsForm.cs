namespace MyWHMS.Settings.Forms;

[FormScript(InferKey = true)]
[BasedOnRow(typeof(CompanySettingsRow), CheckNames = true)]
public class CompanySettingsForm
{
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
