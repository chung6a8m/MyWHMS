using MyRow = MyWHMS.MasterData.VendorContactRow;

namespace MyWHMS.MasterData;

public interface IVendorContactListHandler : IListHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>> { }

public class VendorContactListHandler(IRequestContext context) :
    ListRequestHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>>(context),
    IVendorContactListHandler
{
}
