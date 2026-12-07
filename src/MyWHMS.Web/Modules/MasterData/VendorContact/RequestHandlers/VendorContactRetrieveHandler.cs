using MyRow = MyWHMS.MasterData.VendorContactRow;

namespace MyWHMS.MasterData;

public interface IVendorContactRetrieveHandler : IRetrieveHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>> { }

public class VendorContactRetrieveHandler(IRequestContext context) :
    RetrieveRequestHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>>(context),
    IVendorContactRetrieveHandler
{
}
