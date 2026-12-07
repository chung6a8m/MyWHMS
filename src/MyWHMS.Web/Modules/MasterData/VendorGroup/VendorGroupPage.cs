namespace MyWHMS.MasterData.Pages;

[PageAuthorize(typeof(VendorGroupRow))]
public class VendorGroupPage : Controller
{
    [Route("MasterData/VendorGroup")]
    public ActionResult Index()
    {
        return this.GridPage<VendorGroupRow>("@/MasterData/VendorGroup/VendorGroupPage");
    }
}
