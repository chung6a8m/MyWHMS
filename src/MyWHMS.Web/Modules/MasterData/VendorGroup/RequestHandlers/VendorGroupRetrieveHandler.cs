using MyRow = MyWHMS.MasterData.VendorGroupRow;

namespace MyWHMS.MasterData;

public interface IVendorGroupRetrieveHandler : IRetrieveHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>> { }

public class VendorGroupRetrieveHandler(IRequestContext context) :
    RetrieveRequestHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>>(context),
    IVendorGroupRetrieveHandler
{
}
