using MyRow = MyWHMS.MasterData.WarehouseRow;

namespace MyWHMS.MasterData;

public interface IWarehouseListHandler : IListHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>> { }

public class WarehouseListHandler(IRequestContext context) :
    ListRequestHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>>(context),
    IWarehouseListHandler
{
}
