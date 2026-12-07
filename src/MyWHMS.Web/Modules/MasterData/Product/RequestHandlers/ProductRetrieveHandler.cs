using MyRow = MyWHMS.MasterData.ProductRow;

namespace MyWHMS.MasterData;

public interface IProductRetrieveHandler : IRetrieveHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>> { }

public class ProductRetrieveHandler(IRequestContext context) :
    RetrieveRequestHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>>(context),
    IProductRetrieveHandler
{
}
