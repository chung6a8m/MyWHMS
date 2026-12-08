using System.Globalization;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Transfers;

internal sealed class WarehouseTransferListHandler(IRequestContext context, WarehouseScope scope) :
    ListRequestHandlerAsync<WarehouseTransferRow, ListRequest, ListResponse<WarehouseTransferRow>>(context)
{
    protected override Task PrepareQueryAsync(SqlQuery query, CancellationToken cancellationToken = default)
    {
        var fields = WarehouseTransferRow.Fields;
        query.Where(scope.Filter(fields.SourceWarehouseId) & scope.Filter(fields.DestinationWarehouseId));
        return base.PrepareQueryAsync(query, cancellationToken);
    }
}

public sealed class WarehouseTransferDetails : ServiceResponse
{
    public WarehouseTransferRow Entity { get; set; } = new();
    public WarehouseTransferLineView[] Lines { get; set; } = [];
    public WarehouseTransferReceiptView[] ReceiptHistory { get; set; } = [];
}

public sealed class WarehouseTransferReceiptView
{
    public string Revision { get; set; } = "";
    public string DocumentDate { get; set; } = "";
    public bool Reversed { get; set; }
}

public sealed class WarehouseTransferLineView
{
    public string LineId { get; set; } = "";
    public int ProductId { get; set; }
    public string ProductName { get; set; } = "";
    public int UnitMeasureId { get; set; }
    public string UnitName { get; set; } = "";
    public string Quantity { get; set; } = "";
    public string? BaseUnitName { get; set; }
    public string? BaseQuantity { get; set; }
    public string? ConversionFactor { get; set; }
    public string? DispatchedQuantity { get; set; }
    public string? DispatchedValue { get; set; }
    public string? TransitQuantity { get; set; }
    public string? TransitValue { get; set; }
    public string? ReceivedQuantity { get; set; }
    public string? ReceivedValue { get; set; }
}

