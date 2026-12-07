using MyRow = MyWHMS.MasterData.VendorGroupRow;

namespace MyWHMS.MasterData;

public interface IVendorGroupSaveHandler : ISaveHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse> { }

public class VendorGroupSaveHandler(IRequestContext context) :
    SaveRequestHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse>(context),
    IVendorGroupSaveHandler
{
}
