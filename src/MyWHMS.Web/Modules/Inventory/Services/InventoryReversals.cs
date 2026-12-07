using System.Data;
using MyWHMS.Common;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Inventory;

/// <summary>Writes a whole-operation compensation while the caller holds the source document lock.</summary>
internal sealed class InventoryReversals(IRequestContext context, TimeProvider? clock = null)
{
    internal const string DocumentType = "InventoryReversal";

    internal QuantityPostResult Reverse(IUnitOfWork unitOfWork, Guid originalOperationId, Guid reversalOperationId,
        long documentId, string reason)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(unitOfWork);
        context.Permissions.ValidatePermission(WarehousePermissionKeys.Reverse, context.Localizer);
        reason = reason?.Trim()!;
        if (originalOperationId == Guid.Empty || reversalOperationId == Guid.Empty || originalOperationId == reversalOperationId ||
            documentId <= 0 || reason is not { Length: > 0 and <= 250 } || reason.Any(char.IsControl))
            throw Conflict();

        var movements = ReadOriginal(connection, originalOperationId, documentId);
        if (movements.Length == 0 || movements.Any(line => line.ValueDelta is null || line.UnitCost is null))
            throw Conflict();

        new WarehouseScope(context).RequireForWrite(unitOfWork, WarehousePermissionKeys.Reverse,
            movements.Select(line => line.WarehouseId).ToArray());
        InventoryOperationIdentity.Lock(connection, reversalOperationId, context.Localizer);
        InventoryOperationIdentity.RejectAuditOnlyBinding(connection, reversalOperationId, context.Localizer);
        InventoryLocks.Acquire(connection, $"Inventory:Reversal:{originalOperationId:D}", context.Localizer);
        var existing = connection.Query<StoredReversal>("""
            SELECT OperationId, ReversesOperationId, DocumentId, ReversalReason FROM dbo.InventoryOperation
            WHERE OperationId = @reversalOperationId
            UNION
            SELECT OperationId, ReversesOperationId, DocumentId, ReversalReason FROM dbo.InventoryOperation
            WHERE ReversesOperationId = @originalOperationId;
            """, new { reversalOperationId, originalOperationId }).ToArray();
        if (existing.Length > 0)
        {
            if (existing.Length != 1 || existing[0] != new StoredReversal(reversalOperationId, originalOperationId, documentId, reason))
                throw Conflict();
            return new(reversalOperationId, Replayed: true);
        }

        if (connection.Query<int>("""
                SELECT TOP (1) 1 FROM dbo.InventoryDocument AS dependent WHERE DependsOnDocumentId = @documentId
                    AND (State = 3 OR (State <= 2 AND (DocumentType = 'TransferIn' OR EXISTS (
                        SELECT 1 FROM dbo.CommercialReturn AS commercial WHERE commercial.DocumentId = dependent.Id))));
                """, new { documentId }).Any())
            throw Error(nameof(InventoryReversalTexts.InventoryReversalHasDependents), InventoryReversalTexts.InventoryReversalHasDependents);

        foreach (var orderId in movements.Select(line => line.ReservationOrderId).OfType<long>().Distinct().Order())
            InventoryLocks.Acquire(connection, InventoryReservations.OrderResource(orderId), context.Localizer);

        var company = InventoryMasterData.LockCompany(connection);
        foreach (var productId in movements.Select(line => line.ProductId).Distinct().Order())
            _ = InventoryMasterData.LockProduct(connection, productId);

        var groups = movements.GroupBy(line => (line.WarehouseId, line.ProductId))
            .OrderBy(group => group.Key.WarehouseId).ThenBy(group => group.Key.ProductId).ToArray();
        foreach (var group in groups)
            InventoryLocks.Acquire(connection,
                FormattableString.Invariant($"Inventory:Balance:{group.Key.WarehouseId}:{group.Key.ProductId}"), context.Localizer);

