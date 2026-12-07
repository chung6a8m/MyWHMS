namespace MyWHMS.MasterData.Pages;

[PageAuthorize(typeof(ProductGroupRow))]
public class ProductGroupPage : Controller
{
    [Route("MasterData/ProductGroup")]
    public ActionResult Index()
    {
        return this.GridPage<ProductGroupRow>("@/MasterData/ProductGroup/ProductGroupPage");
    }
}
