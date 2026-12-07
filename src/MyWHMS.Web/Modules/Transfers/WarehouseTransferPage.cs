using Serenity.Navigation;
using Page = MyWHMS.Transfers.Pages.WarehouseTransferPage;

[assembly: NavigationLink(2300, "Warehouse Transfers", typeof(Page), icon: "fa-exchange")]

namespace MyWHMS.Transfers.Pages;

[PageAuthorize(typeof(WarehouseTransferRow))]
public sealed class WarehouseTransferPage : Controller
{
    [Route("Transfers/WarehouseTransfer")]
    public ActionResult Index() => this.GridPage<WarehouseTransferRow>("@/Transfers/WarehouseTransferPage");
}
