namespace MyWHMS.MasterData.Pages;

[PageAuthorize(typeof(UnitMeasureRow))]
public class UnitMeasurePage : Controller
{
    [Route("MasterData/UnitMeasure")]
    public ActionResult Index()
    {
        return this.GridPage<UnitMeasureRow>("@/MasterData/UnitMeasure/UnitMeasurePage");
    }
}
