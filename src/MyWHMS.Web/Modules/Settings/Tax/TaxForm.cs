namespace MyWHMS.Settings.Forms;

[FormScript(InferKey = true)]
[BasedOnRow(typeof(TaxRow), CheckNames = true)]
public class TaxForm
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    public string? PercentageText { get; set; }
}
