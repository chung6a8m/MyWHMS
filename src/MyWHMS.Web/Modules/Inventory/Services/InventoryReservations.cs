using System.Data;
using MyWHMS.Common;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Inventory;

public sealed record ReservationLine(long LineId, int WarehouseId, int ProductId, int BaseUnitMeasureId,
    decimal Quantity);

public sealed record ReservationResult(bool Replayed);

public enum ReservationRelease : byte
{
    Cancel = 1,
    Close = 2
}

/// <summary>Confirms and releases sales order allocations in the caller's active transaction.</summary>
public sealed class InventoryReservations(IRequestContext context)
{
    private const decimal MaxQuantity = 9999999999999.999999m;

    public ReservationResult Confirm(IUnitOfWork unitOfWork, long orderId, IReadOnlyList<ReservationLine> lines) =>
        Confirm(unitOfWork, orderId, salesOrderId: null, lines);

    internal ReservationResult ConfirmSalesOrder(IUnitOfWork unitOfWork, long salesOrderId, long orderId, IReadOnlyList<ReservationLine> lines) =>
        Confirm(unitOfWork, orderId, salesOrderId, lines);

    private ReservationResult Confirm(IUnitOfWork unitOfWork, long orderId, long? salesOrderId, IReadOnlyList<ReservationLine> lines)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(unitOfWork);
        var requested = lines?.ToArray();
        if (orderId <= 0 || requested is not { Length: > 0 } ||
            requested.Any(line => line is null || line.LineId <= 0 || line.WarehouseId <= 0 ||
                line.ProductId <= 0 || line.BaseUnitMeasureId <= 0 || line.Quantity is <= 0 or > MaxQuantity ||
                decimal.Round(line.Quantity, 6) != line.Quantity) ||
            requested.Select(line => line.LineId).Distinct().Count() != requested.Length)
            throw Error(nameof(ReservationTexts.InvalidReservation), ReservationTexts.InvalidReservation);

        var scope = new WarehouseScope(context);
        var warehouses = requested.Select(line => line.WarehouseId).Distinct().ToArray();
        scope.RequireForWrite(unitOfWork, WarehousePermissionKeys.Confirm, warehouses);
        InventoryLocks.Acquire(connection, OrderResource(orderId), context.Localizer);
        RequireOwner(connection, orderId, salesOrderId);

        if (ReadOrder(connection, orderId) is not null)
        {
            var stored = ReadLines(connection, orderId);
            var otherWarehouses = stored.Select(line => line.WarehouseId).Except(warehouses).ToArray();
            if (otherWarehouses.Length > 0)
                scope.RequireForWrite(unitOfWork, WarehousePermissionKeys.Confirm, otherWarehouses);

            if (!stored.Select(line => line.Original()).SequenceEqual(requested.OrderBy(line => line.LineId)))
                throw Conflict();
            return new(Replayed: true);
        }

        ValidateProducts(connection, requested);
        var totals = Aggregate(requested.Select(line => (line.WarehouseId, line.ProductId, line.Quantity)));
        foreach (var total in totals)
        {
            LockBalance(connection, total);
            var stock = connection.Query<StockQuantities>("""
                SELECT OnHandQuantity, ReservedQuantity FROM dbo.InventoryBalance
                WHERE WarehouseId = @WarehouseId AND ProductId = @ProductId;
                """, total).SingleOrDefault();
            if (stock is null || stock.OnHandQuantity - stock.ReservedQuantity < total.Quantity)
                throw Error(nameof(ReservationTexts.InsufficientAvailableStock), ReservationTexts.InsufficientAvailableStock);
        }

