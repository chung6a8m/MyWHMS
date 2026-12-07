using System.Globalization;
using MyWHMS.Common;
using MyWHMS.MasterData;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Adjustments;

internal sealed class StockAdjustmentListHandler(IRequestContext context, WarehouseScope scope) :
    ListRequestHandlerAsync<StockAdjustmentRow, ListRequest, ListResponse<StockAdjustmentRow>>(context)
{
    protected override Task PrepareQueryAsync(SqlQuery query, CancellationToken cancellationToken = default)
    {
        var line = new Alias("adjustmentLine");
        var warehouse = WarehouseRow.Fields.As("lineWarehouse");
        var unauthorizedLine = query.SubQuery().From("dbo.InventoryDocumentLine", line).Select("1")
            .Where(new Criteria(line, "DocumentId") == new Criteria("T0.DocumentId"));
        var authorizedWarehouse = unauthorizedLine.SubQuery().From(warehouse).Select("1")
            .Where(warehouse.Id == new Criteria(line, "WarehouseId"))
            .Where(scope.Filter(warehouse.Id));
        unauthorizedLine.Where(!Criteria.Exists(authorizedWarehouse));

        var scrapWarehouse = StockAdjustmentRow.Fields.ScrapWarehouseId;
        var hasLine = new Criteria("EXISTS (SELECT 1 FROM dbo.InventoryDocumentLine AS includedLine WHERE includedLine.DocumentId = T0.DocumentId)");
        query.Where(hasLine &
            !Criteria.Exists(unauthorizedLine) & (scrapWarehouse.IsNull() | scope.Filter(scrapWarehouse)));
        return base.PrepareQueryAsync(query, cancellationToken);
    }
}

public sealed class StockAdjustmentDetails : ServiceResponse
{
    public StockAdjustmentRow Entity { get; set; } = new();
    public StockAdjustmentLineView[] Lines { get; set; } = [];
    public StockAdjustmentAuditView[] Audit { get; set; } = [];
}

public sealed class StockAdjustmentLineView
{
    public string LineId { get; set; } = "";
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = "";
    public int ProductId { get; set; }
    public string ProductName { get; set; } = "";
    public int UnitMeasureId { get; set; }
    public string UnitName { get; set; } = "";
    public string Quantity { get; set; } = "";
    public string? BaseUnitName { get; set; }
    public string? BaseQuantity { get; set; }
    public string? ConversionFactor { get; set; }
    public string? BaseUnitCost { get; set; }
    public string? PostedQuantity { get; set; }
    public string? PostedValue { get; set; }
    public string? SettlementValue { get; set; }
    public string? ReversedQuantity { get; set; }
    public string? ReversedValue { get; set; }
}

public sealed class StockAdjustmentAuditView
{
    public string Revision { get; set; } = "";
    public string Action { get; set; } = "";
    public int ActorUserId { get; set; }
    public string? ActorName { get; set; }
    public string OccurredAtUtc { get; set; } = "";
    public Guid? OperationId { get; set; }
    public string? BusinessDate { get; set; }
    public string? ReversalReason { get; set; }
}

internal sealed class StockAdjustmentReader(StockAdjustmentTransport transport)
{
    internal StockAdjustmentDetails Retrieve(IUnitOfWork uow, long id)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var f = StockAdjustmentRow.Fields;
        var header = connection.TryById<StockAdjustmentRow>(id.ToString(CultureInfo.InvariantCulture), query => query
            .Select(f.Id, f.Number, f.Kind, f.Reason, f.ScrapWarehouseId, f.ScrapWarehouseName, f.DocumentDate,
                f.State, f.Revision, f.ConfirmedCurrency)) ?? throw transport.NotFound();
        var lines = connection.Query<StockAdjustmentLineView>("""
            SELECT CONVERT(varchar(20), line.LineId) AS LineId, line.WarehouseId, warehouse.Name AS WarehouseName,
                line.ProductId, product.Name AS ProductName, line.UnitMeasureId, unit.Name AS UnitName,
                CONVERT(varchar(40), line.Quantity) AS Quantity, baseUnit.Name AS BaseUnitName,
                CONVERT(varchar(40), line.SnapshotBaseQuantity) AS BaseQuantity,
                CONVERT(varchar(40), line.SnapshotFactor) AS ConversionFactor,
                CONVERT(varchar(40), line.AcquisitionUnitCost) AS BaseUnitCost,
                CONVERT(varchar(40), posted.QuantityDelta) AS PostedQuantity,
                CONVERT(varchar(40), posted.ValueDelta) AS PostedValue,
                CONVERT(varchar(48), settlement.ValueDelta) AS SettlementValue,
                CONVERT(varchar(40), reversed.QuantityDelta) AS ReversedQuantity,
                CONVERT(varchar(40), reversed.ValueDelta) AS ReversedValue
            FROM dbo.InventoryDocument AS document
            JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = document.Id
            JOIN dbo.Warehouse AS warehouse ON warehouse.Id = line.WarehouseId
            JOIN dbo.Product AS product ON product.Id = line.ProductId
            JOIN dbo.UnitMeasure AS unit ON unit.Id = line.UnitMeasureId
            LEFT JOIN dbo.UnitMeasure AS baseUnit ON baseUnit.Id = line.SnapshotBaseUnitMeasureId
            LEFT JOIN dbo.InventoryLedger AS posted ON posted.OperationId = document.PostedOperationId AND posted.LineId = line.LineId
            LEFT JOIN dbo.InventoryLedger AS reversed ON reversed.OperationId = document.ReversalOperationId AND reversed.LineId = line.LineId
            OUTER APPLY (
                SELECT SUM(adjustment.ValueDelta) AS ValueDelta
                FROM dbo.InventoryValueAdjustment AS adjustment WHERE adjustment.ReceiptLedgerId = posted.Id
            ) AS settlement
            WHERE document.Id = @id
            ORDER BY line.LineId;
            """, new { id }).ToArray();
        var audit = connection.Query<StockAdjustmentAuditView>("""
            SELECT CONVERT(varchar(20), audit.Revision) AS Revision, audit.Action, audit.ActorUserId,
                actor.DisplayName AS ActorName, CONVERT(varchar(27), audit.OccurredAtUtc, 126) + 'Z' AS OccurredAtUtc,
                audit.OperationId, CONVERT(varchar(10), operation.BusinessDate, 23) AS BusinessDate, operation.ReversalReason
            FROM dbo.StockAdjustmentAudit AS audit
            LEFT JOIN dbo.Users AS actor ON actor.UserId = audit.ActorUserId
            LEFT JOIN dbo.InventoryOperation AS operation ON operation.OperationId = audit.OperationId
            WHERE audit.DocumentId = @id
            ORDER BY audit.Revision;
            """, new { id }).ToArray();
        return new() { Entity = header, Lines = lines, Audit = audit };
    }
}
