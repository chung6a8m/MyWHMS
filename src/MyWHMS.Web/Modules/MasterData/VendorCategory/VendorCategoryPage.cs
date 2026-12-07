namespace MyWHMS.MasterData.Pages;

[PageAuthorize(typeof(VendorCategoryRow))]
public class VendorCategoryPage : Controller
{
    [Route("MasterData/VendorCategory")]
    public ActionResult Index()
    {
        return this.GridPage<VendorCategoryRow>("@/MasterData/VendorCategory/VendorCategoryPage");
    }
}