internal sealed class WarehouseTransferReader(WarehouseScope scope, TransferTransport transport)
{
    internal WarehouseTransferDetails Retrieve(IUnitOfWork uow, long id, bool includeReceiptHistory = false)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var f = WarehouseTransferRow.Fields;
        var header = connection.TryById<WarehouseTransferRow>(id.ToString(CultureInfo.InvariantCulture), query => query
            .Select(f.Id, f.Number, f.SourceWarehouseId, f.SourceWarehouseName, f.DestinationWarehouseId,
                f.DestinationWarehouseName, f.DocumentDate, f.ReceiptDate, f.State, f.Revision, f.ConfirmedCurrency)
            .Where(scope.Filter(f.SourceWarehouseId) & scope.Filter(f.DestinationWarehouseId))) ?? throw transport.NotFound();
        var lines = connection.Query<WarehouseTransferLineView>("""
            SELECT CONVERT(varchar(20), line.LineId) AS LineId,
                line.ProductId, product.Name AS ProductName, line.UnitMeasureId, unit.Name AS UnitName,
                CONVERT(varchar(40), line.Quantity) AS Quantity, baseUnit.Name AS BaseUnitName,
                CONVERT(varchar(40), line.SnapshotBaseQuantity) AS BaseQuantity,
                CONVERT(varchar(40), line.SnapshotFactor) AS ConversionFactor,
                CONVERT(varchar(40), -issue.QuantityDelta) AS DispatchedQuantity,
                CONVERT(varchar(40), -issue.ValueDelta) AS DispatchedValue,
                CONVERT(varchar(40), CASE WHEN transfer.State = @dispatched THEN -issue.QuantityDelta END) AS TransitQuantity,
                CONVERT(varchar(40), CASE WHEN transfer.State = @dispatched THEN -issue.ValueDelta END) AS TransitValue,
                CONVERT(varchar(40), intake.QuantityDelta) AS ReceivedQuantity,
                CONVERT(varchar(40), intake.ValueDelta) AS ReceivedValue
            FROM dbo.WarehouseTransfer AS transfer
            JOIN dbo.InventoryDocument AS dispatch ON dispatch.Id = transfer.DispatchDocumentId
            JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = dispatch.Id
            JOIN dbo.Product AS product ON product.Id = line.ProductId
            JOIN dbo.UnitMeasure AS unit ON unit.Id = line.UnitMeasureId
            LEFT JOIN dbo.UnitMeasure AS baseUnit ON baseUnit.Id = line.SnapshotBaseUnitMeasureId
            LEFT JOIN dbo.InventoryLedger AS issue ON issue.OperationId = dispatch.PostedOperationId AND issue.LineId = line.LineId
            LEFT JOIN dbo.InventoryDocument AS receipt ON receipt.Id = transfer.ReceiptDocumentId
            LEFT JOIN dbo.InventoryLedger AS intake ON intake.OperationId = receipt.PostedOperationId AND intake.LineId = line.LineId
            WHERE transfer.Id = @id
            ORDER BY line.LineId;
            """, new { id, dispatched = (int)TransferState.Dispatched }).ToArray();
        var details = new WarehouseTransferDetails { Entity = header, Lines = lines };
        if (includeReceiptHistory)
        {
            details.ReceiptHistory = connection.Query<WarehouseTransferReceiptView>("""
                SELECT CONVERT(varchar(20), command.ResultingRevision) AS Revision,
                    CONVERT(char(10), document.DocumentDate, 23) AS DocumentDate,
                    CONVERT(bit, CASE WHEN document.State = @reversed THEN 1 ELSE 0 END) AS Reversed
                FROM dbo.WarehouseTransferCommand AS command
                JOIN dbo.InventoryDocument AS document ON document.Id = command.InventoryDocumentId
                    AND document.PostedOperationId = command.OperationId
                WHERE command.TransferId = @id AND command.Action = @receive
                ORDER BY command.ResultingRevision DESC;
                """, new { id, receive = (int)TransferAction.Receive, reversed = (int)InventoryDocumentState.Reversed }).ToArray();
        }
        return details;
    }

    // The caller holds the transfer lifecycle lock and both warehouse grants.
    internal static TransferReceiptLine[] ReceiptLines(IUnitOfWork uow, long transferId, long resultingRevision)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        return connection.Query<TransferReceiptLine>("""
            SELECT document.DocumentDate, CONVERT(int, document.State) AS State, document.ConfirmedCurrency,
                CONVERT(varchar(20), line.LineId) AS LineId, product.Name AS ProductName,
                inputUnit.Name AS UnitName, baseUnit.Name AS BaseUnitName,
                CONVERT(varchar(40), line.Quantity) AS Quantity, CONVERT(varchar(40), line.SnapshotFactor) AS Factor,
                CONVERT(varchar(40), movement.QuantityDelta) AS ReceivedQuantity,
                CONVERT(varchar(40), movement.ValueDelta) AS ReceivedValue
            FROM dbo.WarehouseTransferCommand AS command
            JOIN dbo.InventoryDocument AS document ON document.Id = command.InventoryDocumentId
                AND document.PostedOperationId = command.OperationId
            JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = document.Id
            JOIN dbo.InventoryLedger AS movement ON movement.OperationId = command.OperationId AND movement.LineId = line.LineId
            JOIN dbo.Product AS product ON product.Id = line.ProductId
            JOIN dbo.UnitMeasure AS inputUnit ON inputUnit.Id = line.UnitMeasureId
            JOIN dbo.UnitMeasure AS baseUnit ON baseUnit.Id = line.SnapshotBaseUnitMeasureId
            WHERE command.TransferId = @transferId AND command.InputRevision = @inputRevision AND command.Action = @receive
            ORDER BY line.LineId;
            """, new { transferId, inputRevision = resultingRevision - 1, receive = (int)TransferAction.Receive }).ToArray();
    }
}

internal sealed class TransferReceiptLine
{
    public DateTime DocumentDate { get; init; }
    public int State { get; init; }
    public string? ConfirmedCurrency { get; init; }
    public string? LineId { get; init; }
    public string? ProductName { get; init; }
    public string? UnitName { get; init; }
    public string? BaseUnitName { get; init; }
    public string? Quantity { get; init; }
    public string? Factor { get; init; }
    public string? ReceivedQuantity { get; init; }
    public string? ReceivedValue { get; init; }
}
