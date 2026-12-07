namespace MyWHMS.Settings.Pages;

[PageAuthorize(typeof(TaxRow))]
public class TaxPage : Controller
{
    [Route("Settings/Tax")]
    public ActionResult Index()
    {
        return this.GridPage<TaxRow>("@/Settings/Tax/TaxPage");
    }
}
