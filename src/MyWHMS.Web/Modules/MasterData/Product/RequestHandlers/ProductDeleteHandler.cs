using MyRow = MyWHMS.MasterData.ProductRow;

namespace MyWHMS.MasterData;

public interface IProductDeleteHandler : IDeleteHandlerAsync<MyRow, DeleteRequest, DeleteResponse> { }

public class ProductDeleteHandler(IRequestContext context) :
    DeleteRequestHandlerAsync<MyRow, DeleteRequest, DeleteResponse>(context),
    IProductDeleteHandler
{
}
