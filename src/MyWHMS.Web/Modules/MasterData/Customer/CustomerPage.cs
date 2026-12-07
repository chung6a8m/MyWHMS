namespace MyWHMS.MasterData.Pages;

[PageAuthorize(typeof(CustomerRow))]
public class CustomerPage : Controller
{
    [Route("MasterData/Customer")]
    public ActionResult Index()
    {
        return this.GridPage<CustomerRow>("@/MasterData/Customer/CustomerPage");
    }
}
