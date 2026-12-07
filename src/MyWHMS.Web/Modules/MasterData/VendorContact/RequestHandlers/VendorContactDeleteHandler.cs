using MyRow = MyWHMS.MasterData.VendorContactRow;

namespace MyWHMS.MasterData;

public interface IVendorContactDeleteHandler : IDeleteHandlerAsync<MyRow, DeleteRequest, DeleteResponse> { }

public class VendorContactDeleteHandler(IRequestContext context) :
    DeleteRequestHandlerAsync<MyRow, DeleteRequest, DeleteResponse>(context),
    IVendorContactDeleteHandler
{
}
