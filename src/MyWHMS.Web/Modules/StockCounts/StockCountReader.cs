using System.Globalization;
using MyWHMS.Common;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.StockCounts;

internal sealed class StockCountListHandler(IRequestContext context, WarehouseScope scope) :
    ListRequestHandlerAsync<StockCountRow, ListRequest, ListResponse<StockCountRow>>(context)
{
    protected override Task PrepareQueryAsync(SqlQuery query, CancellationToken cancellationToken = default)
    {
        query.Where(scope.Filter(StockCountRow.Fields.WarehouseId));
        return base.PrepareQueryAsync(query, cancellationToken);
    }
}

public sealed class StockCountDetails : ServiceResponse
{
    public StockCountRow Entity { get; set; } = new();
    public StockCountLineView[] Lines { get; set; } = [];
    public StockCountAuditView[] Audit { get; set; } = [];
}

public sealed class StockCountLineView
{
    public string LineId { get; set; } = "";
    public int ProductId { get; set; }
    public string ProductName { get; set; } = "";
    public int UnitMeasureId { get; set; }
    public string UnitName { get; set; } = "";
    public string CountedQuantity { get; set; } = "";
    public string? BaseUnitName { get; set; }
    public string? CountedBaseQuantity { get; set; }
    public string? ConversionFactor { get; set; }
    public string? SystemQuantity { get; set; }
    public string? SystemValue { get; set; }
    public string? VarianceQuantity { get; set; }
    public string? BaseUnitCost { get; set; }
    public string? AcquisitionAmount { get; set; }
    public string? PostedQuantity { get; set; }
    public string? PostedValue { get; set; }
    public string? ReversedQuantity { get; set; }
    public string? ReversedValue { get; set; }
}

public sealed class StockCountAuditView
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

internal sealed class StockCountReader(StockCountTransport transport)
{
    internal StockCountDetails Retrieve(IUnitOfWork uow, long id)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var f = StockCountRow.Fields;
        var header = connection.TryById<StockCountRow>(id.ToString(CultureInfo.InvariantCulture), query => query
            .Select(f.Id, f.Number, f.WarehouseId, f.WarehouseName, f.DocumentDate, f.State, f.Revision,
                f.ConfirmedCurrency, f.HasVariance)) ?? throw transport.NotFound();
        var lines = connection.Query<StockCountLineView>("""
            SELECT CONVERT(varchar(20), line.LineId) AS LineId,
                line.ProductId, product.Name AS ProductName, line.UnitMeasureId, unit.Name AS UnitName,
                CONVERT(varchar(40), line.CountedQuantity) AS CountedQuantity, baseUnit.Name AS BaseUnitName,
                CONVERT(varchar(40), line.SnapshotBaseQuantity) AS CountedBaseQuantity,
                CONVERT(varchar(40), line.SnapshotFactor) AS ConversionFactor,
                CONVERT(varchar(40), line.SnapshotOnHandQuantity) AS SystemQuantity,
                CONVERT(varchar(40), line.SnapshotInventoryValue) AS SystemValue,
                CONVERT(varchar(40), line.SnapshotBaseQuantity - line.SnapshotOnHandQuantity) AS VarianceQuantity,
                CONVERT(varchar(40), line.BaseUnitCost) AS BaseUnitCost,
                CONVERT(varchar(40), line.SnapshotAcquisitionAmount) AS AcquisitionAmount,
                CONVERT(varchar(40), posted.QuantityDelta) AS PostedQuantity,
                CONVERT(varchar(40), posted.ValueDelta) AS PostedValue,
                CONVERT(varchar(40), reversed.QuantityDelta) AS ReversedQuantity,
                CONVERT(varchar(40), reversed.ValueDelta) AS ReversedValue
            FROM dbo.StockCount AS header
            JOIN dbo.StockCountLine AS line ON line.CountId = header.Id
            JOIN dbo.Product AS product ON product.Id = line.ProductId
            JOIN dbo.UnitMeasure AS unit ON unit.Id = line.UnitMeasureId
            LEFT JOIN dbo.UnitMeasure AS baseUnit ON baseUnit.Id = line.SnapshotBaseUnitMeasureId
            LEFT JOIN dbo.InventoryDocument AS variance ON variance.Id = header.VarianceDocumentId
            LEFT JOIN dbo.InventoryLedger AS posted ON posted.OperationId = variance.PostedOperationId AND posted.LineId = line.LineId
            LEFT JOIN dbo.InventoryLedger AS reversed ON reversed.OperationId = variance.ReversalOperationId AND reversed.LineId = line.LineId
            WHERE header.Id = @id
            ORDER BY line.LineId;
            """, new { id }).ToArray();
        var audit = connection.Query<StockCountAuditView>("""
            SELECT CONVERT(varchar(20), audit.Revision) AS Revision, audit.Action, audit.ActorUserId,
                actor.DisplayName AS ActorName, CONVERT(varchar(27), audit.OccurredAtUtc, 126) + 'Z' AS OccurredAtUtc,
                audit.OperationId, CONVERT(varchar(10), audit.BusinessDate, 23) AS BusinessDate, audit.ReversalReason
            FROM dbo.StockCountAudit AS audit
            LEFT JOIN dbo.Users AS actor ON actor.UserId = audit.ActorUserId
            WHERE audit.CountId = @id
            ORDER BY audit.Revision;
            """, new { id }).ToArray();
        return new() { Entity = header, Lines = lines, Audit = audit };
    }
}
