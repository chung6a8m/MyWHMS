namespace MyWHMS.MasterData.Forms;

[FormScript(InferKey = true)]
[BasedOnRow(typeof(UnitMeasureRow), CheckNames = true)]
public class UnitMeasureForm
{
    public string? Name { get; set; }
    public string? Description { get; set; }
}
