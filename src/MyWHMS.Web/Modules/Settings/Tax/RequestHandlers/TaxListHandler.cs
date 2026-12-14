using MyWHMS.MasterData;
using MyRow = MyWHMS.Settings.TaxRow;

namespace MyWHMS.Settings;

public interface ITaxListHandler : IListHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>> { }

public class TaxListHandler(IRequestContext context) :
    CatalogNameListHandler<MyRow>(context),
    ITaxListHandler
{
}