        ValidateLedgerDependencies(connection, originalOperationId);
        var restorations = new Dictionary<ReservationUse, decimal>();
        var balances = groups.Select(group => PlanBalance(connection, originalOperationId, group.Key.WarehouseId,
            group.Key.ProductId, group.ToArray(), restorations)).ToArray();
        var (postedAtUtc, businessDate) = InventoryMasterData.GetPostingTime(company.BusinessTimeZone, clock);
        Persist(connection, originalOperationId, reversalOperationId, documentId, reason, company.BaseCurrency,
            postedAtUtc, businessDate, movements, balances, restorations);
        return new(reversalOperationId, Replayed: false);
    }

    private static OriginalLine[] ReadOriginal(IDbConnection connection, Guid originalOperationId, long documentId) =>
        connection.Query<OriginalLine>("""
            SELECT ledger.Id, ledger.LineId, ledger.WarehouseId, ledger.ProductId, ledger.BaseUnitMeasureId, ledger.QuantityDelta,
                ledger.ValueDelta, ledger.UnitCost, ledger.PriorBasisQuantity, ledger.PriorBasisValue,
                ledger.ReservationOrderId, ledger.ReservationLineId
            FROM dbo.InventoryDocument AS document
            JOIN dbo.InventoryOperation AS operation ON operation.OperationId = document.PostedOperationId
            JOIN dbo.InventoryLedger AS ledger ON ledger.OperationId = operation.OperationId
            WHERE document.Id = @documentId AND operation.OperationId = @originalOperationId AND operation.ReversesOperationId IS NULL
            ORDER BY ledger.Id;
            """, new { originalOperationId, documentId }).ToArray();

    private void ValidateLedgerDependencies(IDbConnection connection, Guid originalOperationId)
    {
        if (connection.Query<int>("""
                SELECT TOP (1) 1 FROM dbo.InventoryLedger AS original
                JOIN dbo.InventoryLedger AS child ON child.OriginalLedgerId = original.Id
                WHERE original.OperationId = @originalOperationId AND NOT EXISTS (
                    SELECT 1 FROM dbo.InventoryOperation AS reversal WHERE reversal.ReversesOperationId = child.OperationId);
                """, new { originalOperationId }).Any())
            throw Error(nameof(InventoryReversalTexts.InventoryReversalHasDependents), InventoryReversalTexts.InventoryReversalHasDependents);

        if (connection.Query<int>("""
                SELECT TOP (1) 1 FROM dbo.InventoryLedger AS original
                JOIN dbo.InventoryValueAdjustment AS settlement ON settlement.ReceiptLedgerId = original.Id
                WHERE original.OperationId = @originalOperationId;
                """, new { originalOperationId }).Any())
            throw WouldCreateDeficit();
    }

    private BalanceRestoration PlanBalance(IDbConnection connection, Guid originalOperationId, int warehouseId, int productId,
        OriginalLine[] lines, Dictionary<ReservationUse, decimal> restorations)
    {
        var latest = connection.Query<Guid?>("""
            SELECT TOP (1) ledger.OperationId FROM dbo.InventoryLedger AS ledger
            JOIN dbo.InventoryOperation AS operation ON operation.OperationId = ledger.OperationId
            WHERE ledger.WarehouseId = @warehouseId AND ledger.ProductId = @productId AND operation.ReversesOperationId IS NULL
                AND NOT EXISTS (SELECT 1 FROM dbo.InventoryOperation AS reversal WHERE reversal.ReversesOperationId = operation.OperationId)
            ORDER BY ledger.Id DESC;
            """, new { warehouseId, productId }).SingleOrDefault();
        if (latest != originalOperationId)
            throw Error(nameof(InventoryReversalTexts.InventoryReversalNotLatest), InventoryReversalTexts.InventoryReversalNotLatest);

        var stock = connection.Query<StockBalance>("""
            SELECT OnHandQuantity, ReservedQuantity, InventoryValue FROM dbo.InventoryBalance
            WHERE WarehouseId = @warehouseId AND ProductId = @productId;
            """, new { warehouseId, productId }).SingleOrDefault();
        if (stock?.InventoryValue is not decimal currentValue)
            throw Conflict();

        var quantity = stock.OnHandQuantity - lines.Sum(line => line.QuantityDelta);
        var value = currentValue - lines.Sum(line => line.ValueDelta!.Value);
        if (quantity < 0)
            throw WouldCreateDeficit();
        if (value < 0 || (quantity == 0 && value != 0))
            throw Conflict();

        var reserved = stock.ReservedQuantity;
        foreach (var line in lines.Where(line => line.ReservationOrderId.HasValue))
        {
            var use = new ReservationUse(line.ReservationOrderId!.Value, line.ReservationLineId!.Value);
            var allocation = connection.Query<ReservationState>("""
                SELECT reservation.WarehouseId, reservation.ProductId, reservation.BaseUnitMeasureId, reservation.OriginalQuantity,
                    reservation.RemainingQuantity, reservation.ReleasedQuantity, salesOrder.ReleaseAction
                FROM dbo.InventoryReservation AS reservation
                JOIN dbo.InventoryReservationOrder AS salesOrder ON salesOrder.OrderId = reservation.OrderId
                WHERE reservation.OrderId = @OrderId AND reservation.LineId = @LineId;
                """, use).SingleOrDefault();
            if (allocation is null || allocation.ReleaseAction.HasValue || allocation.WarehouseId != warehouseId ||
                allocation.ProductId != productId || allocation.BaseUnitMeasureId != line.BaseUnitMeasureId)
                throw ReservationClosed();

            var remaining = restorations.GetValueOrDefault(use, allocation.RemainingQuantity) - line.QuantityDelta;
            if (remaining > allocation.OriginalQuantity - allocation.ReleasedQuantity)
                throw ReservationClosed();

            reserved -= line.QuantityDelta;
            restorations[use] = remaining;
        }

        if (reserved > quantity)
            throw Error(nameof(InventoryTexts.ReservedStockProtected), InventoryTexts.ReservedStockProtected);
        return new(warehouseId, productId, quantity, reserved, value, lines[0].PriorBasisQuantity, lines[0].PriorBasisValue);
    }

    private static void Persist(IDbConnection connection, Guid originalOperationId, Guid reversalOperationId, long documentId,
        string reason, string baseCurrency, DateTimeOffset postedAtUtc, DateTime businessDate, OriginalLine[] movements,
        BalanceRestoration[] balances, Dictionary<ReservationUse, decimal> restorations)
    {
        InventoryWrites.Atomic(connection, "InventoryReversal", () =>
        {
            connection.Execute("""
                INSERT dbo.InventoryOperation (OperationId, SourceNamespace, DocumentType, DocumentId, BusinessDate, BaseCurrency, DocumentDate,
                    PostedAtUtc, ReversesOperationId, ReversalReason)
                VALUES (@reversalOperationId, @sourceNamespace, 'InventoryReversal', @documentId, @businessDate, @baseCurrency, @businessDate,
                    CAST(@postedAtUtc AS datetime2(7)), @originalOperationId, @reason);
                """, new { reversalOperationId, sourceNamespace = (byte)InventoryPostingSource.ManagedDocument,
                    documentId, businessDate, baseCurrency, postedAtUtc, originalOperationId, reason });

            foreach (var original in movements)
            {
                connection.Execute("""
                    INSERT dbo.InventoryLedger (OperationId, LineId, WarehouseId, ProductId, BaseUnitMeasureId, QuantityDelta,
                        ReservationOrderId, ReservationLineId, UnitCost, ValueDelta, ReversesLedgerId)
                    VALUES (@reversalOperationId, @LineId, @WarehouseId, @ProductId, @BaseUnitMeasureId, @quantity,
                        @ReservationOrderId, @ReservationLineId, @UnitCost, @value, @Id);
                    UPDATE dbo.InventoryDeficit SET RemainingQuantity = 0, RemainingValue = 0 WHERE IssueLedgerId = @Id;
                    """, new { reversalOperationId, original.LineId, original.WarehouseId, original.ProductId, original.BaseUnitMeasureId,
                        quantity = -original.QuantityDelta, original.ReservationOrderId, original.ReservationLineId,
                        original.UnitCost, value = -original.ValueDelta!.Value, original.Id });
            }

            foreach (var balance in balances)
                connection.Execute("""
                    UPDATE dbo.InventoryBalance SET OnHandQuantity = @Quantity, ReservedQuantity = @Reserved,
                        InventoryValue = @Value, BasisQuantity = @BasisQuantity, BasisValue = @BasisValue
                    WHERE WarehouseId = @WarehouseId AND ProductId = @ProductId;
                    """, balance);

            foreach (var (use, remaining) in restorations)
                connection.Execute("""
                    UPDATE dbo.InventoryReservation SET RemainingQuantity = @remaining WHERE OrderId = @OrderId AND LineId = @LineId;
                    """, new { use.OrderId, use.LineId, remaining });
        });
    }

    private ValidationError Conflict() =>
        Error(nameof(InventoryReversalTexts.InventoryReversalConflict), InventoryReversalTexts.InventoryReversalConflict);

    private ValidationError WouldCreateDeficit() =>
        Error(nameof(InventoryReversalTexts.InventoryReversalWouldCreateDeficit), InventoryReversalTexts.InventoryReversalWouldCreateDeficit);

    private ValidationError ReservationClosed() =>
        Error(nameof(InventoryReversalTexts.InventoryReversalReservationClosed), InventoryReversalTexts.InventoryReversalReservationClosed);

    private ValidationError Error(string code, LocalText text) => new(code, text.ToString(context.Localizer));

    private sealed record StoredReversal(Guid OperationId, Guid? ReversesOperationId, long DocumentId, string? ReversalReason);
    private sealed record OriginalLine(long Id, long LineId, int WarehouseId, int ProductId, int BaseUnitMeasureId,
        decimal QuantityDelta, decimal? ValueDelta, decimal? UnitCost, decimal? PriorBasisQuantity, decimal? PriorBasisValue,
        long? ReservationOrderId, long? ReservationLineId);
    private sealed record StockBalance(decimal OnHandQuantity, decimal ReservedQuantity, decimal? InventoryValue);
    private sealed record ReservationState(int WarehouseId, int ProductId, int BaseUnitMeasureId,
        decimal OriginalQuantity, decimal RemainingQuantity, decimal ReleasedQuantity, byte? ReleaseAction);
    private sealed record BalanceRestoration(int WarehouseId, int ProductId, decimal Quantity, decimal Reserved, decimal Value,
        decimal? BasisQuantity, decimal? BasisValue);
}

[NestedLocalTexts(Prefix = InventoryTexts.Prefix)]
internal static class InventoryReversalTexts
{
    public static readonly LocalText InventoryReversalConflict = "Provide a valid reversal and reason. A different or invalid reversal cannot replace a committed reversal.";
    public static readonly LocalText InventoryReversalHasDependents = "Reverse effective dependent documents before reversing this document.";
    public static readonly LocalText InventoryReversalNotLatest = "The original is no longer the latest effective valuation on all affected stock.";
    public static readonly LocalText InventoryReversalWouldCreateDeficit = "The reversal would recreate a stock deficit.";
    public static readonly LocalText InventoryReversalReservationClosed = "The originating sales order cannot restore this delivery's reservation.";
}
