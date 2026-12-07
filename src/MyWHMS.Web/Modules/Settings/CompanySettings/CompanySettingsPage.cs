namespace MyWHMS.Settings.Pages;

[PageAuthorize(typeof(CompanySettingsRow))]
public class CompanySettingsPage : Controller
{
    [Route("Settings/CompanySettings")]
    public ActionResult Index()
    {
        return this.GridPage<CompanySettingsRow>("@/Settings/CompanySettings/CompanySettingsPage");
    }
}
