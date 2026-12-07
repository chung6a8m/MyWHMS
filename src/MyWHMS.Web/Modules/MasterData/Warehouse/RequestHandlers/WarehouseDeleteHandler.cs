using MyWHMS.WarehouseSecurity;
using MyRow = MyWHMS.MasterData.WarehouseRow;

namespace MyWHMS.MasterData;

public interface IWarehouseDeleteHandler : IDeleteHandlerAsync<MyRow, DeleteRequest, DeleteResponse> { }

public class WarehouseDeleteHandler(IRequestContext context, WarehouseScope scope) :
    DeleteRequestHandlerAsync<MyRow, DeleteRequest, DeleteResponse>(context),
    IWarehouseDeleteHandler
{
    protected override Task PrepareQueryAsync(SqlQuery query, CancellationToken cancellationToken = default)
    {
        query.Where(scope.Filter(MyRow.Fields.Id));
        return base.PrepareQueryAsync(query, cancellationToken);
    }

    protected override Task OnBeforeDeleteAsync(CancellationToken cancellationToken = default)
    {
        scope.RequireForWarehouseChange(UnitOfWork, WarehousePermissionKeys.Delete, Row.Id!.Value);
        return base.OnBeforeDeleteAsync(cancellationToken);
    }
}
