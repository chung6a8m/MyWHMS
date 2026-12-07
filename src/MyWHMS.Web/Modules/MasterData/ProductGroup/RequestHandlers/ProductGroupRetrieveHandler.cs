using MyRow = MyWHMS.MasterData.ProductGroupRow;

namespace MyWHMS.MasterData;

public interface IProductGroupRetrieveHandler : IRetrieveHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>> { }

public class ProductGroupRetrieveHandler(IRequestContext context) :
    RetrieveRequestHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>>(context),
    IProductGroupRetrieveHandler
{
}
