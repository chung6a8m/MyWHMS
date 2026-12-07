using Serenity.Navigation;
using Pages = MyWHMS.Purchasing.Pages;

[assembly: NavigationMenu(2100, "Purchasing", "fa-shopping-cart")]
[assembly: NavigationLink(2101, "Purchasing/Purchase Orders", typeof(Pages.PurchaseOrderPage), icon: null)]
[assembly: NavigationLink(2102, "Purchasing/Goods Receipts", typeof(Pages.PurchaseReceiptPage), icon: null)]

namespace MyWHMS.Purchasing.Pages;

[PageAuthorize(typeof(PurchaseOrderRow))]
public sealed class PurchaseOrderPage : Controller
{
    [Route("Purchasing/PurchaseOrder")]
    public ActionResult Index() => this.GridPage<PurchaseOrderRow>("@/Purchasing/PurchaseOrderPage");
}

[PageAuthorize(typeof(PurchaseReceiptRow))]
public sealed class PurchaseReceiptPage : Controller
{
    [Route("Purchasing/PurchaseReceipt")]
    public ActionResult Index() => this.GridPage<PurchaseReceiptRow>("@/Purchasing/PurchaseReceiptPage");
}
