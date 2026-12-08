using Serenity.Navigation;
using Page = MyWHMS.Membership.Pages.PersonalProfilePage;

[assembly: NavigationLink(2490, "My Profile", typeof(Page), icon: "fa-user")]

namespace MyWHMS.Membership.Pages;

[PageAuthorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PersonalProfilePage : Controller
{
    [HttpGet, Route("Account/Profile")]
    public ActionResult Index() => View(MVC.Views.Membership.PersonalProfile.PersonalProfilePage);
}
