using Serenity.Navigation;
using Page = MyWHMS.Adjustments.Pages.StockAdjustmentPage;

[assembly: NavigationLink(2310, "Stock Adjustments and Scrap", typeof(Page), icon: "fa-cubes")]

namespace MyWHMS.Adjustments.Pages;

[PageAuthorize(typeof(StockAdjustmentRow))]
public sealed class StockAdjustmentPage : Controller
{
    [Route("Adjustments/StockAdjustment")]
    public ActionResult Index() => this.GridPage<StockAdjustmentRow>("@/Adjustments/StockAdjustmentPage");
}
