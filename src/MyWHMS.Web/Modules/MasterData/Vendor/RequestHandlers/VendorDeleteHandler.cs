using MyRow = MyWHMS.MasterData.VendorRow;

namespace MyWHMS.MasterData;

public interface IVendorDeleteHandler : IDeleteHandlerAsync<MyRow, DeleteRequest, DeleteResponse> { }

public class VendorDeleteHandler(IRequestContext context) :
    DeleteRequestHandlerAsync<MyRow, DeleteRequest, DeleteResponse>(context),
    IVendorDeleteHandler
{
}
