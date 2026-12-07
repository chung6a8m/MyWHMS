using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Sales;

public class SalesOrderListHandler(IRequestContext context, WarehouseScope scope) :
    ListRequestHandlerAsync<SalesOrderRow, ListRequest, ListResponse<SalesOrderRow>>(context)
{
    protected override Task PrepareQueryAsync(SqlQuery query, CancellationToken cancellationToken = default)
    {
        query.Where(scope.Filter(SalesOrderRow.Fields.WarehouseId));
        return base.PrepareQueryAsync(query, cancellationToken);
    }
}

public class SalesDeliveryListHandler(IRequestContext context, WarehouseScope scope) :
    ListRequestHandlerAsync<SalesDeliveryRow, ListRequest, ListResponse<SalesDeliveryRow>>(context)
{
    protected override Task PrepareQueryAsync(SqlQuery query, CancellationToken cancellationToken = default)
    {
        // Filter references a joined field. Register that join even if a caller omits all warehouse columns.
        query.EnsureJoin(SalesDeliveryRow.Fields.Joins["so"]);
        query.Where(scope.Filter(SalesDeliveryRow.Fields.WarehouseId));
        return base.PrepareQueryAsync(query, cancellationToken);
    }
}
