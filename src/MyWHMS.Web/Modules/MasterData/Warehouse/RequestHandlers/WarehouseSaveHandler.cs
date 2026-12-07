using MyRow = MyWHMS.MasterData.WarehouseRow;

namespace MyWHMS.MasterData;

public interface IWarehouseSaveHandler : ISaveHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse> { }

public class WarehouseSaveHandler(IRequestContext context) :
    SaveRequestHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse>(context),
    IWarehouseSaveHandler
{
}
