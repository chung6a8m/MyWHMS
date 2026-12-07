namespace MyWHMS.MasterData.Pages;

[PageAuthorize(typeof(CustomerGroupRow))]
public class CustomerGroupPage : Controller
{
    [Route("MasterData/CustomerGroup")]
    public ActionResult Index()
    {
        return this.GridPage<CustomerGroupRow>("@/MasterData/CustomerGroup/CustomerGroupPage");
    }
}
