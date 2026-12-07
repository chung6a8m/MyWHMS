using MyRow = MyWHMS.MasterData.CustomerContactRow;

namespace MyWHMS.MasterData;

public interface ICustomerContactListHandler : IListHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>> { }

public class CustomerContactListHandler(IRequestContext context) :
    ListRequestHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>>(context),
    ICustomerContactListHandler
{
}
