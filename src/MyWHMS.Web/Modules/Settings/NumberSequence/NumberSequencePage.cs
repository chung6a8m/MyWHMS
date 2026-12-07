namespace MyWHMS.Settings.Pages;

[PageAuthorize(typeof(NumberSequenceRow))]
public class NumberSequencePage : Controller
{
    [Route("Settings/NumberSequence")]
    public ActionResult Index()
    {
        return this.GridPage<NumberSequenceRow>("@/Settings/NumberSequence/NumberSequencePage");
    }
}
