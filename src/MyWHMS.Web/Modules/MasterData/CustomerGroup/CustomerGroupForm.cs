namespace MyWHMS.MasterData.Forms;

[FormScript(InferKey = true)]
[BasedOnRow(typeof(CustomerGroupRow), CheckNames = true)]
public class CustomerGroupForm
{
    public string? Name { get; set; }
    public string? Description { get; set; }
}
