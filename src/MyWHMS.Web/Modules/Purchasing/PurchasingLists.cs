using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Purchasing;

public class PurchaseOrderListHandler(IRequestContext context, WarehouseScope scope) :
    ListRequestHandlerAsync<PurchaseOrderRow, ListRequest, ListResponse<PurchaseOrderRow>>(context)
{
    protected override Task PrepareQueryAsync(SqlQuery query, CancellationToken cancellationToken = default)
    {
        query.Where(scope.Filter(PurchaseOrderRow.Fields.WarehouseId));
        return base.PrepareQueryAsync(query, cancellationToken);
    }
}

public class PurchaseReceiptListHandler(IRequestContext context, WarehouseScope scope) :
    ListRequestHandlerAsync<PurchaseReceiptRow, ListRequest, ListResponse<PurchaseReceiptRow>>(context)
{
    protected override Task PrepareQueryAsync(SqlQuery query, CancellationToken cancellationToken = default)
    {
        // Filter references a joined field. Register that join even if a caller omits all warehouse columns.
        query.EnsureJoin(PurchaseReceiptRow.Fields.Joins["po"]);
        query.Where(scope.Filter(PurchaseReceiptRow.Fields.WarehouseId));
        return base.PrepareQueryAsync(query, cancellationToken);
    }
}
