using MyRow = MyWHMS.MasterData.VendorCategoryRow;

namespace MyWHMS.MasterData;

public interface IVendorCategorySaveHandler : ISaveHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse> { }

public class VendorCategorySaveHandler(IRequestContext context) :
    SaveRequestHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse>(context),
    IVendorCategorySaveHandler
{
}
