namespace MyWHMS.MasterData.Forms;

[FormScript(InferKey = true)]
[BasedOnRow(typeof(ProductGroupRow), CheckNames = true)]
public class ProductGroupForm
{
    public string? Name { get; set; }
    public string? Description { get; set; }
}
