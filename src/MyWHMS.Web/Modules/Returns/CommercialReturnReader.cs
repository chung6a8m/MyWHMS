using System.Data;
using System.Globalization;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.Purchasing;
using MyWHMS.Sales;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Returns;

public sealed class CommercialReturnDetails : ServiceResponse
{
    public string Id { get; set; } = "";
    public string Number { get; set; } = "";
    public string Kind { get; set; } = "";
    public string SourceId { get; set; } = "";
    public string SourceNumber { get; set; } = "";
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = "";
    public string DocumentDate { get; set; } = "";
    public int State { get; set; }
    public string Revision { get; set; } = "";
    public string? Currency { get; set; }
    public CommercialReturnLineView[] Lines { get; set; } = [];
}

public sealed class CommercialReturnLineView
{
    public string SourceLineId { get; set; } = "";
    public string ProductName { get; set; } = "";
    public int UnitMeasureId { get; set; }
    public string UnitName { get; set; } = "";
    public string Quantity { get; set; } = "";
    public string? BaseUnitName { get; set; }
    public string? BaseQuantity { get; set; }
    public string? ValueDelta { get; set; }
}

public sealed class CommercialReturnSourceView
{
    public string Id { get; set; } = "";
    public string Number { get; set; } = "";
    public int WarehouseId { get; set; }
    public string WarehouseName { get; set; } = "";
}

public sealed class CommercialReturnSourceLineView
{
    public string Id { get; set; } = "";
    public string ProductName { get; set; } = "";
    public int UnitMeasureId { get; set; }
    public string UnitName { get; set; } = "";
    public int BaseUnitMeasureId { get; set; }
    public string BaseUnitName { get; set; } = "";
    public string Factor { get; set; } = "";
    public string RemainingBaseQuantity { get; set; } = "";
}

internal sealed class CommercialReturnListHandler(IRequestContext context, WarehouseScope scope) :
    ListRequestHandlerAsync<CommercialReturnRow, ListRequest, ListResponse<CommercialReturnRow>>(context)
{
    protected override Task PrepareQueryAsync(SqlQuery query, CancellationToken cancellationToken = default)
    {
        query.Where(scope.Filter(CommercialReturnRow.Fields.WarehouseId));
        return base.PrepareQueryAsync(query, cancellationToken);
    }
}

internal sealed class CommercialReturnReader(IRequestContext context)
{
    private readonly WarehouseScope scope = new(context);
    private readonly ReturnTransport transport = new(context.Localizer);

    internal CommercialReturnDetails Retrieve(IUnitOfWork uow, string? idText, bool forPrint = false)
    {
        context.Permissions.ValidatePermission(WarehousePermissionKeys.View, context.Localizer);
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var id = transport.PositiveId(idText);
        var fields = CommercialReturnRow.Fields;
        if (connection.TryById<CommercialReturnRow>(ReturnTransport.Invariant(id), query => query.Select(fields.Id)
                .Where(scope.Filter(fields.WarehouseId))) is null)
            throw transport.NotFound();
        InventoryLocks.Acquire(connection, InventoryDocuments.LifecycleResource(id), context.Localizer, shared: true);
        var row = connection.TryById<CommercialReturnRow>(ReturnTransport.Invariant(id), query => query
            .Select(fields.Id, fields.Number, fields.Kind, fields.SourceId, fields.SourceNumber, fields.WarehouseId, fields.WarehouseName,
                fields.DocumentDate, fields.State, fields.Revision, fields.ConfirmedCurrency)
            .Where(scope.Filter(fields.WarehouseId))) ?? throw transport.NotFound();
        if (forPrint)
            scope.RequireForWrite(uow, WarehousePermissionKeys.Export, row.WarehouseId!.Value);

        return new()
        {
            Id = row.Id!,
            Number = row.Number!,
            Kind = row.Kind!,
            SourceId = row.SourceId!,
            SourceNumber = row.SourceNumber!,
            WarehouseId = row.WarehouseId!.Value,
            WarehouseName = row.WarehouseName!,
            DocumentDate = row.DocumentDate!.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            State = row.State!.Value,
            Revision = row.Revision!,
            Currency = row.ConfirmedCurrency,
            Lines = connection.Query<CommercialReturnLineView>("""
                SELECT CONVERT(varchar(20), original.LineId) AS SourceLineId,
                    product.Name AS ProductName, line.UnitMeasureId, unit.Name AS UnitName,
                    CONVERT(varchar(40), line.Quantity) AS Quantity,
                    baseUnit.Name AS BaseUnitName,
                    CONVERT(varchar(40), line.SnapshotBaseQuantity) AS BaseQuantity,
                    CONVERT(varchar(40), movement.ValueDelta) AS ValueDelta
                FROM dbo.InventoryDocument AS document
                JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = document.Id
                JOIN dbo.InventoryLedger AS original ON original.Id = line.OriginalLedgerId
                JOIN dbo.Product AS product ON product.Id = line.ProductId
                JOIN dbo.UnitMeasure AS unit ON unit.Id = line.UnitMeasureId
                LEFT JOIN dbo.UnitMeasure AS baseUnit ON baseUnit.Id = line.SnapshotBaseUnitMeasureId
                LEFT JOIN dbo.InventoryLedger AS movement ON movement.OperationId = document.PostedOperationId AND movement.LineId = line.LineId
                WHERE document.Id = @id ORDER BY line.LineId;
                """, new { id }).ToArray()
        };
    }

