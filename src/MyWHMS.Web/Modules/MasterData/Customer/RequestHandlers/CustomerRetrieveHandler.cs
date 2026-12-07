using MyRow = MyWHMS.MasterData.CustomerRow;

namespace MyWHMS.MasterData;

public interface ICustomerRetrieveHandler : IRetrieveHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>> { }

public class CustomerRetrieveHandler(IRequestContext context) :
    RetrieveRequestHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>>(context),
    ICustomerRetrieveHandler
{
}
