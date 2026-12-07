namespace MyWHMS.MasterData.Pages;

[PageAuthorize(typeof(CustomerContactRow))]
public class CustomerContactPage : Controller
{
    [Route("MasterData/CustomerContact")]
    public ActionResult Index()
    {
        return this.GridPage<CustomerContactRow>("@/MasterData/CustomerContact/CustomerContactPage");
    }
}
