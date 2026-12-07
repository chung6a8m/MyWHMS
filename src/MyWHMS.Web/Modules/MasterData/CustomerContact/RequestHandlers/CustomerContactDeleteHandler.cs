using MyRow = MyWHMS.MasterData.CustomerContactRow;

namespace MyWHMS.MasterData;

public interface ICustomerContactDeleteHandler : IDeleteHandlerAsync<MyRow, DeleteRequest, DeleteResponse> { }

public class CustomerContactDeleteHandler(IRequestContext context) :
    DeleteRequestHandlerAsync<MyRow, DeleteRequest, DeleteResponse>(context),
    ICustomerContactDeleteHandler
{
}
