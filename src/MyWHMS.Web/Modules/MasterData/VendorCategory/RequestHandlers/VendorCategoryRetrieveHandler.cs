using MyRow = MyWHMS.MasterData.VendorCategoryRow;

namespace MyWHMS.MasterData;

public interface IVendorCategoryRetrieveHandler : IRetrieveHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>> { }

public class VendorCategoryRetrieveHandler(IRequestContext context) :
    RetrieveRequestHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>>(context),
    IVendorCategoryRetrieveHandler
{
}
