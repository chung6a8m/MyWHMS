using MyRow = MyWHMS.WarehouseSecurity.UserWarehouseGrantRow;

namespace MyWHMS.WarehouseSecurity;

public interface IUserWarehouseGrantSaveHandler : ISaveHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse> { }

public class UserWarehouseGrantSaveHandler(IRequestContext context) :
    SaveRequestHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse>(context),
    IUserWarehouseGrantSaveHandler
{
    protected override async Task SetInternalFieldsAsync(CancellationToken cancellationToken = default)
    {
        await base.SetInternalFieldsAsync(cancellationToken).ConfigureAwait(false);

        var fields = MyRow.Fields;
        var warehouseId = Row.IsAssigned(fields.WarehouseId) ? Row.WarehouseId : Old?.WarehouseId;
        var allWarehouses = (Row.IsAssigned(fields.AllWarehouses) ? Row.AllWarehouses : Old?.AllWarehouses) ?? false;

        if (allWarehouses == warehouseId.HasValue)
            throw new ValidationError("InvalidWarehouseGrantScope", nameof(Row.WarehouseId),
                UserWarehouseGrantTexts.InvalidScope.ToString(Localizer));
    }
}
