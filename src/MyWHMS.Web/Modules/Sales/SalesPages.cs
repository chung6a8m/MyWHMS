using Serenity.Navigation;
using Pages = MyWHMS.Sales.Pages;

[assembly: NavigationMenu(2200, "Sales", "fa-truck")]
[assembly: NavigationLink(2201, "Sales/Sales Orders", typeof(Pages.SalesOrderPage), icon: null)]
[assembly: NavigationLink(2202, "Sales/Deliveries", typeof(Pages.SalesDeliveryPage), icon: null)]

namespace MyWHMS.Sales.Pages;

[PageAuthorize(typeof(SalesOrderRow))]
public sealed class SalesOrderPage : Controller
{
    [Route("Sales/SalesOrder")]
    public ActionResult Index() => this.GridPage<SalesOrderRow>("@/Sales/SalesOrderPage");
}

[PageAuthorize(typeof(SalesDeliveryRow))]
public sealed class SalesDeliveryPage : Controller
{
    [Route("Sales/SalesDelivery")]
    public ActionResult Index() => this.GridPage<SalesDeliveryRow>("@/Sales/SalesDeliveryPage");
}
