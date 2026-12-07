using MyRow = MyWHMS.MasterData.VendorRow;

namespace MyWHMS.MasterData;

public interface IVendorRetrieveHandler : IRetrieveHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>> { }

public class VendorRetrieveHandler(IRequestContext context) :
    RetrieveRequestHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>>(context),
    IVendorRetrieveHandler
{
}
