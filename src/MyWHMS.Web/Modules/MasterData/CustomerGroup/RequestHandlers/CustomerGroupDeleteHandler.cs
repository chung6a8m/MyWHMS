using MyRow = MyWHMS.MasterData.CustomerGroupRow;

namespace MyWHMS.MasterData;

public interface ICustomerGroupDeleteHandler : IDeleteHandlerAsync<MyRow, DeleteRequest, DeleteResponse> { }

public class CustomerGroupDeleteHandler(IRequestContext context) :
    DeleteRequestHandlerAsync<MyRow, DeleteRequest, DeleteResponse>(context),
    ICustomerGroupDeleteHandler
{
}
