namespace MyWHMS.MasterData.Pages;

[PageAuthorize(typeof(VendorRow))]
public class VendorPage : Controller
{
    [Route("MasterData/Vendor")]
    public ActionResult Index()
    {
        return this.GridPage<VendorRow>("@/MasterData/Vendor/VendorPage");
    }
}
