namespace MyWHMS.WarehouseSecurity.Pages;

[PageAuthorize(typeof(UserWarehouseGrantRow))]
public class UserWarehouseGrantPage : Controller
{
    [Route("WarehouseSecurity/UserWarehouseGrant")]
    public ActionResult Index()
    {
        return this.GridPage<UserWarehouseGrantRow>("@/WarehouseSecurity/UserWarehouseGrant/UserWarehouseGrantPage");
    }
}