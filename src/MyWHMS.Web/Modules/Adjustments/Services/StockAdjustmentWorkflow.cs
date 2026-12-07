using System.Data;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.MasterData;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Adjustments;

public enum StockAdjustmentKind : byte
{
    Positive = 1,
    Negative = 2,
    Scrap = 3
}

public enum StockAdjustmentAction : byte
{
    Confirm = 1,
    Cancel = 2,
    Post = 3,
    Reverse = 4
}

public sealed record StockAdjustmentDraftLine(int WarehouseId, int ProductId, int UnitMeasureId, decimal Quantity, decimal? BaseUnitCost = null);

/// <summary>Records adjustment metadata and its audit in the same transaction as the managed stock document.</summary>
public sealed class StockAdjustmentWorkflow(IRequestContext context, TimeProvider? clock = null)
{
    private const decimal MaxQuantityOrCost = 9999999999999.999999m;
    private readonly InventoryDocuments documents = new(context, clock);
    private readonly WarehouseScope scope = new(context);

    public InventoryDocumentResult Save(IUnitOfWork uow, long? id, long? revision, StockAdjustmentKind kind, DateOnly documentDate,
        int? scrapWarehouseId, string? reason, IReadOnlyList<StockAdjustmentDraftLine> lines)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var permission = id.HasValue ? WarehousePermissionKeys.Update : WarehousePermissionKeys.Create;
        context.Permissions.ValidatePermission(permission, context.Localizer);
        var documentType = DocumentType(kind);
        if (id.HasValue != revision.HasValue || documentDate == default ||
            (kind == StockAdjustmentKind.Scrap ? scrapWarehouseId is null or <= 0 : scrapWarehouseId.HasValue))
            throw Invalid();

        reason = reason?.Trim();
        if (reason is { Length: > 250 } || reason?.Any(char.IsControl) == true)
            throw Invalid();
        if (reason is { Length: 0 })
            reason = null;

        var mapped = MapLines(kind, scrapWarehouseId, lines);
        var warehouses = mapped.Select(line => line.WarehouseId).ToArray();
        if (id is long existingId)
        {
            var existingKind = LockAdjustment(uow, connection, existingId, permission, replacementWarehouses: warehouses);
            if (existingKind != kind)
                throw Invalid();
        }
        else
            scope.RequireForWrite(uow, permission, warehouses);

