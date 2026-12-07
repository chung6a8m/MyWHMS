using System.Data;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.MasterData;
using MyWHMS.Purchasing;
using MyWHMS.Sales;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Returns;

public sealed record CommercialReturnDraft(string Kind, long SourceId, DateOnly DocumentDate,
    IReadOnlyList<CommercialReturnDraftLine> Lines);

public sealed record CommercialReturnDraftLine(long SourceLineId, int UnitMeasureId, decimal Quantity);

public sealed class CommercialReturns(IRequestContext context, TimeProvider? clock = null)
{
    internal const string PurchaseReturn = "PurchaseReturn";
    internal const string SalesReturn = "SalesReturn";

    private readonly InventoryDocuments documents = new(context, clock);
    private readonly WarehouseScope scope = new(context);
    private readonly ReturnTransport transport = new(context.Localizer);

    public InventoryDocumentResult Save(IUnitOfWork uow, long? id, long? revision, CommercialReturnDraft draft)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var permission = id.HasValue ? WarehousePermissionKeys.Update : WarehousePermissionKeys.Create;
        context.Permissions.ValidatePermission(permission, context.Localizer);
        if (draft is null || draft.SourceId <= 0 || draft.DocumentDate == default ||
            !IsReturnKind(draft.Kind) || id.HasValue != revision.HasValue || draft.Lines is not { Count: > 0 } ||
            draft.Lines.Any(line => line is null || line.SourceLineId <= 0) ||
            draft.Lines.Select(line => line.SourceLineId).Distinct().Count() != draft.Lines.Count)
            throw transport.Invalid();

        if (id is long existingId)
        {
            var sourceId = LockReturn(uow, connection, existingId, permission);
            if (sourceId != draft.SourceId)
                throw transport.InvalidSource();
        }
        else
        {
            if (!CanSeeSource(connection, scope, draft.Kind, draft.SourceId))
                throw transport.InvalidSource();
            LockDocument(connection, draft.SourceId);
        }

        var source = ReadSource(connection, draft.Kind, draft.SourceId) ?? throw transport.InvalidSource();
        RequireSourceScope(uow, permission, source.WarehouseId, scope, transport);
        if (source.State != (byte)InventoryDocumentState.Posted)
            throw transport.InvalidSource();

        var originals = connection.Query<OriginalLine>("""
            SELECT line.LineId, movement.Id AS LedgerId, line.ProductId, line.UnitMeasureId,
                line.SnapshotBaseUnitMeasureId AS BaseUnitMeasureId, line.SnapshotFactor AS Factor
            FROM dbo.InventoryDocumentLine AS line
            JOIN dbo.InventoryLedger AS movement ON movement.OperationId = @PostedOperationId AND movement.LineId = line.LineId
            WHERE line.DocumentId = @SourceId AND line.WarehouseId = @WarehouseId
                AND movement.ValueDelta IS NOT NULL AND line.SnapshotBaseUnitMeasureId IS NOT NULL AND line.SnapshotFactor IS NOT NULL;
            """, source).ToDictionary(line => line.LineId);

        var lines = new List<InventoryDocumentLine>(draft.Lines.Count);
        foreach (var line in draft.Lines)
        {
            if (!originals.TryGetValue(line.SourceLineId, out var original) ||
                (line.UnitMeasureId != original.UnitMeasureId && line.UnitMeasureId != original.BaseUnitMeasureId))
                throw transport.InvalidLine();
            _ = ProductUnitSnapshots.FromFrozenFactor(line.Quantity, line.UnitMeasureId, original.BaseUnitMeasureId,
                line.UnitMeasureId == original.BaseUnitMeasureId ? 1m : original.Factor, context.Localizer);
            lines.Add(new(original.LineId, source.WarehouseId, original.ProductId, line.UnitMeasureId, line.Quantity,
                OriginalLedgerId: original.LedgerId));
        }

        var inventoryDraft = new InventoryDocumentDraft(draft.Kind, draft.DocumentDate, lines, DependsOnDocumentId: draft.SourceId);
        if (id is long returnId)
            return documents.Update(uow, returnId, revision.GetValueOrDefault(), inventoryDraft);

