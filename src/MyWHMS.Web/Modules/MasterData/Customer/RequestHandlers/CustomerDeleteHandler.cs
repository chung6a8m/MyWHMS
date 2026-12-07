using MyRow = MyWHMS.MasterData.CustomerRow;

namespace MyWHMS.MasterData;

public interface ICustomerDeleteHandler : IDeleteHandlerAsync<MyRow, DeleteRequest, DeleteResponse> { }

public class CustomerDeleteHandler(IRequestContext context) :
    DeleteRequestHandlerAsync<MyRow, DeleteRequest, DeleteResponse>(context),
    ICustomerDeleteHandler
{
}
