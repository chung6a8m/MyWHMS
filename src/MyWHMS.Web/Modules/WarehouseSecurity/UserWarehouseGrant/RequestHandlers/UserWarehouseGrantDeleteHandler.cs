using MyRow = MyWHMS.WarehouseSecurity.UserWarehouseGrantRow;

namespace MyWHMS.WarehouseSecurity;

public interface IUserWarehouseGrantDeleteHandler : IDeleteHandlerAsync<MyRow, DeleteRequest, DeleteResponse> { }

public class UserWarehouseGrantDeleteHandler(IRequestContext context) :
    DeleteRequestHandlerAsync<MyRow, DeleteRequest, DeleteResponse>(context),
    IUserWarehouseGrantDeleteHandler
{
}