using System.Data;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.MasterData;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.StockCounts;

public enum StockCountAction : byte
{
    Confirm = 1,
    Cancel = 2,
    Post = 3,
    Reverse = 4
}

public sealed record StockCountDraftLine(int ProductId, int UnitMeasureId, decimal CountedQuantity, decimal? BaseUnitCost = null);

public sealed record StockCountResult(long Id, long Revision, InventoryDocumentState State, Guid? OperationId = null, bool Replayed = false);

/// <summary>Seals counted quantities and the stock snapshot in the caller's active transaction.</summary>
public sealed class StockCountWorkflow(IRequestContext context, TimeProvider? clock = null)
{
    private const decimal MaxQuantityOrCost = 9999999999999.999999m;
    private readonly InventoryDocuments documents = new(context, clock);
    private readonly WarehouseScope scope = new(context);

    public StockCountResult Save(IUnitOfWork uow, long? id, long? revision, int warehouseId, DateOnly documentDate,
        IReadOnlyList<StockCountDraftLine> lines)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var permission = id.HasValue ? WarehousePermissionKeys.Update : WarehousePermissionKeys.Create;
        context.Permissions.ValidatePermission(permission, context.Localizer);
        var input = lines?.ToArray();
        if (id.HasValue != revision.HasValue || warehouseId <= 0 || documentDate == default ||
            input is not { Length: > 0 } || input.Any(line => line is null || line.ProductId <= 0 || line.UnitMeasureId <= 0 ||
                !ValidQuantityOrCost(line.CountedQuantity) || (line.BaseUnitCost is decimal cost && !ValidQuantityOrCost(cost))) ||
            input.Select(line => line.ProductId).Distinct().Count() != input.Length)
            throw Invalid();

        var date = documentDate.ToDateTime(TimeOnly.MinValue);
        var count = id is long existingId ? LockCount(uow, connection, existingId, permission, replacementWarehouseId: warehouseId) : null;
        if (count is null)
            scope.RequireForWrite(uow, permission, warehouseId);
        else
        {
            RequireRevision(count, revision.GetValueOrDefault());
            if (count.Status != InventoryDocumentState.Draft)
                throw TransitionInvalid();
        }
        LockDraftReferences(connection, input, count?.Id);

