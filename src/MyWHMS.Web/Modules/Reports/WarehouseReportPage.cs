using MyWHMS.WarehouseSecurity;
using Serenity.Navigation;
using Page = MyWHMS.Reports.Pages.WarehouseReportPage;

[assembly: NavigationLink(2400, "Warehouse Reports", typeof(Page), icon: "fa-table")]

namespace MyWHMS.Reports.Pages;

[PageAuthorize(WarehousePermissionKeys.View)]
public sealed class WarehouseReportPage : Controller
{
    [HttpGet, Route("Reports/Warehouse")]
    public ActionResult Index() => View(MVC.Views.Reports.WarehouseReportPage);
}
