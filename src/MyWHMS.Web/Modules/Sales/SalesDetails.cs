using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Sales;

public sealed class SalesOrderDetails : ServiceResponse
{
    public SalesOrderRow Entity { get; set; } = new();
    public SalesOrderLineView[] Lines { get; set; } = [];
    public bool HasOpenDeliveries { get; set; }
}

public sealed class SalesOrderLineView
{
    public string LineId { get; set; } = "";
    public int ProductId { get; set; }
    public string ProductName { get; set; } = "";
    public int UnitMeasureId { get; set; }
    public string UnitName { get; set; } = "";
    public string Quantity { get; set; } = "";
    public string UnitPrice { get; set; } = "";
    public string? BaseUnitName { get; set; }
    public string? BaseQuantity { get; set; }
    public string? ConversionFactor { get; set; }
    public string? LineAmount { get; set; }
    public string? DeliveredQuantity { get; set; }
    public string? ReservedQuantity { get; set; }
    public string? ReleasedQuantity { get; set; }
    public string? UnfulfilledQuantity { get; set; }
}

public sealed class SalesDeliveryDetails : ServiceResponse
{
    public SalesDeliveryRow Entity { get; set; } = new();
    public SalesDeliveryLineView[] Lines { get; set; } = [];
    public bool OrderOpen { get; set; }
}

public sealed class SalesDeliveryLineView
{
    public string LineId { get; set; } = "";
    public string SalesOrderLineId { get; set; } = "";
    public string ProductName { get; set; } = "";
    public int UnitMeasureId { get; set; }
    public string UnitName { get; set; } = "";
    public string Quantity { get; set; } = "";
    public string? BaseUnitName { get; set; }
    public string? BaseQuantity { get; set; }
    public string? ConversionFactor { get; set; }
    public string? StockValue { get; set; }
    public string? UnitCost { get; set; }
}

internal sealed class SalesDetails(IRequestContext context)
{
    private readonly WarehouseScope scope = new(context);
    private readonly SalesTransport transport = new(context.Localizer);

    internal SalesOrderDetails Order(IUnitOfWork uow, string? idText)
    {
        context.Permissions.ValidatePermission(WarehousePermissionKeys.View, context.Localizer);
        long id = transport.PositiveId(idText);
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        InventoryLocks.Acquire(connection, SalesOrders.LifecycleResource(id), context.Localizer, shared: true);
        var f = SalesOrderRow.Fields;
        var entity = connection.TryById<SalesOrderRow>(SalesTransport.Invariant(id), query => query
            .Select(f.Id, f.Number, f.WarehouseId, f.WarehouseName, f.CustomerId, f.CustomerName, f.OrderDate, f.State,
                f.Revision, f.TaxId, f.ConfirmedCurrency, f.TaxRate, f.Subtotal, f.TaxAmount, f.Total)
            .Where(scope.Filter(f.WarehouseId))) ?? throw transport.NotFound();
        var lines = connection.Query<SalesOrderLineView>("""
            SELECT CONVERT(varchar(20), line.LineId) AS LineId, line.ProductId, product.Name AS ProductName,
                line.UnitMeasureId, unit.Name AS UnitName, CONVERT(varchar(40), line.Quantity) AS Quantity,
                CONVERT(varchar(40), line.UnitPrice) AS UnitPrice, baseUnit.Name AS BaseUnitName,
                CONVERT(varchar(40), line.SnapshotBaseQuantity) AS BaseQuantity,
                CONVERT(varchar(40), line.SnapshotFactor) AS ConversionFactor,
                CONVERT(varchar(40), line.LineAmount) AS LineAmount,
                CONVERT(varchar(40), allocation.OriginalQuantity - allocation.RemainingQuantity - allocation.ReleasedQuantity) AS DeliveredQuantity,
                CONVERT(varchar(40), allocation.RemainingQuantity) AS ReservedQuantity,
                CONVERT(varchar(40), allocation.ReleasedQuantity) AS ReleasedQuantity,
                CONVERT(varchar(40), allocation.RemainingQuantity + allocation.ReleasedQuantity) AS UnfulfilledQuantity
            FROM dbo.SalesOrderLine AS line
            JOIN dbo.SalesOrder AS header ON header.Id = line.SalesOrderId
            JOIN dbo.Product AS product ON product.Id = line.ProductId
            JOIN dbo.UnitMeasure AS unit ON unit.Id = line.UnitMeasureId
            LEFT JOIN dbo.UnitMeasure AS baseUnit ON baseUnit.Id = line.SnapshotBaseUnitMeasureId
            LEFT JOIN dbo.InventoryReservation AS allocation ON allocation.OrderId = header.ReservationOrderId
                AND allocation.LineId = line.LineId
            WHERE line.SalesOrderId = @id
            ORDER BY line.LineId;
            """, new { id }).ToArray();
        var hasOpenDeliveries = connection.Query<int>("""
            SELECT TOP (1) 1 FROM dbo.SalesDelivery AS delivery
            JOIN dbo.InventoryDocument AS doc ON doc.Id = delivery.DocumentId
            WHERE delivery.SalesOrderId = @id AND doc.State IN (1, 2);
            """, new { id }).Any();
        return new() { Entity = entity, Lines = lines, HasOpenDeliveries = hasOpenDeliveries };
    }

