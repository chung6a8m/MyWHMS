using MyRow = MyWHMS.MasterData.UnitMeasureRow;

namespace MyWHMS.MasterData;

public interface IUnitMeasureRetrieveHandler : IRetrieveHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>> { }

public class UnitMeasureRetrieveHandler(IRequestContext context) :
    RetrieveRequestHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>>(context),
    IUnitMeasureRetrieveHandler
{
}
