namespace MyWHMS.MasterData.Forms;

[FormScript(InferKey = true)]
[BasedOnRow(typeof(CustomerCategoryRow), CheckNames = true)]
public class CustomerCategoryForm
{
    public string? Name { get; set; }
    public string? Description { get; set; }
}
