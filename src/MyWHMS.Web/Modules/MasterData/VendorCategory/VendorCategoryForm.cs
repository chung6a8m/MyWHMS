namespace MyWHMS.MasterData.Forms;

[FormScript(InferKey = true)]
[BasedOnRow(typeof(VendorCategoryRow), CheckNames = true)]
public class VendorCategoryForm
{
    public string? Name { get; set; }
    public string? Description { get; set; }
}
