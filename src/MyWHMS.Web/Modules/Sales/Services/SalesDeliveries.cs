using System.Data;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.MasterData;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Sales;

public sealed partial class SalesOrders
{
    public InventoryDocumentResult SaveDelivery(IUnitOfWork uow, long? id, long? revision, SalesDeliveryDraft draft)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var permission = id.HasValue ? WarehousePermissionKeys.Update : WarehousePermissionKeys.Create;
        context.Permissions.ValidatePermission(permission, context.Localizer);
        var lines = ValidateDeliveryDraft(draft);
        StoredOrder order;
        if (id is long existingId)
        {
            var existing = LockDelivery(uow, connection, existingId, permission);
            order = existing.Order;
            if (order.Id != draft.SalesOrderId)
                throw InvalidDelivery();
            if (revision != existing.Delivery.Revision || revision == long.MaxValue)
                throw Error(nameof(InventoryDocumentTexts.InventoryDocumentRevisionConflict), InventoryDocumentTexts.InventoryDocumentRevisionConflict);
        }
        else
        {
            if (revision.HasValue)
                throw InvalidDelivery();
            order = LockAndAuthorizeOrder(uow, connection, draft.SalesOrderId, permission);
        }
        RequireOpen(order);
        var reservationOrderId = order.ReservationOrderId ?? throw InvalidDelivery();

        var orderProducts = connection.Query<OrderProduct>("""
            SELECT LineId, ProductId FROM dbo.SalesOrderLine WHERE SalesOrderId = @Id;
            """, new { order.Id }).ToDictionary(line => line.LineId, line => line.ProductId);
        foreach (var unitId in lines.Select(line => line.UnitMeasureId).Distinct())
        {
            if (!connection.Query<int>("SELECT 1 FROM dbo.UnitMeasure WHERE Id = @unitId;", new { unitId }).Any())
                throw InvalidDelivery();
        }

        var inventoryLines = new List<InventoryDocumentLine>(lines.Length);
        foreach (var line in lines)
        {
            if (!orderProducts.TryGetValue(line.SalesOrderLineId, out var productId))
                throw InvalidDelivery();
            inventoryLines.Add(new(line.LineId, order.WarehouseId, productId, line.UnitMeasureId, line.Quantity,
                Reservation: new ReservationUse(reservationOrderId, line.SalesOrderLineId)));
        }
        var inventoryDraft = new InventoryDocumentDraft("Delivery", draft.DocumentDate, inventoryLines);

        if (id is long deliveryId)
            return documents.Update(uow, deliveryId, revision.GetValueOrDefault(), inventoryDraft);

        InventoryDocumentResult saved = null!;
        InventoryWrites.Atomic(connection, "SalesDeliverySave", () =>
        {
            var number = DocumentNumberAllocator.Next(uow, "SalesDelivery", context.Localizer);
            saved = documents.Create(uow, inventoryDraft);
            connection.Execute("""
                INSERT dbo.SalesDelivery (DocumentId, SalesOrderId, Number) VALUES (@DocumentId, @SalesOrderId, @number);
                """, new { DocumentId = saved.Id, SalesOrderId = order.Id, number });
        });
        return saved;
    }

    public InventoryDocumentResult ConfirmDelivery(IUnitOfWork uow, long id, long revision)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var (order, _) = LockDelivery(uow, connection, id, WarehousePermissionKeys.Confirm);
        RequireOpen(order);
        RequireCurrency(order, InventoryMasterData.LockCompany(connection).BaseCurrency);
        return documents.Confirm(uow, id, revision);
    }

    public InventoryDocumentResult CancelDelivery(IUnitOfWork uow, long id, long revision)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        LockDelivery(uow, connection, id, WarehousePermissionKeys.Cancel);
        return documents.Cancel(uow, id, revision);
    }

    public InventoryDocumentResult PostDelivery(IUnitOfWork uow, long id, long revision, Guid operationId)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var (order, delivery) = LockDelivery(uow, connection, id, WarehousePermissionKeys.Post);
        if (delivery.Status == InventoryDocumentState.Confirmed)
        {
            RequireOpen(order);
            RequireCurrency(order, delivery.ConfirmedCurrency);
        }
        return documents.Post(uow, id, revision, operationId);
    }

    public InventoryDocumentResult ReverseDelivery(IUnitOfWork uow, long id, long revision, Guid operationId, string reason)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var (order, delivery) = LockDelivery(uow, connection, id, WarehousePermissionKeys.Reverse);
        if (delivery.Status == InventoryDocumentState.Posted)
            RequireOpen(order);
        return documents.Reverse(uow, id, revision, operationId, reason);
    }

    internal string InspectDeliveryOperation(IUnitOfWork uow, long id, long revision, Guid operationId, string? reason, bool reverse)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var (order, _) = LockDelivery(uow, connection, id, reverse ? WarehousePermissionKeys.Reverse : WarehousePermissionKeys.Post);
        return documents.InspectCommercialOperation(uow, id, revision, operationId, reason, reverse, order.Status == SalesOrderState.Confirmed);
    }

    private (StoredOrder Order, StoredDelivery Delivery) LockDelivery(IUnitOfWork uow, IDbConnection connection, long id, string permission)
    {
        context.Permissions.ValidatePermission(permission, context.Localizer);
        if (id <= 0)
            throw InvalidDelivery();
        var orderId = connection.Query<long?>("SELECT SalesOrderId FROM dbo.SalesDelivery WHERE DocumentId = @id;", new { id })
            .SingleOrDefault() ?? throw InvalidDelivery();
        var order = LockOrder(connection, orderId);
        InventoryLocks.Acquire(connection, InventoryDocuments.LifecycleResource(id), context.Localizer);
        warehouseScope.RequireForWrite(uow, permission, order.WarehouseId);
        var delivery = connection.Query<StoredDelivery>("""
            SELECT State, Revision, ConfirmedCurrency FROM dbo.InventoryDocument WHERE Id = @id;
            """, new { id }).SingleOrDefault() ?? throw InvalidDelivery();
        return (order, delivery);
    }

    private SalesDeliveryDraftLine[] ValidateDeliveryDraft(SalesDeliveryDraft? draft)
    {
        var lines = draft?.Lines?.ToArray();
        if (draft is null || draft.SalesOrderId <= 0 || draft.DocumentDate == default || lines is not { Length: > 0 } ||
            lines.Any(line => line is null || line.LineId <= 0 || line.SalesOrderLineId <= 0 || line.UnitMeasureId <= 0 || !ValidQuantity(line.Quantity)) ||
            lines.Select(line => line.LineId).Distinct().Count() != lines.Length ||
            lines.Select(line => line.SalesOrderLineId).Distinct().Count() != lines.Length)
            throw InvalidDelivery();
        return lines;
    }

    private sealed record StoredDelivery(byte State, long Revision, string? ConfirmedCurrency)
    {
        public InventoryDocumentState Status => (InventoryDocumentState)State;
    }

    private sealed record OrderProduct(long LineId, int ProductId);
}
