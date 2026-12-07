using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Purchasing;

public sealed class PurchaseOrderDetails : ServiceResponse
{
    public PurchaseOrderRow Entity { get; set; } = new();
    public PurchaseOrderLineView[] Lines { get; set; } = [];
    public bool HasOpenReceipts { get; set; }
}

public sealed class PurchaseOrderLineView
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
    public string? ReceivedQuantity { get; set; }
    public string? ReceivedAmount { get; set; }
    public string? UnfulfilledQuantity { get; set; }
    public string? UnfulfilledAmount { get; set; }
}

public sealed class PurchaseReceiptDetails : ServiceResponse
{
    public PurchaseReceiptRow Entity { get; set; } = new();
    public PurchaseReceiptLineView[] Lines { get; set; } = [];
    public bool OrderOpen { get; set; }
}

public sealed class PurchaseReceiptLineView
{
    public string LineId { get; set; } = "";
    public string PurchaseOrderLineId { get; set; } = "";
    public string ProductName { get; set; } = "";
    public int UnitMeasureId { get; set; }
    public string UnitName { get; set; } = "";
    public string Quantity { get; set; } = "";
    public string? BaseUnitName { get; set; }
    public string? BaseQuantity { get; set; }
    public string? ConversionFactor { get; set; }
    public string? AcquisitionAmount { get; set; }
    public string? AcquisitionUnitCost { get; set; }
}

internal sealed class PurchasingDetails(IRequestContext context)
{
    private readonly WarehouseScope scope = new(context);
    private readonly PurchasingTransport transport = new(context.Localizer);

    internal PurchaseOrderDetails Order(IUnitOfWork uow, string? idText)
    {
        context.Permissions.ValidatePermission(WarehousePermissionKeys.View, context.Localizer);
        long id = transport.PositiveId(idText);
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        InventoryLocks.Acquire(connection, PurchaseOrders.LifecycleResource(id), context.Localizer, shared: true);
        var f = PurchaseOrderRow.Fields;
        var entity = connection.TryById<PurchaseOrderRow>(PurchasingTransport.Invariant(id), query => query
            .Select(f.Id, f.Number, f.WarehouseId, f.WarehouseName, f.VendorId, f.VendorName, f.OrderDate, f.State,
                f.Revision, f.TaxId, f.ConfirmedCurrency, f.TaxRate, f.Subtotal, f.TaxAmount, f.Total)
            .Where(scope.Filter(f.WarehouseId))) ?? throw transport.NotFound();
        var lines = connection.Query<PurchaseOrderLineView>("""
            SELECT CONVERT(varchar(20), line.LineId) AS LineId, line.ProductId, product.Name AS ProductName,
                line.UnitMeasureId, unit.Name AS UnitName, CONVERT(varchar(40), line.Quantity) AS Quantity,
                CONVERT(varchar(40), line.UnitPrice) AS UnitPrice, baseUnit.Name AS BaseUnitName,
                CONVERT(varchar(40), line.SnapshotBaseQuantity) AS BaseQuantity,
                CONVERT(varchar(40), line.SnapshotFactor) AS ConversionFactor,
                CONVERT(varchar(40), line.LineAmount) AS LineAmount,
                CASE WHEN line.LineAmount IS NOT NULL THEN CONVERT(varchar(40), totals.BaseQuantity) END AS ReceivedQuantity,
                CASE WHEN line.LineAmount IS NOT NULL THEN CONVERT(varchar(40), totals.Amount) END AS ReceivedAmount,
                CONVERT(varchar(40), line.SnapshotBaseQuantity - totals.BaseQuantity) AS UnfulfilledQuantity,
                CONVERT(varchar(40), line.LineAmount - totals.Amount) AS UnfulfilledAmount
            FROM dbo.PurchaseOrderLine AS line
            JOIN dbo.Product AS product ON product.Id = line.ProductId
            JOIN dbo.UnitMeasure AS unit ON unit.Id = line.UnitMeasureId
            LEFT JOIN dbo.UnitMeasure AS baseUnit ON baseUnit.Id = line.SnapshotBaseUnitMeasureId
            OUTER APPLY (
                SELECT CONVERT(decimal(19,6), COALESCE(SUM(docLine.SnapshotBaseQuantity), 0)) AS BaseQuantity,
                    CONVERT(decimal(28,6), COALESCE(SUM(amount.Amount), 0)) AS Amount
                FROM dbo.PurchaseReceiptLine AS receiptLine
                JOIN dbo.InventoryDocument AS doc ON doc.Id = receiptLine.DocumentId AND doc.State = 3
                JOIN dbo.InventoryDocumentLine AS docLine ON docLine.DocumentId = doc.Id AND docLine.LineId = receiptLine.LineId
                JOIN dbo.InventoryDocumentReceiptAmount AS amount ON amount.DocumentId = doc.Id AND amount.LineId = receiptLine.LineId
                WHERE receiptLine.PurchaseOrderId = line.PurchaseOrderId AND receiptLine.PurchaseOrderLineId = line.LineId
            ) AS totals
            WHERE line.PurchaseOrderId = @id
            ORDER BY line.LineId;
            """, new { id }).ToArray();
        var hasOpenReceipts = connection.Query<int>("""
            SELECT TOP (1) 1 FROM dbo.PurchaseReceipt AS receipt
            JOIN dbo.InventoryDocument AS doc ON doc.Id = receipt.DocumentId
            WHERE receipt.PurchaseOrderId = @id AND doc.State IN (1, 2);
            """, new { id }).Any();
        return new() { Entity = entity, Lines = lines, HasOpenReceipts = hasOpenReceipts };
    }

