namespace MyWHMS.MasterData.Forms;

[FormScript(InferKey = true)]
[BasedOnRow(typeof(VendorGroupRow), CheckNames = true)]
public class VendorGroupForm
{
    public string? Name { get; set; }
    public string? Description { get; set; }
}
