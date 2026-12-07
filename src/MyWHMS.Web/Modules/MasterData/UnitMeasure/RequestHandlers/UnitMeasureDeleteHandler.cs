using MyRow = MyWHMS.MasterData.UnitMeasureRow;

namespace MyWHMS.MasterData;

public interface IUnitMeasureDeleteHandler : IDeleteHandlerAsync<MyRow, DeleteRequest, DeleteResponse> { }

public class UnitMeasureDeleteHandler(IRequestContext context) :
    DeleteRequestHandlerAsync<MyRow, DeleteRequest, DeleteResponse>(context),
    IUnitMeasureDeleteHandler
{
}
