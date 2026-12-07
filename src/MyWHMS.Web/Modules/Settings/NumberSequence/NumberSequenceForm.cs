namespace MyWHMS.Settings.Forms;

[FormScript(InferKey = true)]
[BasedOnRow(typeof(NumberSequenceRow), CheckNames = true)]
public class NumberSequenceForm
{
    public string? SequenceKey { get; set; }
    public string? Prefix { get; set; }
    public int? LastValue { get; set; }
}
