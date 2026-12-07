using MyRow = MyWHMS.MasterData.VendorCategoryRow;

namespace MyWHMS.MasterData;

public interface IVendorCategoryDeleteHandler : IDeleteHandlerAsync<MyRow, DeleteRequest, DeleteResponse> { }

public class VendorCategoryDeleteHandler(IRequestContext context) :
    DeleteRequestHandlerAsync<MyRow, DeleteRequest, DeleteResponse>(context),
    IVendorCategoryDeleteHandler
{
}
