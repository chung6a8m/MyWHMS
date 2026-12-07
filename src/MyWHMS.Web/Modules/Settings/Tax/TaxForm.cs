using MyWHMS.Common;

namespace MyWHMS.Settings.Forms;

[FormScript(InferKey = true)]
[BasedOnRow(typeof(TaxRow), CheckNames = true)]
public class TaxForm
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    [ExactDecimalEditor("0", "100", 6)]
    public string? PercentageText { get; set; }
}
