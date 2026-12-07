using MyRow = MyWHMS.MasterData.ProductGroupRow;

namespace MyWHMS.MasterData;

public interface IProductGroupDeleteHandler : IDeleteHandlerAsync<MyRow, DeleteRequest, DeleteResponse> { }

public class ProductGroupDeleteHandler(IRequestContext context) :
    DeleteRequestHandlerAsync<MyRow, DeleteRequest, DeleteResponse>(context),
    IProductGroupDeleteHandler
{
}
