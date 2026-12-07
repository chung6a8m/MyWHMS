namespace MyWHMS.MasterData.Forms;

[FormScript(InferKey = true)]
[BasedOnRow(typeof(WarehouseRow), CheckNames = true)]
public class WarehouseForm
{
    public string? Name { get; set; }
    public string? Description { get; set; }
}
