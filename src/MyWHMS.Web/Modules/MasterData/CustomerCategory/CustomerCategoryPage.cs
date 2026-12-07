namespace MyWHMS.MasterData.Pages;

[PageAuthorize(typeof(CustomerCategoryRow))]
public class CustomerCategoryPage : Controller
{
    [Route("MasterData/CustomerCategory")]
    public ActionResult Index()
    {
        return this.GridPage<CustomerCategoryRow>("@/MasterData/CustomerCategory/CustomerCategoryPage");
    }
}
