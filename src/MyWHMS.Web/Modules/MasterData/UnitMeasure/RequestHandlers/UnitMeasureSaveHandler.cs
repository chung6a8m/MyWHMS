using MyRow = MyWHMS.MasterData.UnitMeasureRow;

namespace MyWHMS.MasterData;

public interface IUnitMeasureSaveHandler : ISaveHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse> { }

public class UnitMeasureSaveHandler(IRequestContext context) :
    SaveRequestHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse>(context),
    IUnitMeasureSaveHandler
{
}
