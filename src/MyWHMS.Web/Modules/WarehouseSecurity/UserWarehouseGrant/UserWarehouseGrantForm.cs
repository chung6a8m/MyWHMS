namespace MyWHMS.WarehouseSecurity.Forms;

[FormScript(InferKey = true)]
[BasedOnRow(typeof(UserWarehouseGrantRow), CheckNames = true)]
public class UserWarehouseGrantForm
{
    public int? UserId { get; set; }
    public bool? AllWarehouses { get; set; }
    public int? WarehouseId { get; set; }
}
