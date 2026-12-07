using MyRow = MyWHMS.WarehouseSecurity.UserWarehouseGrantRow;

namespace MyWHMS.WarehouseSecurity;

public interface IUserWarehouseGrantRetrieveHandler : IRetrieveHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>> { }

public class UserWarehouseGrantRetrieveHandler(IRequestContext context) :
    RetrieveRequestHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>>(context),
    IUserWarehouseGrantRetrieveHandler
{
}