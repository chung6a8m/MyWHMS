using MyRow = MyWHMS.MasterData.VendorRow;

namespace MyWHMS.MasterData;

public interface IVendorListHandler : IListHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>> { }

public class VendorListHandler(IRequestContext context) :
    ListRequestHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>>(context),
    IVendorListHandler
{
}