        InventoryWrites.Atomic(connection, "InventoryReservationConfirm", () =>
        {
            connection.Execute("INSERT dbo.InventoryReservationOrder (OrderId) VALUES (@orderId);", new { orderId });
            foreach (var line in requested)
            {
                connection.Execute("""
                    INSERT dbo.InventoryReservation (OrderId, LineId, WarehouseId, ProductId, BaseUnitMeasureId,
                        OriginalQuantity, RemainingQuantity)
                    VALUES (@orderId, @LineId, @WarehouseId, @ProductId, @BaseUnitMeasureId, @Quantity, @Quantity);
                    """, new { orderId, line.LineId, line.WarehouseId, line.ProductId, line.BaseUnitMeasureId, line.Quantity });
            }
            ApplyTotals(connection, totals);
        });
        return new(Replayed: false);
    }

    public ReservationResult Release(IUnitOfWork unitOfWork, long orderId, ReservationRelease action) =>
        Release(unitOfWork, orderId, salesOrderId: null, action);

    internal ReservationResult ReleaseSalesOrder(IUnitOfWork unitOfWork, long salesOrderId, long orderId, ReservationRelease action) =>
        Release(unitOfWork, orderId, salesOrderId, action);

    private ReservationResult Release(IUnitOfWork unitOfWork, long orderId, long? salesOrderId, ReservationRelease action)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(unitOfWork);
        if (orderId <= 0 || action is not (ReservationRelease.Cancel or ReservationRelease.Close))
            throw Error(nameof(ReservationTexts.InvalidReservation), ReservationTexts.InvalidReservation);
        var permission = action == ReservationRelease.Cancel ? WarehousePermissionKeys.Cancel : WarehousePermissionKeys.Close;
        context.Permissions.ValidatePermission(permission, context.Localizer);

        // Warehouse IDs are fixed at confirmation. Derive scope before taking the order lock;
        // read mutable release state and balances after acquiring the lock shared by delivery.
        var warehouses = connection.Query<int>("""
            SELECT DISTINCT WarehouseId FROM dbo.InventoryReservation WHERE OrderId = @orderId;
            """, new { orderId }).ToArray();
        if (warehouses.Length == 0)
            throw Error(nameof(ReservationTexts.InventoryReservationNotFound), ReservationTexts.InventoryReservationNotFound);
        new WarehouseScope(context).RequireForWrite(unitOfWork, permission, warehouses);
        InventoryLocks.Acquire(connection, OrderResource(orderId), context.Localizer);
        RequireOwner(connection, orderId, salesOrderId);
        var order = ReadOrder(connection, orderId) ??
            throw Error(nameof(ReservationTexts.InventoryReservationNotFound), ReservationTexts.InventoryReservationNotFound);
        if (order.ReleaseAction is { } releaseAction)
        {
            if (releaseAction != (byte)action)
                throw Conflict();
            return new(Replayed: true);
        }

        // Sales close/cancel also seals the current projection for its already-fulfilled stock keys.
        var totals = Aggregate(ReadLines(connection, orderId).Where(line => salesOrderId.HasValue || line.RemainingQuantity > 0)
            .Select(line => (line.WarehouseId, line.ProductId, Quantity: -line.RemainingQuantity)));
        foreach (var total in totals)
            LockBalance(connection, total);

        InventoryWrites.Atomic(connection, "InventoryReservationRelease", () =>
        {
            connection.Execute("""
                UPDATE dbo.InventoryReservation
                SET ReleasedQuantity = ReleasedQuantity + RemainingQuantity, RemainingQuantity = 0
                WHERE OrderId = @orderId AND RemainingQuantity > 0;
                """, new { orderId });
            ApplyTotals(connection, totals.Where(total => total.Quantity != 0).ToArray());
            // Sales-owned quantities are sealed once this release marker is written.
            connection.Execute("""
                UPDATE dbo.InventoryReservationOrder SET ReleaseAction = @action WHERE OrderId = @orderId;
                """, new { orderId, action = (byte)action });
        });
        return new(Replayed: false);
    }

    internal static string OrderResource(long orderId) =>
        FormattableString.Invariant($"Inventory:ReservationOrder:{orderId}");

    private void RequireOwner(IDbConnection connection, long orderId, long? salesOrderId)
    {
        var owner = connection.Query<long?>("""
            SELECT SalesOrderId FROM dbo.SalesReservationClaim WHERE ReservationOrderId = @orderId;
            """, new { orderId }).SingleOrDefault();
        if (owner != salesOrderId)
            throw Conflict();
    }

    private void ValidateProducts(IDbConnection connection, ReservationLine[] lines)
    {
        foreach (var product in lines.GroupBy(line => line.ProductId).OrderBy(group => group.Key))
        {
            var identity = InventoryMasterData.LockProduct(connection, product.Key);
            if (identity is not { Physical: true })
                throw Error(nameof(InventoryTexts.ProductNotPhysical), InventoryTexts.ProductNotPhysical);
            if (product.Any(line => line.BaseUnitMeasureId != identity.BaseUnitMeasureId))
                throw Error(nameof(InventoryTexts.InventoryBaseUnitMismatch), InventoryTexts.InventoryBaseUnitMismatch);
        }
    }

    private void LockBalance(IDbConnection connection, StockChange change) =>
        InventoryLocks.Acquire(connection, FormattableString.Invariant($"Inventory:Balance:{change.WarehouseId}:{change.ProductId}"),
            context.Localizer);

    private static StockChange[] Aggregate(IEnumerable<(int WarehouseId, int ProductId, decimal Quantity)> quantities) =>
        quantities.GroupBy(line => (line.WarehouseId, line.ProductId))
            .OrderBy(group => group.Key.WarehouseId).ThenBy(group => group.Key.ProductId)
            .Select(group => new StockChange(group.Key.WarehouseId, group.Key.ProductId, group.Sum(line => line.Quantity)))
            .ToArray();

    private static void ApplyTotals(IDbConnection connection, StockChange[] totals)
    {
        foreach (var total in totals)
        {
            connection.Execute("""
                UPDATE dbo.InventoryBalance SET ReservedQuantity = ReservedQuantity + @Quantity
                WHERE WarehouseId = @WarehouseId AND ProductId = @ProductId;
                """, total);
        }
    }

    private static OrderState? ReadOrder(IDbConnection connection, long orderId) =>
        connection.Query<OrderState>("SELECT ReleaseAction FROM dbo.InventoryReservationOrder WHERE OrderId = @orderId;",
            new { orderId }).SingleOrDefault();

    private static StoredReservation[] ReadLines(IDbConnection connection, long orderId) =>
        connection.Query<StoredReservation>("""
            SELECT LineId, WarehouseId, ProductId, BaseUnitMeasureId, OriginalQuantity, RemainingQuantity
            FROM dbo.InventoryReservation WHERE OrderId = @orderId ORDER BY LineId;
            """, new { orderId }).ToArray();

    private ValidationError Conflict() => Error(nameof(ReservationTexts.InventoryReservationConflict),
        ReservationTexts.InventoryReservationConflict);

    private ValidationError Error(string code, LocalText text) => new(code, text.ToString(context.Localizer));

    private sealed record OrderState(byte? ReleaseAction);

    private sealed record StoredReservation(long LineId, int WarehouseId, int ProductId, int BaseUnitMeasureId,
        decimal OriginalQuantity, decimal RemainingQuantity)
    {
        public ReservationLine Original() => new(LineId, WarehouseId, ProductId, BaseUnitMeasureId, OriginalQuantity);
    }

    private sealed record StockQuantities(decimal OnHandQuantity, decimal ReservedQuantity);
    private sealed record StockChange(int WarehouseId, int ProductId, decimal Quantity);
}

[NestedLocalTexts(Prefix = "WHMS.Inventory.")]
internal static class ReservationTexts
{
    public static readonly LocalText InvalidReservation = "Provide a valid sales order and exact positive reservation quantities.";
    public static readonly LocalText InventoryReservationConflict = "This sales order already has different reservation details or a different release action.";
    public static readonly LocalText InventoryReservationNotFound = "This sales order has no confirmed allocation.";
    public static readonly LocalText InsufficientAvailableStock = "There is insufficient available stock to reserve the complete sales order.";
}
