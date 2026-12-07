using MyWHMS.WarehouseSecurity;
using MyRow = MyWHMS.MasterData.WarehouseRow;

namespace MyWHMS.MasterData;

public interface IWarehouseSaveHandler : ISaveHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse> { }

public class WarehouseSaveHandler(IRequestContext context, WarehouseScope scope) :
    SaveRequestHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse>(context),
    IWarehouseSaveHandler
{
    protected override async Task<SqlQuery> PrepareQueryAsync(CancellationToken cancellationToken = default)
    {
        var query = await base.PrepareQueryAsync(cancellationToken);
        return query.Where(scope.Filter(MyRow.Fields.Id));
    }

    protected override Task ValidateRequestAsync(CancellationToken cancellationToken = default)
    {
        if (IsCreate)
            scope.RequireAllForWrite(UnitOfWork, WarehousePermissionKeys.Create);
        else
            scope.RequireForWarehouseChange(UnitOfWork, WarehousePermissionKeys.Update, Old.Id!.Value);

        return base.ValidateRequestAsync(cancellationToken);
    }
}
