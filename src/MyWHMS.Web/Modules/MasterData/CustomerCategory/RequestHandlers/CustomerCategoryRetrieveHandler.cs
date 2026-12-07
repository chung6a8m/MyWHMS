using MyRow = MyWHMS.MasterData.CustomerCategoryRow;

namespace MyWHMS.MasterData;

public interface ICustomerCategoryRetrieveHandler : IRetrieveHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>> { }

public class CustomerCategoryRetrieveHandler(IRequestContext context) :
    RetrieveRequestHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>>(context),
    ICustomerCategoryRetrieveHandler
{
}