        ValidateReferences(connection, mapped);
        var draft = new InventoryDocumentDraft(documentType, documentDate, mapped,
            NegativeAdjustmentReason: kind == StockAdjustmentKind.Negative ? reason : null);
        InventoryDocumentResult result = null!;
        InventoryWrites.Atomic(connection, "StockAdjustmentSave", () =>
        {
            if (id is long documentId)
            {
                result = documents.Update(uow, documentId, revision.GetValueOrDefault(), draft);
                var changed = connection.Execute("""
                    UPDATE dbo.StockAdjustment SET Reason = @reason, ScrapWarehouseId = @scrapWarehouseId
                    WHERE DocumentId = @documentId;
                    """, new { documentId, reason, scrapWarehouseId });
                if (changed != 1)
                    throw NotFound();
                Audit(connection, result, "Update");
                return;
            }

            var number = DocumentNumberAllocator.Next(uow, documentType, context.Localizer);
            result = documents.Create(uow, draft);
            InventoryLocks.Acquire(connection, WorkflowResource(result.Id), context.Localizer);
            connection.Execute("""
                INSERT dbo.StockAdjustment (DocumentId, Number, Kind, Reason, ScrapWarehouseId)
                VALUES (@Id, @number, @kind, @reason, @scrapWarehouseId);
                """, new { result.Id, number, kind = (byte)kind, reason, scrapWarehouseId });
            Audit(connection, result, "Create");
        });
        return result;
    }

    public InventoryDocumentResult Change(IUnitOfWork uow, long id, long revision, StockAdjustmentAction action,
        Guid? operationId = null, string? reason = null)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        LockAdjustment(uow, connection, id, Permission(action));
        var stockAction = action is StockAdjustmentAction.Post or StockAdjustmentAction.Reverse;
        if (stockAction != operationId.HasValue || operationId == Guid.Empty ||
            (action != StockAdjustmentAction.Reverse && reason is not null))
            throw Invalid();

        InventoryDocumentResult result = null!;
        InventoryWrites.Atomic(connection, "StockAdjustmentChange", () =>
        {
            result = action switch
            {
                StockAdjustmentAction.Confirm => documents.Confirm(uow, id, revision),
                StockAdjustmentAction.Cancel => documents.Cancel(uow, id, revision),
                StockAdjustmentAction.Post => documents.Post(uow, id, revision, operationId.GetValueOrDefault()),
                StockAdjustmentAction.Reverse => documents.Reverse(uow, id, revision, operationId.GetValueOrDefault(), reason ?? ""),
                _ => throw Invalid()
            };
            if (!result.Replayed)
                Audit(connection, result, action.ToString());
        });
        return result;
    }

    public string Inspect(IUnitOfWork uow, long id, long revision, StockAdjustmentAction action, Guid operationId, string? reason = null)
    {
        if (action is not (StockAdjustmentAction.Post or StockAdjustmentAction.Reverse))
            throw Invalid();
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        LockAdjustment(uow, connection, id, Permission(action), write: false);
        if (action == StockAdjustmentAction.Post && reason is not null)
            throw Invalid();
        return documents.InspectCommercialOperation(uow, id, revision, operationId, reason,
            reverse: action == StockAdjustmentAction.Reverse, orderOpen: true);
    }

    internal void LockAuthorized(IUnitOfWork uow, long id, string permission) =>
        _ = LockAdjustment(uow, BusinessUnitOfWork.RequireActiveConnection(uow), id, permission, write: false, shared: true);

    private StockAdjustmentKind LockAdjustment(IUnitOfWork uow, IDbConnection connection, long id, string permission,
        bool write = true, bool shared = false, int[]? replacementWarehouses = null)
    {
        context.Permissions.ValidatePermission(permission, context.Localizer);
        if (id <= 0)
            throw Invalid();

        // The stock document lifecycle lock comes first. Inspection also calls into the stock service and takes this lock.
        InventoryLocks.Acquire(connection, InventoryDocuments.LifecycleResource(id), context.Localizer, shared);
        if (write)
            InventoryLocks.Acquire(connection, WorkflowResource(id), context.Localizer);
        var kind = connection.Query<byte?>("SELECT Kind FROM dbo.StockAdjustment WHERE DocumentId = @id;", new { id })
            .SingleOrDefault() ?? throw NotFound();
        var currentWarehouses = connection.Query<int>("""
            SELECT DISTINCT WarehouseId FROM dbo.InventoryDocumentLine WHERE DocumentId = @id ORDER BY WarehouseId;
            """, new { id }).ToArray();
        if (currentWarehouses.Length == 0)
            throw NotFound();
        scope.RequireForWrite(uow, permission, [..currentWarehouses, ..replacementWarehouses ?? []]);
        return (StockAdjustmentKind)kind;
    }

    private InventoryDocumentLine[] MapLines(StockAdjustmentKind kind, int? scrapWarehouseId,
        IReadOnlyList<StockAdjustmentDraftLine> lines)
    {
        if (lines is not { Count: > 0 })
            throw Invalid();
        return lines.Select((line, index) =>
        {
            if (line is null || line.ProductId <= 0 || line.UnitMeasureId <= 0 ||
                line.Quantity is <= 0 or > MaxQuantityOrCost || decimal.Round(line.Quantity, 6) != line.Quantity ||
                (scrapWarehouseId is int scrap ? line.WarehouseId != 0 && line.WarehouseId != scrap : line.WarehouseId <= 0) ||
                (line.BaseUnitCost is decimal cost && (kind != StockAdjustmentKind.Positive ||
                    cost is < 0 or > MaxQuantityOrCost || decimal.Round(cost, 6) != cost)))
                throw Invalid();
            return new InventoryDocumentLine(index + 1L, scrapWarehouseId ?? line.WarehouseId, line.ProductId, line.UnitMeasureId,
                line.Quantity, line.BaseUnitCost);
        }).ToArray();
    }

    private void ValidateReferences(IDbConnection connection, InventoryDocumentLine[] lines)
    {
        foreach (var productId in lines.Select(line => line.ProductId).Distinct())
            if (!connection.Query<int>("SELECT 1 FROM dbo.Product WHERE Id = @productId;", new { productId }).Any())
                throw Invalid();
        foreach (var unitId in lines.Select(line => line.UnitMeasureId).Distinct())
            if (!connection.Query<int>("SELECT 1 FROM dbo.UnitMeasure WHERE Id = @unitId;", new { unitId }).Any())
                throw Invalid();
    }

    private void Audit(IDbConnection connection, InventoryDocumentResult result, string action)
    {
        // Scope validation holds the active account and warehouse grants until the transaction finishes.
        var actorUserId = int.Parse(context.User!.GetIdentifier()!, NumberStyles.None, CultureInfo.InvariantCulture);
        var occurredAtUtc = (clock ?? TimeProvider.System).GetUtcNow().ToUniversalTime();
        connection.Execute("""
            INSERT dbo.StockAdjustmentAudit (DocumentId, Revision, Action, ActorUserId, OccurredAtUtc, OperationId)
            VALUES (@Id, @Revision, @action, @actorUserId, CAST(@occurredAtUtc AS datetime2(7)), @OperationId);
            """, new { result.Id, result.Revision, action, actorUserId, occurredAtUtc, result.OperationId });
    }

    private string DocumentType(StockAdjustmentKind kind) => kind switch
    {
        StockAdjustmentKind.Positive => InventoryDocuments.PositiveAdjustmentType,
        StockAdjustmentKind.Negative => NegativeStockPolicy.AdjustmentDocumentType,
        StockAdjustmentKind.Scrap => InventoryDocuments.ScrappingType,
        _ => throw Invalid()
    };

    private string Permission(StockAdjustmentAction action) => action switch
    {
        StockAdjustmentAction.Confirm => WarehousePermissionKeys.Confirm,
        StockAdjustmentAction.Cancel => WarehousePermissionKeys.Cancel,
        StockAdjustmentAction.Post => WarehousePermissionKeys.Post,
        StockAdjustmentAction.Reverse => WarehousePermissionKeys.Reverse,
        _ => throw Invalid()
    };

    private static string WorkflowResource(long id) => FormattableString.Invariant($"Inventory:StockAdjustment:{id}");
    private ValidationError Invalid() => new(nameof(InventoryDocumentTexts.InvalidInventoryDocument),
        InventoryDocumentTexts.InvalidInventoryDocument.ToString(context.Localizer));
    private ValidationError NotFound() => new(nameof(InventoryDocumentTexts.InventoryDocumentNotFound),
        InventoryDocumentTexts.InventoryDocumentNotFound.ToString(context.Localizer));
}
