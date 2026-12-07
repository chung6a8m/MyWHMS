namespace MyWHMS.MasterData.Forms;

[FormScript(InferKey = true)]
[BasedOnRow(typeof(VendorContactRow), CheckNames = true)]
public class VendorContactForm
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    public string? JobTitle { get; set; }
    public string? PhoneNumber { get; set; }
    public string? EmailAddress { get; set; }
    public int? VendorId { get; set; }
}
