using MyRow = MyWHMS.MasterData.CustomerGroupRow;

namespace MyWHMS.MasterData;

public interface ICustomerGroupListHandler : IListHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>> { }

public class CustomerGroupListHandler(IRequestContext context) :
    ListRequestHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>>(context),
    ICustomerGroupListHandler
{
}
