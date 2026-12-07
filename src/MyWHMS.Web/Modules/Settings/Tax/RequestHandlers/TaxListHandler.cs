using MyRow = MyWHMS.Settings.TaxRow;

namespace MyWHMS.Settings;

public interface ITaxListHandler : IListHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>> { }

public class TaxListHandler(IRequestContext context) :
    ListRequestHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>>(context),
    ITaxListHandler
{
}
