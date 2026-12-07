using MyRow = MyWHMS.WarehouseSecurity.UserWarehouseGrantRow;

namespace MyWHMS.WarehouseSecurity;

public interface IUserWarehouseGrantListHandler : IListHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>> { }

public class UserWarehouseGrantListHandler(IRequestContext context) :
    ListRequestHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>>(context),
    IUserWarehouseGrantListHandler
{
}