        StockCountResult result = null!;
        InventoryWrites.Atomic(connection, "StockCountSave", () =>
        {
            if (count is null)
            {
                var number = DocumentNumberAllocator.Next(uow, "StockCount", context.Localizer);
                var countId = connection.Query<long>("""
                    INSERT dbo.StockCount (Number, WarehouseId, DocumentDate, State, Revision)
                    VALUES (@number, @warehouseId, @date, 1, 1);
                    SELECT CONVERT(bigint, SCOPE_IDENTITY());
                    """, new { number, warehouseId, date }).Single();
                InventoryLocks.Acquire(connection, LifecycleResource(countId), context.Localizer);
                InsertLines(connection, countId, input);
                result = new(countId, 1, InventoryDocumentState.Draft);
                Audit(connection, result, "Create", null);
                return;
            }

            connection.Execute("DELETE dbo.StockCountLine WHERE CountId = @Id;", new { count.Id });
            InsertLines(connection, count.Id, input);
            result = new(count.Id, count.Revision + 1, InventoryDocumentState.Draft);
            Audit(connection, result, "Update", count.Revision);
            if (connection.Execute("""
                    UPDATE dbo.StockCount SET WarehouseId = @warehouseId, DocumentDate = @date, Revision = Revision + 1
                    WHERE Id = @Id AND Revision = @Revision AND State = 1;
                    """, new { count.Id, count.Revision, warehouseId, date }) != 1)
                throw RevisionConflict();
        });
        return result;
    }

    public StockCountResult Change(IUnitOfWork uow, long id, long revision, StockCountAction action, Guid? operationId = null,
        string? reason = null)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var count = LockCount(uow, connection, id, Permission(action), lockVariance: action == StockCountAction.Reverse);
        reason = ValidateCommand(action, operationId, reason);
        if (operationId is Guid operation)
        {
            var binding = ReadBinding(connection, id, revision, operation);
            if (binding is not null)
            {
                if (binding.OperationId == operation && binding.InputRevision != revision)
                    throw RevisionConflict();
                if (!binding.Matches(revision, action, operation, reason))
                    throw ReplayConflict();
                return new(id, binding.Revision, (InventoryDocumentState)binding.ResultingState, operation, Replayed: true);
            }
        }
        RequireRevision(count, revision);
        if (action == StockCountAction.Reverse && count.Status == InventoryDocumentState.Posted && count.VarianceDocumentId is null)
            throw Error(nameof(StockCountTexts.StockCountNoVariance), StockCountTexts.StockCountNoVariance);
        if (!Available(count, action))
            throw TransitionInvalid();

        if (operationId is Guid newOperation)
        {
            InventoryLocks.Acquire(connection, $"Inventory:Operation:{newOperation:D}", context.Localizer);
            if (connection.Query<int>("""
                    SELECT 1 FROM dbo.StockCountAudit WHERE OperationId = @newOperation
                    UNION ALL SELECT 1 FROM dbo.InventoryOperation WHERE OperationId = @newOperation;
                    """, new { newOperation }).Any())
                throw ReplayConflict();
        }

        var nextState = NextState(action);
        var result = new StockCountResult(id, revision + 1, nextState, operationId);
        InventoryWrites.Atomic(connection, "StockCountChange", () =>
        {
            var currency = count.ConfirmedCurrency;
            var varianceDocumentId = count.VarianceDocumentId;
            DateTime? businessDate = null;
            if (action == StockCountAction.Confirm)
                currency = Confirm(uow, connection, count);
            else if (action == StockCountAction.Post)
                (varianceDocumentId, businessDate) = Post(uow, connection, count, operationId.GetValueOrDefault());
            else if (action == StockCountAction.Reverse)
            {
                var variance = new { Id = varianceDocumentId.GetValueOrDefault() };
                var varianceRevision = connection.Query<long>("SELECT Revision FROM dbo.InventoryDocument WHERE Id = @Id;", variance).Single();
                documents.Reverse(uow, variance.Id, varianceRevision, operationId.GetValueOrDefault(), reason!);
                businessDate = OperationBusinessDate(connection, operationId.GetValueOrDefault());
            }

            Audit(connection, result, action.ToString(), revision, varianceDocumentId, businessDate, reason);
            if (connection.Execute("""
                    UPDATE dbo.StockCount SET State = @NextState, Revision = Revision + 1,
                        ConfirmedCurrency = @currency, VarianceDocumentId = @varianceDocumentId
                    WHERE Id = @id AND Revision = @revision AND State = @State;
                    """, new { id, revision, count.State, NextState = (byte)nextState, currency, varianceDocumentId }) != 1)
                throw RevisionConflict();
        });
        return result;
    }

    public string Inspect(IUnitOfWork uow, long id, long revision, StockCountAction action, Guid operationId, string? reason = null)
    {
        if (action is not (StockCountAction.Post or StockCountAction.Reverse))
            throw Invalid();
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var count = LockCount(uow, connection, id, Permission(action), shared: true);
        reason = ValidateCommand(action, operationId, reason);
        var binding = ReadBinding(connection, id, revision, operationId);
        if (binding is not null)
            return binding.Matches(revision, action, operationId, reason) ? "Committed" : "Conflicted";
        return count.Revision == revision && revision < long.MaxValue && Available(count, action) ? "Unknown" : "Conflicted";
    }

    internal void LockAuthorized(IUnitOfWork uow, long id, string permission) =>
        _ = LockCount(uow, BusinessUnitOfWork.RequireActiveConnection(uow), id, permission, shared: true);

    private StoredCount LockCount(IUnitOfWork uow, IDbConnection connection, long id, string permission, bool shared = false,
        bool lockVariance = false, int? replacementWarehouseId = null)
    {
        context.Permissions.ValidatePermission(permission, context.Localizer);
        if (id <= 0)
            throw Invalid();
        InventoryLocks.Acquire(connection, LifecycleResource(id), context.Localizer, shared);
        var count = connection.Query<StoredCount>("""
            SELECT Id, WarehouseId, DocumentDate, State, Revision, ConfirmedCurrency, VarianceDocumentId
            FROM dbo.StockCount WHERE Id = @id;
            """, new { id }).SingleOrDefault() ?? throw Error(nameof(InventoryDocumentTexts.InventoryDocumentNotFound),
                InventoryDocumentTexts.InventoryDocumentNotFound);
        if (lockVariance && count.VarianceDocumentId is long varianceId)
            InventoryLocks.Acquire(connection, InventoryDocuments.LifecycleResource(varianceId), context.Localizer);
        scope.RequireForWrite(uow, permission, count.WarehouseId, replacementWarehouseId ?? count.WarehouseId);
        return count;
    }

    private string Confirm(IUnitOfWork uow, IDbConnection connection, StoredCount count)
    {
        var lines = ReadLines(connection, count.Id);
        var (company, _) = LockStock(connection, count.WarehouseId, lines);
        var valuation = new InventoryValuation(context.Localizer);
        foreach (var line in lines)
        {
            var snapshot = ProductUnitSnapshots.CaptureCount(uow, line.ProductId, line.UnitMeasureId, line.CountedQuantity, context.Localizer);
            var stock = ReadStock(connection, count.WarehouseId, line.ProductId);
            if (stock.Quantity < 0m)
                throw Error(nameof(StockCountTexts.StockCountDeficit), StockCountTexts.StockCountDeficit);
            if (stock.Value is null && stock.Quantity != 0m)
                throw Error(nameof(InventoryValuationTexts.InventoryUnvaluedStock), InventoryValuationTexts.InventoryUnvaluedStock);
            var variance = snapshot.BaseQuantity - stock.Quantity;
            var value = stock.Value.GetValueOrDefault();
            decimal? acquisition = variance > 0
                ? valuation.CountAcquisitionAmount(variance, stock.Quantity, value, line.BaseUnitCost)
                : null;
            if (connection.Execute("""
                    UPDATE dbo.StockCountLine SET SnapshotBaseUnitMeasureId = @BaseUnitMeasureId,
                        SnapshotFactor = @ConversionFactor, SnapshotBaseQuantity = @BaseQuantity,
                        SnapshotOnHandQuantity = @Quantity, SnapshotInventoryValue = @value,
                        SnapshotLedgerId = @LedgerId, SnapshotAcquisitionAmount = @acquisition
                    WHERE CountId = @Id AND LineId = @LineId;
                    """, new { count.Id, line.LineId, snapshot.BaseUnitMeasureId, snapshot.ConversionFactor, snapshot.BaseQuantity,
                        stock.Quantity, value, stock.LedgerId, acquisition }) != 1)
                throw RevisionConflict();
        }
        return company.BaseCurrency;
    }

    private (long? VarianceDocumentId, DateTime BusinessDate) Post(IUnitOfWork uow, IDbConnection connection, StoredCount count,
        Guid operationId)
    {
        var lines = ReadLines(connection, count.Id);
        NegativeStockPolicy.LockForPosting(connection, [count.WarehouseId], context.Localizer);
        var (company, products) = LockStock(connection, count.WarehouseId, lines);
        if (count.ConfirmedCurrency != company.BaseCurrency)
            throw Error(nameof(InventoryTexts.InventoryCurrencyMismatch), InventoryTexts.InventoryCurrencyMismatch);

        var valuation = new InventoryValuation(context.Localizer);
        var movements = new List<QuantityMovement>(lines.Length);
        foreach (var line in lines)
        {
            if (line.SnapshotBaseUnitMeasureId is not int baseUnit || line.SnapshotBaseQuantity is not decimal counted ||
                line.SnapshotOnHandQuantity is not decimal onHand || line.SnapshotInventoryValue is not decimal value ||
                line.SnapshotLedgerId is not long ledgerId)
                throw Error(nameof(InventoryDocumentTexts.InventoryDocumentSnapshotMissing), InventoryDocumentTexts.InventoryDocumentSnapshotMissing);
            var current = ReadStock(connection, count.WarehouseId, line.ProductId);
            var currentValue = current.Quantity == 0m ? current.Value.GetValueOrDefault() : current.Value;
            if (products[line.ProductId] != baseUnit || current.Quantity != onHand || currentValue != value || current.LedgerId != ledgerId)
                throw Error(nameof(StockCountTexts.StockCountSnapshotStale), StockCountTexts.StockCountSnapshotStale);

            var variance = counted - onHand;
            if (variance != 0m)
            {
                var descriptiveCost = variance > 0m ? valuation.CountAcquisitionUnitCost(onHand, value, line.BaseUnitCost) : (decimal?)null;
                movements.Add(new(line.LineId, count.WarehouseId, line.ProductId, baseUnit, variance, AcquisitionUnitCost: descriptiveCost)
                    { AcquisitionAmount = line.SnapshotAcquisitionAmount });
            }
        }
        if (movements.Count == 0)
            return (null, InventoryMasterData.GetPostingTime(company.BusinessTimeZone, clock).BusinessDate);

        var result = documents.PostStockCountVariance(uow, DateOnly.FromDateTime(count.DocumentDate), company.BaseCurrency, movements, operationId);
        return (result.Id, OperationBusinessDate(connection, operationId));
    }

    private (InventoryMasterData.CompanyIdentity Company, Dictionary<int, int> Products) LockStock(IDbConnection connection,
        int warehouseId, StoredLine[] lines)
    {
        var productIds = lines.Select(line => line.ProductId).Order().ToArray();
        var company = InventoryMasterData.LockCompany(connection);
        var products = new Dictionary<int, int>(productIds.Length);
        foreach (var productId in productIds)
        {
            if (InventoryMasterData.LockProduct(connection, productId) is not { Physical: true } product)
                throw Error(nameof(InventoryTexts.ProductNotPhysical), InventoryTexts.ProductNotPhysical);
            products.Add(productId, product.BaseUnitMeasureId);
        }
        // All counted keys are locked, including keys without a balance row or without a variance.
        foreach (var productId in productIds)
            InventoryLocks.Acquire(connection, FormattableString.Invariant($"Inventory:Balance:{warehouseId}:{productId}"), context.Localizer);
        return (company, products);
    }

    private static StockPosition ReadStock(IDbConnection connection, int warehouseId, int productId)
    {
        var balance = connection.Query<StockBalance>("""
            SELECT OnHandQuantity, InventoryValue FROM dbo.InventoryBalance WHERE WarehouseId = @warehouseId AND ProductId = @productId;
            """, new { warehouseId, productId }).SingleOrDefault();
        var latest = connection.Query<long>("""
            SELECT TOP (1) Id FROM dbo.InventoryLedger WHERE WarehouseId = @warehouseId AND ProductId = @productId ORDER BY Id DESC;
            """, new { warehouseId, productId }).SingleOrDefault();
        return new(balance?.OnHandQuantity ?? 0m, balance?.InventoryValue, latest);
    }

    private StoredLine[] ReadLines(IDbConnection connection, long id)
    {
        var lines = connection.Query<StoredLine>("""
            SELECT LineId, ProductId, UnitMeasureId, CountedQuantity, BaseUnitCost, SnapshotBaseUnitMeasureId, SnapshotBaseQuantity,
                SnapshotOnHandQuantity, SnapshotInventoryValue, SnapshotLedgerId, SnapshotAcquisitionAmount
            FROM dbo.StockCountLine WHERE CountId = @id ORDER BY ProductId;
            """, new { id }).ToArray();
        return lines.Length > 0 ? lines : throw Invalid();
    }

    private static void InsertLines(IDbConnection connection, long countId, StockCountDraftLine[] lines)
    {
        for (var index = 0; index < lines.Length; index++)
        {
            var line = lines[index];
            connection.Execute("""
                INSERT dbo.StockCountLine (CountId, LineId, ProductId, UnitMeasureId, CountedQuantity, BaseUnitCost)
                VALUES (@countId, @LineId, @ProductId, @UnitMeasureId, @CountedQuantity, @BaseUnitCost);
                """, new { countId, LineId = index + 1L, line.ProductId, line.UnitMeasureId, line.CountedQuantity, line.BaseUnitCost });
        }
    }

    private void LockDraftReferences(IDbConnection connection, StockCountDraftLine[] lines, long? countId)
    {
        var productIds = lines.Select(line => line.ProductId);
        if (countId.HasValue)
            productIds = productIds.Concat(connection.Query<int>(
                "SELECT ProductId FROM dbo.StockCountLine WHERE CountId = @countId;", new { countId }));
        // Product edits inspect count lines while holding the product lock.
        foreach (var productId in productIds.Distinct().Order())
            if (InventoryMasterData.LockProduct(connection, productId) is null)
                throw Invalid();
        foreach (var unitId in lines.Select(line => line.UnitMeasureId).Distinct())
            if (!connection.Query<int>("SELECT 1 FROM dbo.UnitMeasure WHERE Id = @unitId;", new { unitId }).Any())
                throw Invalid();
    }

    private void Audit(IDbConnection connection, StockCountResult result, string action, long? inputRevision,
        long? varianceDocumentId = null, DateTime? businessDate = null, string? reversalReason = null)
    {
        var actor = int.Parse(context.User!.GetIdentifier()!, NumberStyles.None, CultureInfo.InvariantCulture);
        var utc = (clock ?? TimeProvider.System).GetUtcNow().ToUniversalTime();
        connection.Execute("""
            INSERT dbo.StockCountAudit (CountId, Revision, InputRevision, Action, ResultingState, ActorUserId,
                OccurredAtUtc, OperationId, ReversalReason, BusinessDate, VarianceDocumentId)
            VALUES (@Id, @Revision, @inputRevision, @action, @ResultingState, @actor, CAST(@utc AS datetime2(7)),
                @OperationId, @reversalReason, @businessDate, @varianceDocumentId);
            """, new { result.Id, result.Revision, inputRevision, action, ResultingState = (byte)result.State,
                actor, utc, result.OperationId, reversalReason, businessDate, varianceDocumentId });
    }

    private static DateTime OperationBusinessDate(IDbConnection connection, Guid operationId) => connection.Query<DateTime>("""
        SELECT BusinessDate FROM dbo.InventoryOperation WHERE OperationId = @operationId;
        """, new { operationId }).Single();

    private static Binding? ReadBinding(IDbConnection connection, long id, long revision, Guid operationId) => connection.Query<Binding>("""
        SELECT TOP (1) Revision, InputRevision, Action, ResultingState, OperationId, ReversalReason
        FROM dbo.StockCountAudit
        WHERE CountId = @id AND OperationId IS NOT NULL AND (OperationId = @operationId OR InputRevision = @revision)
        ORDER BY CASE WHEN OperationId = @operationId THEN 0 ELSE 1 END;
        """, new { id, revision, operationId }).SingleOrDefault();

    private string? ValidateCommand(StockCountAction action, Guid? operationId, string? reason)
    {
        var stockAction = action is StockCountAction.Post or StockCountAction.Reverse;
        if (stockAction != operationId.HasValue || operationId == Guid.Empty || (action != StockCountAction.Reverse && reason is not null))
            throw Invalid();
        if (action == StockCountAction.Reverse)
        {
            reason = reason?.Trim();
            if (reason is not { Length: > 0 and <= 250 } || reason.Any(char.IsControl))
                throw Error(nameof(InventoryReversalTexts.InventoryReversalConflict), InventoryReversalTexts.InventoryReversalConflict);
        }
        return reason;
    }

    private static bool Available(StoredCount count, StockCountAction action) => (count.Status, action) switch
    {
        (InventoryDocumentState.Draft, StockCountAction.Confirm or StockCountAction.Cancel) => true,
        (InventoryDocumentState.Confirmed, StockCountAction.Post or StockCountAction.Cancel) => true,
        (InventoryDocumentState.Posted, StockCountAction.Reverse) => count.VarianceDocumentId.HasValue,
        _ => false
    };

    private InventoryDocumentState NextState(StockCountAction action) => action switch
    {
        StockCountAction.Confirm => InventoryDocumentState.Confirmed,
        StockCountAction.Cancel => InventoryDocumentState.Cancelled,
        StockCountAction.Post => InventoryDocumentState.Posted,
        StockCountAction.Reverse => InventoryDocumentState.Reversed,
        _ => throw Invalid()
    };

    private string Permission(StockCountAction action) => action switch
    {
        StockCountAction.Confirm => WarehousePermissionKeys.Confirm,
        StockCountAction.Cancel => WarehousePermissionKeys.Cancel,
        StockCountAction.Post => WarehousePermissionKeys.Post,
        StockCountAction.Reverse => WarehousePermissionKeys.Reverse,
        _ => throw Invalid()
    };

    private void RequireRevision(StoredCount count, long revision)
    {
        if (count.Revision != revision || revision == long.MaxValue)
            throw RevisionConflict();
    }

    private static bool ValidQuantityOrCost(decimal value) => value is >= 0m and <= MaxQuantityOrCost && decimal.Round(value, 6) == value;
    private static string LifecycleResource(long id) => FormattableString.Invariant($"Inventory:StockCount:{id}");
    private ValidationError Invalid() => Error(nameof(InventoryDocumentTexts.InvalidInventoryDocument), InventoryDocumentTexts.InvalidInventoryDocument);
    private ValidationError RevisionConflict() => Error(nameof(InventoryDocumentTexts.InventoryDocumentRevisionConflict),
        InventoryDocumentTexts.InventoryDocumentRevisionConflict);
    private ValidationError TransitionInvalid() => Error(nameof(InventoryDocumentTexts.InventoryDocumentTransitionInvalid),
        InventoryDocumentTexts.InventoryDocumentTransitionInvalid);
    private ValidationError ReplayConflict() => Error(nameof(InventoryTexts.InventoryReplayConflict), InventoryTexts.InventoryReplayConflict);
    private ValidationError Error(string code, LocalText text) => new(code, text.ToString(context.Localizer));

    private sealed record StoredCount(long Id, int WarehouseId, DateTime DocumentDate, byte State, long Revision,
        string? ConfirmedCurrency, long? VarianceDocumentId)
    {
        public InventoryDocumentState Status => (InventoryDocumentState)State;
    }

    private sealed record StoredLine(long LineId, int ProductId, int UnitMeasureId, decimal CountedQuantity, decimal? BaseUnitCost,
        int? SnapshotBaseUnitMeasureId, decimal? SnapshotBaseQuantity, decimal? SnapshotOnHandQuantity, decimal? SnapshotInventoryValue,
        long? SnapshotLedgerId, decimal? SnapshotAcquisitionAmount);

    private sealed record StockBalance(decimal OnHandQuantity, decimal? InventoryValue);
    private sealed record StockPosition(decimal Quantity, decimal? Value, long LedgerId);

    private sealed record Binding(long Revision, long InputRevision, string Action, byte ResultingState, Guid OperationId, string? ReversalReason)
    {
        public bool Matches(long revision, StockCountAction action, Guid operationId, string? reason) =>
            InputRevision == revision && Action == action.ToString() && OperationId == operationId &&
            string.Equals(ReversalReason, reason, StringComparison.Ordinal);
    }
}

[NestedLocalTexts(Prefix = "WHMS.StockCounts.")]
internal static class StockCountTexts
{
    public static readonly LocalText StockCountSnapshotStale = "Stock changed after confirmation. Recount and confirm a new document.";
    public static readonly LocalText StockCountDeficit = "Resolve the open deficit before confirming this stock count.";
    public static readonly LocalText StockCountNoVariance = "A count with no stock variance cannot be reversed.";
}
