using MyRow = MyWHMS.MasterData.CustomerCategoryRow;

namespace MyWHMS.MasterData;

public interface ICustomerCategoryDeleteHandler : IDeleteHandlerAsync<MyRow, DeleteRequest, DeleteResponse> { }

public class CustomerCategoryDeleteHandler(IRequestContext context) :
    DeleteRequestHandlerAsync<MyRow, DeleteRequest, DeleteResponse>(context),
    ICustomerCategoryDeleteHandler
{
}