    internal PurchaseReceiptDetails Receipt(IUnitOfWork uow, string? idText)
    {
        context.Permissions.ValidatePermission(WarehousePermissionKeys.View, context.Localizer);
        long id = transport.PositiveId(idText);
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var orderId = connection.Query<long>("SELECT PurchaseOrderId FROM dbo.PurchaseReceipt WHERE DocumentId = @id;", new { id })
            .SingleOrDefault();
        if (orderId == 0)
            throw transport.NotFound();
        InventoryLocks.Acquire(connection, PurchaseOrders.LifecycleResource(orderId), context.Localizer, shared: true);
        var f = PurchaseReceiptRow.Fields;
        var entity = connection.TryById<PurchaseReceiptRow>(PurchasingTransport.Invariant(id), query => query
            .Select(f.Id, f.Number, f.PurchaseOrderId, f.PurchaseOrderNumber, f.WarehouseId, f.WarehouseName, f.DocumentDate,
                f.State, f.Revision, f.ConfirmedCurrency)
            .Where(scope.Filter(f.WarehouseId))) ?? throw transport.NotFound();
        var lines = connection.Query<PurchaseReceiptLineView>("""
            SELECT CONVERT(varchar(20), receiptLine.LineId) AS LineId,
                CONVERT(varchar(20), receiptLine.PurchaseOrderLineId) AS PurchaseOrderLineId, product.Name AS ProductName,
                dLine.UnitMeasureId, unit.Name AS UnitName, CONVERT(varchar(40), dLine.Quantity) AS Quantity,
                baseUnit.Name AS BaseUnitName, CONVERT(varchar(40), dLine.SnapshotBaseQuantity) AS BaseQuantity,
                CONVERT(varchar(40), dLine.SnapshotFactor) AS ConversionFactor,
                CONVERT(varchar(40), amount.Amount) AS AcquisitionAmount,
                CONVERT(varchar(40), movement.UnitCost) AS AcquisitionUnitCost
            FROM dbo.PurchaseReceiptLine AS receiptLine
            JOIN dbo.InventoryDocument AS doc ON doc.Id = receiptLine.DocumentId
            JOIN dbo.InventoryDocumentLine AS dLine ON dLine.DocumentId = doc.Id AND dLine.LineId = receiptLine.LineId
            JOIN dbo.Product AS product ON product.Id = dLine.ProductId
            JOIN dbo.UnitMeasure AS unit ON unit.Id = dLine.UnitMeasureId
            LEFT JOIN dbo.UnitMeasure AS baseUnit ON baseUnit.Id = dLine.SnapshotBaseUnitMeasureId
            LEFT JOIN dbo.InventoryDocumentReceiptAmount AS amount ON amount.DocumentId = doc.Id AND amount.LineId = receiptLine.LineId
            LEFT JOIN dbo.InventoryLedger AS movement ON movement.OperationId = doc.PostedOperationId AND movement.LineId = receiptLine.LineId
            WHERE receiptLine.DocumentId = @id
            ORDER BY receiptLine.LineId;
            """, new { id }).ToArray();
        var orderOpen = connection.Query<int>("SELECT 1 FROM dbo.PurchaseOrder WHERE Id = @orderId AND State = 2;", new { orderId }).Any();
        return new() { Entity = entity, Lines = lines, OrderOpen = orderOpen };
    }
}
