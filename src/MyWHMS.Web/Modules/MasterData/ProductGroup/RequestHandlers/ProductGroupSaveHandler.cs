using MyRow = MyWHMS.MasterData.ProductGroupRow;

namespace MyWHMS.MasterData;

public interface IProductGroupSaveHandler : ISaveHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse> { }

public class ProductGroupSaveHandler(IRequestContext context) :
    SaveRequestHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse>(context),
    IProductGroupSaveHandler
{
}
