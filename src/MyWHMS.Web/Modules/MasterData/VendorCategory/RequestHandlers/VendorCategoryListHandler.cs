using MyRow = MyWHMS.MasterData.VendorCategoryRow;

namespace MyWHMS.MasterData;

public interface IVendorCategoryListHandler : IListHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>> { }

public class VendorCategoryListHandler(IRequestContext context) :
    ListRequestHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>>(context),
    IVendorCategoryListHandler
{
}
