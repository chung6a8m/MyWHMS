using MyRow = MyWHMS.MasterData.CustomerGroupRow;

namespace MyWHMS.MasterData;

public interface ICustomerGroupListHandler : IListHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>> { }

public class CustomerGroupListHandler(IRequestContext context) :
    CatalogNameListHandler<MyRow>(context),
    ICustomerGroupListHandler
{
}
