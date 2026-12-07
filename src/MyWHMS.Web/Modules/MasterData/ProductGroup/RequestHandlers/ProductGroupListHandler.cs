using MyRow = MyWHMS.MasterData.ProductGroupRow;

namespace MyWHMS.MasterData;

public interface IProductGroupListHandler : IListHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>> { }

public class ProductGroupListHandler(IRequestContext context) :
    ListRequestHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>>(context),
    IProductGroupListHandler
{
}
