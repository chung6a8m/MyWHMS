using Serenity.Navigation;
using Page = MyWHMS.StockCounts.Pages.StockCountPage;

[assembly: NavigationLink(2320, "Stock Counts", typeof(Page), icon: "fa-clipboard-list")]

namespace MyWHMS.StockCounts.Pages;

[PageAuthorize(typeof(StockCountRow))]
public sealed class StockCountPage : Controller
{
    [Route("StockCounts/StockCount")]
    public ActionResult Index() => this.GridPage<StockCountRow>("@/StockCounts/StockCountPage");
}
