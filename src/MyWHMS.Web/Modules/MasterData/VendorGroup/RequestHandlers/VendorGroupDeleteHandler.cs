using MyRow = MyWHMS.MasterData.VendorGroupRow;

namespace MyWHMS.MasterData;

public interface IVendorGroupDeleteHandler : IDeleteHandlerAsync<MyRow, DeleteRequest, DeleteResponse> { }

public class VendorGroupDeleteHandler(IRequestContext context) :
    DeleteRequestHandlerAsync<MyRow, DeleteRequest, DeleteResponse>(context),
    IVendorGroupDeleteHandler
{
}
