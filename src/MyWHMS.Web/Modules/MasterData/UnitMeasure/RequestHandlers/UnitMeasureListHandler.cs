using MyRow = MyWHMS.MasterData.UnitMeasureRow;

namespace MyWHMS.MasterData;

public interface IUnitMeasureListHandler : IListHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>> { }

public class UnitMeasureListHandler(IRequestContext context) :
    ListRequestHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>>(context),
    IUnitMeasureListHandler
{
}
