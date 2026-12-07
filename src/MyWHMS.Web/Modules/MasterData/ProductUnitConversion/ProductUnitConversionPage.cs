namespace MyWHMS.MasterData.Pages;

[PageAuthorize(typeof(ProductUnitConversionRow))]
public class ProductUnitConversionPage : Controller
{
    [Route("MasterData/ProductUnitConversion")]
    public ActionResult Index()
    {
        return this.GridPage<ProductUnitConversionRow>("@/MasterData/ProductUnitConversion/ProductUnitConversionPage");
    }
}
