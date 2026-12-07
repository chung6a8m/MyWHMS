using MyRow = MyWHMS.MasterData.CustomerContactRow;

namespace MyWHMS.MasterData;

public interface ICustomerContactRetrieveHandler : IRetrieveHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>> { }

public class CustomerContactRetrieveHandler(IRequestContext context) :
    RetrieveRequestHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>>(context),
    ICustomerContactRetrieveHandler
{
}
