namespace MyWHMS.MasterData.Forms;

[FormScript(InferKey = true)]
[BasedOnRow(typeof(CustomerContactRow), CheckNames = true)]
public class CustomerContactForm
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    public string? JobTitle { get; set; }
    public string? PhoneNumber { get; set; }
    public string? EmailAddress { get; set; }
    public int? CustomerId { get; set; }
}
