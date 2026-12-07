namespace MyWHMS.MasterData.Pages;

[PageAuthorize(typeof(ProductRow))]
public class ProductPage : Controller
{
    [Route("MasterData/Product")]
    public ActionResult Index()
    {
        return this.GridPage<ProductRow>("@/MasterData/Product/ProductPage");
    }
}
