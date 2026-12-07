using MyWHMS.WarehouseSecurity;
using MyRow = MyWHMS.MasterData.WarehouseRow;

namespace MyWHMS.MasterData;

public interface IWarehouseRetrieveHandler : IRetrieveHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>> { }

public class WarehouseRetrieveHandler(IRequestContext context, WarehouseScope scope) :
    RetrieveRequestHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>>(context),
    IWarehouseRetrieveHandler
{
    protected override Task PrepareQueryAsync(SqlQuery query, CancellationToken cancellationToken = default)
    {
        query.Where(scope.Filter(MyRow.Fields.Id));
        return base.PrepareQueryAsync(query, cancellationToken);
    }
}
