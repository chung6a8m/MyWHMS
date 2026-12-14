using MyRow = MyWHMS.MasterData.VendorGroupRow;

namespace MyWHMS.MasterData;

public interface IVendorGroupListHandler : IListHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>> { }

public class VendorGroupListHandler(IRequestContext context) :
    CatalogNameListHandler<MyRow>(context),
    IVendorGroupListHandler
{
}
