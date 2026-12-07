using MyRow = MyWHMS.MasterData.CustomerRow;

namespace MyWHMS.MasterData;

public interface ICustomerListHandler : IListHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>> { }

public class CustomerListHandler(IRequestContext context) :
    ListRequestHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>>(context),
    ICustomerListHandler
{
}