    internal async Task<ListResponse<CommercialReturnSourceView>> Sources(IDbConnection connection,
        CommercialReturnSourceListRequest request, CancellationToken cancellationToken)
    {
        context.Permissions.ValidatePermission(WarehousePermissionKeys.View, context.Localizer);
        context.Permissions.ValidatePermission(WarehousePermissionKeys.Create, context.Localizer);
        if (!CommercialReturns.IsReturnKind(request.Kind) || request.Skip < 0 || request.Take is < 0 or > 100 ||
            request.ContainsText is { Length: > 100 })
            throw transport.Invalid();

        var list = new ListRequest
        {
            ContainsText = request.ContainsText,
            Skip = request.Skip,
            Take = request.Take == 0 ? 30 : request.Take,
            IncludeColumns = [nameof(CommercialReturnSourceView.WarehouseId), nameof(CommercialReturnSourceView.WarehouseName)],
            Sort = [new SortBy("Number", descending: true)],
            Criteria = new Criteria("State") == (int)InventoryDocumentState.Posted
        };

        if (request.Kind == CommercialReturns.PurchaseReturn)
        {
            var response = await new PurchaseReceiptListHandler(context, scope).ListAsync(connection, list, cancellationToken);
            return SourcePage(response, row => new()
            {
                Id = row.Id!, Number = row.Number!, WarehouseId = row.WarehouseId!.Value, WarehouseName = row.WarehouseName!
            });
        }

        var deliveries = await new SalesDeliveryListHandler(context, scope).ListAsync(connection, list, cancellationToken);
        return SourcePage(deliveries, row => new()
        {
            Id = row.Id!, Number = row.Number!, WarehouseId = row.WarehouseId!.Value, WarehouseName = row.WarehouseName!
        });
    }

    private static ListResponse<CommercialReturnSourceView> SourcePage<T>(ListResponse<T> response,
        Func<T, CommercialReturnSourceView> toSource) => new()
    {
        Entities = response.Entities.Select(toSource).ToList(),
        TotalCount = response.TotalCount,
        Skip = response.Skip,
        Take = response.Take
    };

    internal ListResponse<CommercialReturnSourceLineView> SourceLines(IUnitOfWork uow, CommercialReturnSourceRequest request)
    {
        context.Permissions.ValidatePermission(WarehousePermissionKeys.View, context.Localizer);
        var permission = request.ReturnId is null ? WarehousePermissionKeys.Create : WarehousePermissionKeys.Update;
        context.Permissions.ValidatePermission(permission, context.Localizer);
        if (!CommercialReturns.IsReturnKind(request.Kind))
            throw transport.InvalidSource();

        var sourceId = transport.PositiveId(request.SourceId);
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        if (!CommercialReturns.CanSeeSource(connection, scope, request.Kind!, sourceId))
            throw transport.InvalidSource();
        InventoryLocks.Acquire(connection, InventoryDocuments.LifecycleResource(sourceId), context.Localizer, shared: true);
        var source = CommercialReturns.ReadSource(connection, request.Kind!, sourceId);
        if (source is not { State: (byte)InventoryDocumentState.Posted, PostedOperationId: not null })
            throw transport.InvalidSource();
        CommercialReturns.RequireSourceScope(uow, permission, source.WarehouseId, scope, transport);

        if (request.ReturnId is string returnId && !connection.Query<int>("""
                SELECT 1 FROM dbo.CommercialReturn AS metadata
                JOIN dbo.InventoryDocument AS document ON document.Id = metadata.DocumentId
                WHERE document.Id = @id AND metadata.WarehouseId = @WarehouseId
                    AND document.DependsOnDocumentId = @sourceId AND document.DocumentType = @kind AND document.State = 1;
                """, new { id = transport.PositiveId(returnId), source.WarehouseId, sourceId, kind = request.Kind }).Any())
            throw transport.InvalidSource();

        var lines = connection.Query<CommercialReturnSourceLineView>("""
            SELECT CONVERT(varchar(20), line.LineId) AS Id, product.Name AS ProductName,
                line.UnitMeasureId, unit.Name AS UnitName, line.SnapshotBaseUnitMeasureId AS BaseUnitMeasureId,
                baseUnit.Name AS BaseUnitName, CONVERT(varchar(40), line.SnapshotFactor) AS Factor,
                CONVERT(varchar(40), ABS(original.QuantityDelta) - COALESCE(used.Quantity, 0)) AS RemainingBaseQuantity
            FROM dbo.InventoryDocumentLine AS line
            JOIN dbo.InventoryLedger AS original ON original.OperationId = @PostedOperationId AND original.LineId = line.LineId
            JOIN dbo.Product AS product ON product.Id = line.ProductId
            JOIN dbo.UnitMeasure AS unit ON unit.Id = line.UnitMeasureId
            JOIN dbo.UnitMeasure AS baseUnit ON baseUnit.Id = line.SnapshotBaseUnitMeasureId
            OUTER APPLY (
                SELECT CONVERT(decimal(19,6), SUM(ABS(returned.QuantityDelta))) AS Quantity
                FROM dbo.InventoryLedger AS returned
                WHERE returned.OriginalLedgerId = original.Id AND NOT EXISTS (
                    SELECT 1 FROM dbo.InventoryOperation AS reversal WHERE reversal.ReversesOperationId = returned.OperationId)
            ) AS used
            WHERE line.DocumentId = @SourceId AND line.WarehouseId = @WarehouseId AND original.ValueDelta IS NOT NULL
            ORDER BY line.LineId;
            """, source).ToList();
        return new() { Entities = lines, TotalCount = lines.Count };
    }
}