    internal SalesDeliveryDetails Delivery(IUnitOfWork uow, string? idText)
    {
        context.Permissions.ValidatePermission(WarehousePermissionKeys.View, context.Localizer);
        long id = transport.PositiveId(idText);
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var orderId = connection.Query<long>("SELECT SalesOrderId FROM dbo.SalesDelivery WHERE DocumentId = @id;", new { id })
            .SingleOrDefault();
        if (orderId == 0)
            throw transport.NotFound();
        InventoryLocks.Acquire(connection, SalesOrders.LifecycleResource(orderId), context.Localizer, shared: true);
        var f = SalesDeliveryRow.Fields;
        var entity = connection.TryById<SalesDeliveryRow>(SalesTransport.Invariant(id), query => query
            .Select(f.Id, f.Number, f.SalesOrderId, f.SalesOrderNumber, f.WarehouseId, f.WarehouseName, f.DocumentDate,
                f.State, f.Revision, f.ConfirmedCurrency)
            .Where(scope.Filter(f.WarehouseId))) ?? throw transport.NotFound();
        var lines = connection.Query<SalesDeliveryLineView>("""
            SELECT CONVERT(varchar(20), line.LineId) AS LineId,
                CONVERT(varchar(20), line.ReservationLineId) AS SalesOrderLineId, product.Name AS ProductName,
                line.UnitMeasureId, unit.Name AS UnitName, CONVERT(varchar(40), line.Quantity) AS Quantity,
                baseUnit.Name AS BaseUnitName, CONVERT(varchar(40), line.SnapshotBaseQuantity) AS BaseQuantity,
                CONVERT(varchar(40), line.SnapshotFactor) AS ConversionFactor,
                CONVERT(varchar(40), movement.ValueDelta) AS StockValue,
                CONVERT(varchar(40), movement.UnitCost) AS UnitCost
            FROM dbo.InventoryDocument AS doc
            JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = doc.Id
            JOIN dbo.Product AS product ON product.Id = line.ProductId
            JOIN dbo.UnitMeasure AS unit ON unit.Id = line.UnitMeasureId
            LEFT JOIN dbo.UnitMeasure AS baseUnit ON baseUnit.Id = line.SnapshotBaseUnitMeasureId
            LEFT JOIN dbo.InventoryLedger AS movement ON movement.OperationId = doc.PostedOperationId AND movement.LineId = line.LineId
            WHERE doc.Id = @id
            ORDER BY line.LineId;
            """, new { id }).ToArray();
        var orderOpen = connection.Query<int>("SELECT 1 FROM dbo.SalesOrder WHERE Id = @orderId AND State = 2;", new { orderId }).Any();
        return new() { Entity = entity, Lines = lines, OrderOpen = orderOpen };
    }
}
