using MyRow = MyWHMS.MasterData.VendorGroupRow;

namespace MyWHMS.MasterData;

public interface IVendorGroupListHandler : IListHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>> { }

public class VendorGroupListHandler(IRequestContext context) :
    ListRequestHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>>(context),
    IVendorGroupListHandler
{
}
