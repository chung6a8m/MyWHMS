using System.Data;
using MyWHMS.Common;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Inventory;

public sealed record QuantityPost(Guid OperationId, string DocumentType, long DocumentId,
    DateOnly BusinessDate, IReadOnlyList<QuantityMovement> Movements, string? NegativeAdjustmentReason = null);

public sealed record QuantityMovement(long LineId, int WarehouseId, int ProductId,
    int BaseUnitMeasureId, decimal QuantityDelta, ReservationUse? Reservation = null);

public sealed record ReservationUse(long OrderId, long LineId);

public sealed record QuantityPostResult(Guid OperationId, bool Replayed);

/// <summary>Appends quantity movements and updates their balance in the caller's transaction.</summary>
public sealed class QuantityPosting(IRequestContext context)
{
    private const decimal MaxQuantity = 9999999999999.999999m;

    public QuantityPostResult Post(IUnitOfWork unitOfWork, QuantityPost request)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(unitOfWork);
        ArgumentNullException.ThrowIfNull(request);
        if (request.NegativeAdjustmentReason is { } reason)
            request = request with { NegativeAdjustmentReason = new NegativeStockPolicy(context).NormalizeReason(reason) };
        var movements = request.Movements?.ToArray();
        ValidateRequest(request, movements);
        var orderedLines = movements!.OrderBy(x => x.LineId).ToArray();
        var requestedWarehouses = orderedLines.Select(x => x.WarehouseId).Distinct().ToArray();
        var scope = new WarehouseScope(context);
        scope.RequireForWrite(unitOfWork, WarehousePermissionKeys.Post, requestedWarehouses);

        InventoryLocks.Acquire(connection, $"Inventory:Operation:{request.OperationId:D}", context.Localizer);
        InventoryLocks.Acquire(connection, FormattableString.Invariant($"Inventory:Document:{request.DocumentType}:{request.DocumentId}"),
            context.Localizer);
        if (VerifyReplay(unitOfWork, scope, request, orderedLines, requestedWarehouses))
            return new(request.OperationId, Replayed: true);

        foreach (var orderId in orderedLines.Select(x => x.Reservation?.OrderId).OfType<long>().Distinct().Order())
            InventoryLocks.Acquire(connection, InventoryReservations.OrderResource(orderId), context.Localizer);
        NegativeStockPolicy.LockForPosting(connection, requestedWarehouses, context.Localizer);

        var currency = InventoryMasterData.LockCurrency(connection);
        foreach (var product in orderedLines.GroupBy(x => x.ProductId).OrderBy(x => x.Key))
        {
            var identity = InventoryMasterData.LockProduct(connection, product.Key);
            if (identity is not { Physical: true })
                throw Error(nameof(InventoryTexts.ProductNotPhysical), InventoryTexts.ProductNotPhysical);
            if (product.Any(x => x.BaseUnitMeasureId != identity.BaseUnitMeasureId))
                throw Error(nameof(InventoryTexts.InventoryBaseUnitMismatch), InventoryTexts.InventoryBaseUnitMismatch);
        }

