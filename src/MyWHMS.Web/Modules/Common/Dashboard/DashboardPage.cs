
namespace MyWHMS.Common.Pages;

[Route("Dashboard/[action]")]
public class DashboardPage : Controller
{
    [PageAuthorize, HttpGet, Route("~/")]
    public ActionResult Index() => View(MVC.Views.Common.Dashboard.DashboardIndex);
}
