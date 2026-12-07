namespace MyWHMS.MasterData.Pages;

[PageAuthorize(typeof(WarehouseRow))]
public class WarehousePage : Controller
{
    [Route("MasterData/Warehouse")]
    public ActionResult Index()
    {
        return this.GridPage<WarehouseRow>("@/MasterData/Warehouse/WarehousePage");
    }
}
