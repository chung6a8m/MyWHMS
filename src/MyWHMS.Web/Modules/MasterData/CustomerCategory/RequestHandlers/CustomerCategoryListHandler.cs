using MyRow = MyWHMS.MasterData.CustomerCategoryRow;

namespace MyWHMS.MasterData;

public interface ICustomerCategoryListHandler : IListHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>> { }

public class CustomerCategoryListHandler(IRequestContext context) :
    ListRequestHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>>(context),
    ICustomerCategoryListHandler
{
}