        var allocations = new Dictionary<ReservationUse, Allocation>();
        var balances = CalculateBalances(unitOfWork, request, orderedLines, allocations);
        Persist(connection, request, currency, orderedLines, balances, allocations);
        return new(request.OperationId, Replayed: false);
    }

    private void ValidateRequest(QuantityPost request, QuantityMovement[]? movements)
    {
        if (request.OperationId == Guid.Empty || request.DocumentId <= 0 || request.BusinessDate == default ||
            request.DocumentType is not { Length: > 0 and <= 40 } ||
            request.DocumentType.Any(x => !char.IsAsciiLetterOrDigit(x) && x is not ('-' or '_')) ||
            (request.NegativeAdjustmentReason is not null && request.DocumentType != NegativeStockPolicy.AdjustmentDocumentType) ||
            movements is not { Length: > 0 } || movements.Any(x => x is null || x.LineId <= 0 ||
                x.WarehouseId <= 0 || x.ProductId <= 0 || x.BaseUnitMeasureId <= 0 ||
                x.QuantityDelta is < -MaxQuantity or > MaxQuantity or 0 ||
                decimal.Round(x.QuantityDelta, 6) != x.QuantityDelta ||
                (request.DocumentType == "Delivery") != (x.Reservation is not null) ||
                (x.Reservation is not null && (x.Reservation.OrderId <= 0 || x.Reservation.LineId <= 0 || x.QuantityDelta >= 0)) ||
                (request.DocumentType == NegativeStockPolicy.AdjustmentDocumentType && x.QuantityDelta >= 0)) ||
            movements.Select(x => x.LineId).Distinct().Count() != movements.Length)
        {
            throw Error(nameof(InventoryTexts.InvalidQuantityPost), InventoryTexts.InvalidQuantityPost);
        }
    }

    private bool VerifyReplay(IUnitOfWork unitOfWork, WarehouseScope scope, QuantityPost request,
        QuantityMovement[] orderedLines, int[] requestedWarehouses)
    {
        var connection = unitOfWork.Connection;
        var existing = connection.Query<StoredOperation>("""
            SELECT OperationId, DocumentType, DocumentId, BusinessDate, NegativeAdjustmentReason FROM dbo.InventoryOperation
            WHERE OperationId = @OperationId
            UNION
            SELECT OperationId, DocumentType, DocumentId, BusinessDate, NegativeAdjustmentReason FROM dbo.InventoryOperation
            WHERE DocumentType = CAST(@DocumentType AS varchar(40)) AND DocumentId = @DocumentId;
            """, new { request.OperationId, request.DocumentType, request.DocumentId }).ToArray();
        if (existing.Length == 0)
            return false;

        foreach (var operation in existing)
        {
            var otherWarehouses = connection.Query<int>("""
                SELECT DISTINCT WarehouseId FROM dbo.InventoryLedger WHERE OperationId = @OperationId;
                """, new { operation.OperationId }).Except(requestedWarehouses).ToArray();
            if (otherWarehouses.Length > 0)
                scope.RequireForWrite(unitOfWork, WarehousePermissionKeys.Post, otherWarehouses);
        }

        if (existing.Length != 1 || existing[0] != new StoredOperation(request.OperationId,
                request.DocumentType, request.DocumentId, request.BusinessDate.ToDateTime(TimeOnly.MinValue), request.NegativeAdjustmentReason))
            throw Error(nameof(InventoryTexts.InventoryReplayConflict), InventoryTexts.InventoryReplayConflict);

        var storedLines = connection.Query<StoredMovement>("""
            SELECT LineId, WarehouseId, ProductId, BaseUnitMeasureId, QuantityDelta, ReservationOrderId, ReservationLineId
            FROM dbo.InventoryLedger WHERE OperationId = @OperationId ORDER BY LineId;
            """, new { request.OperationId }).Select(x => x.ToMovement());
        if (!storedLines.SequenceEqual(orderedLines))
            throw Error(nameof(InventoryTexts.InventoryReplayConflict), InventoryTexts.InventoryReplayConflict);
        return true;
    }

    private List<Balance> CalculateBalances(IUnitOfWork unitOfWork, QuantityPost request,
        QuantityMovement[] orderedLines, Dictionary<ReservationUse, Allocation> allocations)
    {
        var connection = unitOfWork.Connection;
        var policy = new NegativeStockPolicy(context);
        var balances = new List<Balance>();
        var groups = orderedLines.GroupBy(x => (x.WarehouseId, x.ProductId))
            .OrderBy(group => group.Key.WarehouseId).ThenBy(group => group.Key.ProductId);
        foreach (var group in groups)
        {
            var key = group.Key;
            // This lock also serializes creation when the balance row does not exist.
            InventoryLocks.Acquire(connection, FormattableString.Invariant($"Inventory:Balance:{key.WarehouseId}:{key.ProductId}"),
                context.Localizer);
            var current = connection.Query<StockQuantities>("""
                SELECT OnHandQuantity, ReservedQuantity FROM dbo.InventoryBalance
                WHERE WarehouseId = @WarehouseId AND ProductId = @ProductId;
                """, new { key.WarehouseId, key.ProductId }).SingleOrDefault();
            var quantity = current?.OnHandQuantity ?? 0m;
            var reserved = current?.ReservedQuantity ?? 0m;
            foreach (var movement in group)
            {
                if (movement.Reservation is { } use)
                {
                    Consume(connection, movement, use, allocations);
                    reserved += movement.QuantityDelta;
                }

                quantity += movement.QuantityDelta;
                if (reserved > 0 && quantity < reserved)
                    throw Error(nameof(InventoryTexts.ReservedStockProtected), InventoryTexts.ReservedStockProtected);
                if (quantity is < -MaxQuantity or > MaxQuantity)
                    throw Error(nameof(InventoryTexts.InventoryQuantityOverflow), InventoryTexts.InventoryQuantityOverflow);
                if (quantity < 0 && movement.QuantityDelta < 0)
                    policy.RequireForDepletion(unitOfWork, key.WarehouseId, key.ProductId, request.DocumentType,
                        request.NegativeAdjustmentReason);
            }
            balances.Add(new(key.WarehouseId, key.ProductId, group.First().BaseUnitMeasureId,
                quantity, reserved, current is not null));
        }
        return balances;
    }

    private void Consume(IDbConnection connection, QuantityMovement movement, ReservationUse use,
        Dictionary<ReservationUse, Allocation> allocations)
    {
        if (!allocations.TryGetValue(use, out var allocation))
        {
            allocation = connection.Query<Allocation>("""
                SELECT reservation.WarehouseId, reservation.ProductId, reservation.BaseUnitMeasureId, reservation.RemainingQuantity
                FROM dbo.InventoryReservation AS reservation
                JOIN dbo.InventoryReservationOrder AS salesOrder ON salesOrder.OrderId = reservation.OrderId
                WHERE reservation.OrderId = @OrderId AND reservation.LineId = @LineId AND salesOrder.ReleaseAction IS NULL;
                """, use).SingleOrDefault();
        }

        if (allocation is null || allocation.WarehouseId != movement.WarehouseId ||
            allocation.ProductId != movement.ProductId || allocation.BaseUnitMeasureId != movement.BaseUnitMeasureId ||
            allocation.RemainingQuantity < -movement.QuantityDelta)
            throw Error(nameof(InventoryTexts.InvalidReservationConsumption), InventoryTexts.InvalidReservationConsumption);

        allocations[use] = allocation with { RemainingQuantity = allocation.RemainingQuantity + movement.QuantityDelta };
    }

    private static void Persist(IDbConnection connection, QuantityPost request, string baseCurrency,
        QuantityMovement[] orderedLines, List<Balance> balances, Dictionary<ReservationUse, Allocation> allocations)
    {
        InventoryWrites.Atomic(connection, "InventoryQuantityPost", () =>
        {
            connection.Execute("""
                INSERT dbo.InventoryOperation
                    (OperationId, DocumentType, DocumentId, BusinessDate, BaseCurrency, NegativeAdjustmentReason)
                VALUES (@OperationId, @DocumentType, @DocumentId, @BusinessDate, @baseCurrency, @NegativeAdjustmentReason);
                """, new { request.OperationId, request.DocumentType, request.DocumentId,
                    BusinessDate = request.BusinessDate.ToDateTime(TimeOnly.MinValue), baseCurrency, request.NegativeAdjustmentReason });

            foreach (var movement in orderedLines)
            {
                connection.Execute("""
                    INSERT dbo.InventoryLedger (OperationId, LineId, WarehouseId, ProductId, BaseUnitMeasureId,
                        QuantityDelta, ReservationOrderId, ReservationLineId)
                    VALUES (@OperationId, @LineId, @WarehouseId, @ProductId, @BaseUnitMeasureId,
                        @QuantityDelta, @ReservationOrderId, @ReservationLineId);
                    """, new { request.OperationId, movement.LineId, movement.WarehouseId, movement.ProductId,
                        movement.BaseUnitMeasureId, movement.QuantityDelta, ReservationOrderId = movement.Reservation?.OrderId,
                        ReservationLineId = movement.Reservation?.LineId });
            }

            foreach (var balance in balances)
            {
                var sql = balance.Exists
                    ? """
                        UPDATE dbo.InventoryBalance SET OnHandQuantity = @Quantity, ReservedQuantity = @Reserved
                        WHERE WarehouseId = @WarehouseId AND ProductId = @ProductId;
                        """
                    : """
                        INSERT dbo.InventoryBalance (WarehouseId, ProductId, BaseUnitMeasureId, OnHandQuantity, ReservedQuantity)
                        VALUES (@WarehouseId, @ProductId, @BaseUnitMeasureId, @Quantity, @Reserved);
                        """;
                connection.Execute(sql, balance);
            }
            foreach (var (use, allocation) in allocations)
            {
                connection.Execute("""
                    UPDATE dbo.InventoryReservation SET RemainingQuantity = @RemainingQuantity
                    WHERE OrderId = @OrderId AND LineId = @LineId;
                    """, new { use.OrderId, use.LineId, allocation.RemainingQuantity });
            }
        });
    }

    private ValidationError Error(string code, LocalText text) => new(code, text.ToString(context.Localizer));

    private sealed record StoredOperation(Guid OperationId, string DocumentType, long DocumentId,
        DateTime BusinessDate, string? NegativeAdjustmentReason);

    private sealed record StoredMovement(long LineId, int WarehouseId, int ProductId, int BaseUnitMeasureId,
        decimal QuantityDelta, long? ReservationOrderId, long? ReservationLineId)
    {
        public QuantityMovement ToMovement() => new(LineId, WarehouseId, ProductId, BaseUnitMeasureId, QuantityDelta,
            ReservationOrderId is { } orderId ? new ReservationUse(orderId, ReservationLineId!.Value) : null);
    }

    private sealed record StockQuantities(decimal OnHandQuantity, decimal ReservedQuantity);

    private sealed record Allocation(int WarehouseId, int ProductId, int BaseUnitMeasureId, decimal RemainingQuantity);

    private sealed record Balance(int WarehouseId, int ProductId, int BaseUnitMeasureId, decimal Quantity, decimal Reserved, bool Exists);
}

