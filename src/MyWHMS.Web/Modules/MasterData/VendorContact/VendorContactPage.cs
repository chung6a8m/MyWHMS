namespace MyWHMS.MasterData.Pages;

[PageAuthorize(typeof(VendorContactRow))]
public class VendorContactPage : Controller
{
    [Route("MasterData/VendorContact")]
    public ActionResult Index()
    {
        return this.GridPage<VendorContactRow>("@/MasterData/VendorContact/VendorContactPage");
    }
}
