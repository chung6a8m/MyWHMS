using MyWHMS.WarehouseSecurity;
using MyRow = MyWHMS.MasterData.WarehouseRow;

namespace MyWHMS.MasterData;

public interface IWarehouseListHandler : IListHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>> { }

public class WarehouseListHandler(IRequestContext context, WarehouseScope scope) :
    ListRequestHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>>(context),
    IWarehouseListHandler
{
    protected override Task PrepareQueryAsync(SqlQuery query, CancellationToken cancellationToken = default)
    {
        query.Where(scope.Filter(MyRow.Fields.Id));
        return base.PrepareQueryAsync(query, cancellationToken);
    }
}