[NestedLocalTexts(Prefix = Prefix)]
internal static class InventoryTexts
{
    public const string Prefix = "WHMS.Inventory.";
    public static readonly LocalText InvalidQuantityPost = "Provide a valid inventory operation and exact, nonzero movement quantities.";
    public static readonly LocalText ProductNotPhysical = "Only an existing physical product can be posted to inventory.";
    public static readonly LocalText InventoryBaseUnitMismatch = "The movement must use the product's current base unit of measure.";
    public static readonly LocalText InventoryQuantityOverflow = "The resulting balance exceeds the supported quantity range.";
    public static readonly LocalText InsufficientOnHand = "The movement exceeds the on-hand quantity.";
    public static readonly LocalText InventoryReplayConflict = "The operation or source document was already posted with different details.";
    public static readonly LocalText InventoryBusy = "Inventory is busy. Retry the operation with the same identifier.";
    public static readonly LocalText InventoryBaseUnitLocked = "Inventory history fixes this product's base unit of measure.";
    public static readonly LocalText InventoryPhysicalLocked = "Inventory history fixes this product's physical eligibility.";
    public static readonly LocalText InventoryCurrencyLocked = "Inventory history fixes the company's base currency.";
    public static readonly LocalText ReservedStockProtected = "The movement would consume stock reserved for another sales order line.";
    public static readonly LocalText InvalidReservationConsumption = "Delivery must consume an active reservation for the same stock and quantity.";
}
