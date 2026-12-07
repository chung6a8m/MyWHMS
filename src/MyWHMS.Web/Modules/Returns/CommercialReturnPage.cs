using Serenity.Navigation;
using Page = MyWHMS.Returns.Pages.CommercialReturnPage;

[assembly: NavigationLink(2330, "Returns", typeof(Page), icon: "fa-undo")]

namespace MyWHMS.Returns.Pages;

[PageAuthorize(typeof(CommercialReturnRow))]
public sealed class CommercialReturnPage : Controller
{
    [Route("Returns/CommercialReturn")]
    public ActionResult Index() => this.GridPage<CommercialReturnRow>("@/Returns/CommercialReturnPage");
}
