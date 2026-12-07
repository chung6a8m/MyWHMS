using MyWHMS.WarehouseSecurity;
using Serenity.Navigation;
using Page = MyWHMS.Attachments.Pages.WarehouseAttachmentPage;

[assembly: NavigationLink(2410, "Attachments", typeof(Page), icon: "fa-paperclip")]

namespace MyWHMS.Attachments.Pages;

[PageAuthorize(WarehousePermissionKeys.View)]
public sealed class WarehouseAttachmentPage : Controller
{
    [HttpGet, Route("Attachments/WarehouseAttachment")]
    public ActionResult Index() => View(MVC.Views.Attachments.WarehouseAttachmentPage);
}