        InventoryDocumentResult result = null!;
        InventoryWrites.Atomic(connection, "CommercialReturnCreate", () =>
        {
            var number = DocumentNumberAllocator.Next(uow, "CommercialReturn", context.Localizer);
            result = documents.Create(uow, inventoryDraft);
            connection.Execute("""
                INSERT dbo.CommercialReturn (DocumentId, WarehouseId, Number) VALUES (@DocumentId, @WarehouseId, @number);
                """, new { DocumentId = result.Id, source.WarehouseId, number });
        });
        return result;
    }

    public InventoryDocumentResult Confirm(IUnitOfWork uow, long id, long revision)
    {
        LockReturn(uow, BusinessUnitOfWork.RequireActiveConnection(uow), id, WarehousePermissionKeys.Confirm);
        return documents.ConfirmReturn(uow, id, revision);
    }

    public InventoryDocumentResult Cancel(IUnitOfWork uow, long id, long revision)
    {
        LockReturn(uow, BusinessUnitOfWork.RequireActiveConnection(uow), id, WarehousePermissionKeys.Cancel);
        return documents.Cancel(uow, id, revision);
    }

    public InventoryDocumentResult Post(IUnitOfWork uow, long id, long revision, Guid operationId)
    {
        LockReturn(uow, BusinessUnitOfWork.RequireActiveConnection(uow), id, WarehousePermissionKeys.Post);
        return documents.Post(uow, id, revision, operationId);
    }

    public InventoryDocumentResult Reverse(IUnitOfWork uow, long id, long revision, Guid operationId, string reason)
    {
        LockReturn(uow, BusinessUnitOfWork.RequireActiveConnection(uow), id, WarehousePermissionKeys.Reverse);
        return documents.Reverse(uow, id, revision, operationId, reason);
    }

    public string Inspect(IUnitOfWork uow, long id, long revision, Guid operationId, string? reason, bool reverse)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var sourceId = LockReturn(uow, connection, id, reverse ? WarehousePermissionKeys.Reverse : WarehousePermissionKeys.Post);
        var sourceState = connection.Query<byte>("SELECT State FROM dbo.InventoryDocument WHERE Id = @sourceId;", new { sourceId }).Single();
        return documents.InspectCommercialOperation(uow, id, revision, operationId, reason, reverse,
            orderOpen: sourceState == (byte)InventoryDocumentState.Posted);
    }

    internal static bool IsReturnKind(string? kind) => kind is PurchaseReturn or SalesReturn;

    internal static bool CanSeeSource(IDbConnection connection, WarehouseScope scope, string kind, long sourceId)
    {
        var id = ReturnTransport.Invariant(sourceId);
        if (kind == PurchaseReturn)
        {
            var fields = PurchaseReceiptRow.Fields;
            return connection.TryById<PurchaseReceiptRow>(id, query => query.Select(fields.WarehouseId)
                .Where(scope.Filter(fields.WarehouseId))) is not null;
        }

        var deliveryFields = SalesDeliveryRow.Fields;
        return connection.TryById<SalesDeliveryRow>(id, query => query.Select(deliveryFields.WarehouseId)
            .Where(scope.Filter(deliveryFields.WarehouseId))) is not null;
    }

    internal static void RequireSourceScope(IUnitOfWork uow, string permission, int warehouseId, WarehouseScope scope,
        ReturnTransport transport)
    {
        try
        {
            scope.RequireForWrite(uow, permission, warehouseId);
        }
        catch (ValidationError error) when (error.ErrorCode == "WarehouseScopeDenied")
        {
            throw transport.InvalidSource();
        }
    }

    internal static ReturnSource? ReadSource(IDbConnection connection, string kind, long sourceId) =>
        connection.Query<ReturnSource>("""
            SELECT source.Id AS SourceId, source.State, source.PostedOperationId, po.WarehouseId
            FROM dbo.InventoryDocument AS source
            JOIN dbo.PurchaseReceipt AS receipt ON receipt.DocumentId = source.Id
            JOIN dbo.PurchaseOrder AS po ON po.Id = receipt.PurchaseOrderId
            WHERE @kind = 'PurchaseReturn' AND source.Id = @sourceId AND source.DocumentType = 'GoodsReceive'
            UNION ALL
            SELECT source.Id, source.State, source.PostedOperationId, so.WarehouseId
            FROM dbo.InventoryDocument AS source
            JOIN dbo.SalesDelivery AS delivery ON delivery.DocumentId = source.Id
            JOIN dbo.SalesOrder AS so ON so.Id = delivery.SalesOrderId
            WHERE @kind = 'SalesReturn' AND source.Id = @sourceId AND source.DocumentType = 'Delivery';
            """, new { kind, sourceId }).SingleOrDefault();

    private long LockReturn(IUnitOfWork uow, IDbConnection connection, long id, string permission)
    {
        context.Permissions.ValidatePermission(permission, context.Localizer);
        var fields = CommercialReturnRow.Fields;
        var target = connection.TryById<CommercialReturnRow>(ReturnTransport.Invariant(id), query => query
            .Select(fields.SourceId, fields.WarehouseId)
            .Where(scope.Filter(fields.WarehouseId))) ?? throw transport.NotFound();
        var sourceId = transport.PositiveId(target.SourceId);

        // Commercial return metadata and source identity are immutable. Keep the source locked through each command.
        LockDocument(connection, sourceId);
        LockDocument(connection, id);
        try
        {
            scope.RequireForWrite(uow, permission, target.WarehouseId!.Value);
        }
        catch (ValidationError error) when (error.ErrorCode == "WarehouseScopeDenied")
        {
            throw transport.NotFound();
        }
        return sourceId;
    }

    private void LockDocument(IDbConnection connection, long id) =>
        InventoryLocks.Acquire(connection, InventoryDocuments.LifecycleResource(id), context.Localizer);

    internal sealed record ReturnSource(long SourceId, byte State, Guid? PostedOperationId, int WarehouseId);

    private sealed record OriginalLine(long LineId, long LedgerId, int ProductId, int UnitMeasureId,
        int BaseUnitMeasureId, decimal Factor);
}
