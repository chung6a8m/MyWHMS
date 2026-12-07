using MyRow = MyWHMS.MasterData.CustomerGroupRow;

namespace MyWHMS.MasterData;

public interface ICustomerGroupRetrieveHandler : IRetrieveHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>> { }

public class CustomerGroupRetrieveHandler(IRequestContext context) :
    RetrieveRequestHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>>(context),
    ICustomerGroupRetrieveHandler
{
}
