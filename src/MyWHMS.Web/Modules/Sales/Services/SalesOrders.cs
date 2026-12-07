using System.Data;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.MasterData;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Sales;

public sealed partial class SalesOrders
{
    private readonly IRequestContext context;
    private readonly InventoryDocuments documents;
    private readonly InventoryReservations reservations;
    private readonly WarehouseScope warehouseScope;
    private readonly CommercialAmounts amounts;

    public SalesOrders(IRequestContext context, TimeProvider? clock = null)
    {
        this.context = context;
        documents = new(context, clock);
        reservations = new(context);
        warehouseScope = new(context);
        amounts = new(() => Error(nameof(SalesValidation.SalesAmountOverflow), SalesValidation.SalesAmountOverflow));
    }

    public SalesOrderResult Save(IUnitOfWork uow, long? id, long? revision, SalesOrderDraft draft)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var permission = id.HasValue ? WarehousePermissionKeys.Update : WarehousePermissionKeys.Create;
        context.Permissions.ValidatePermission(permission, context.Localizer);
        var lines = ValidateOrderDraft(draft);

        if (id is long orderId)
        {
            var order = LockAndAuthorizeOrder(uow, connection, orderId, permission, draft.WarehouseId);
            RequireRevision(order, revision);
            if (order.Status != SalesOrderState.Draft)
                throw OrderTransitionInvalid();
        }
        else
        {
            if (revision.HasValue)
                throw OrderRevisionConflict();
            warehouseScope.RequireForWrite(uow, permission, draft.WarehouseId);
        }

        ValidateOrderReferences(connection, draft, lines);
        var savedId = id.GetValueOrDefault();
        var orderDate = draft.OrderDate.ToDateTime(TimeOnly.MinValue);
        InventoryWrites.Atomic(connection, "SalesOrderSave", () =>
        {
            if (id.HasValue)
            {
                if (connection.Execute("""
                    UPDATE dbo.SalesOrder SET WarehouseId = @WarehouseId, CustomerId = @CustomerId, OrderDate = @orderDate,
                        TaxId = @TaxId, Revision = Revision + 1 WHERE Id = @savedId AND Revision = @revision AND State = 1;
                    """, new { savedId, draft.WarehouseId, draft.CustomerId, orderDate, draft.TaxId, revision }) != 1)
                    throw OrderRevisionConflict();
                connection.Execute("DELETE dbo.SalesOrderLine WHERE SalesOrderId = @savedId;", new { savedId });
            }
            else
            {
                var number = DocumentNumberAllocator.Next(uow, "SalesOrder", context.Localizer);
                savedId = connection.Query<long>("""
                    INSERT dbo.SalesOrder(Number, WarehouseId, CustomerId, OrderDate, TaxId, State, Revision)
                    VALUES (@number, @WarehouseId, @CustomerId, @orderDate, @TaxId, 1, 1);
                    SELECT CONVERT(bigint, SCOPE_IDENTITY());
                    """, new { number, draft.WarehouseId, draft.CustomerId, orderDate, draft.TaxId }).Single();
            }

            foreach (var line in lines)
            {
                connection.Execute("""
                    INSERT dbo.SalesOrderLine (SalesOrderId, LineId, ProductId, UnitMeasureId, Quantity, UnitPrice)
                    VALUES (@savedId, @LineId, @ProductId, @UnitMeasureId, @Quantity, @UnitPrice);
                    """, new { savedId, line.LineId, line.ProductId, line.UnitMeasureId, line.Quantity, line.UnitPrice });
            }
        });
        return new(savedId, revision.GetValueOrDefault() + 1, SalesOrderState.Draft);
    }

    public SalesOrderResult Confirm(IUnitOfWork uow, long id, long revision)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var order = LockAndAuthorizeOrder(uow, connection, id, WarehousePermissionKeys.Confirm);
        RequireRevision(order, revision);
        if (order.Status != SalesOrderState.Draft)
            throw OrderTransitionInvalid();

        var reservationOrderId = NextReservationOrderId(connection);
        var company = InventoryMasterData.LockCompany(connection);
        var taxRate = order.TaxId is int taxId
            ? connection.Query<decimal>("SELECT Percentage FROM dbo.Tax WITH (HOLDLOCK) WHERE Id = @taxId;", new { taxId }).Single()
            : 0m;
        var lines = connection.Query<SalesOrderDraftLine>("""
            SELECT LineId, ProductId, UnitMeasureId, Quantity, UnitPrice FROM dbo.SalesOrderLine
            WHERE SalesOrderId = @id ORDER BY ProductId, LineId;
            """, new { id }).ToArray();
        if (lines.Length == 0)
            throw InvalidOrder();

        var snapshots = new List<(ReservationLine Reservation, ProductUnitSnapshot Unit, decimal Amount)>(lines.Length);
        var subtotal = 0m;
        foreach (var product in lines.GroupBy(line => line.ProductId))
        {
            if (InventoryMasterData.LockProduct(connection, product.Key) is not { Physical: true })
                throw new ValidationError(nameof(InventoryTexts.ProductNotPhysical), InventoryTexts.ProductNotPhysical.ToString(context.Localizer));
            foreach (var line in product)
            {
                var unit = ProductUnitSnapshots.Capture(uow, line.ProductId, line.UnitMeasureId, line.Quantity, context.Localizer);
                var amount = amounts.Line(line.Quantity, line.UnitPrice ?? throw InvalidOrder());
                subtotal = amounts.Add(subtotal, amount);
                var reservation = new ReservationLine(line.LineId, order.WarehouseId, line.ProductId, unit.BaseUnitMeasureId, unit.BaseQuantity);
                snapshots.Add((reservation, unit, amount));
            }
        }
        var taxAmount = amounts.Tax(subtotal, taxRate);
        var total = amounts.Add(subtotal, taxAmount);

        InventoryWrites.Atomic(connection, "SalesOrderConfirm", () =>
        {
            connection.Execute("""
                INSERT dbo.SalesReservationClaim (ReservationOrderId, SalesOrderId) VALUES (@reservationOrderId, @id);
                """, new { reservationOrderId, id });
            reservations.ConfirmSalesOrder(uow, id, reservationOrderId, snapshots.Select(snapshot => snapshot.Reservation).ToArray());
            foreach (var (reservation, unit, amount) in snapshots)
            {
                if (connection.Execute("""
                    UPDATE dbo.SalesOrderLine SET SnapshotBaseUnitMeasureId = @BaseUnitMeasureId,
                        SnapshotFactor = @ConversionFactor, SnapshotBaseQuantity = @BaseQuantity, LineAmount = @amount
                    WHERE SalesOrderId = @id AND LineId = @LineId;
                    """, new { id, reservation.LineId, unit.BaseUnitMeasureId, unit.ConversionFactor, unit.BaseQuantity, amount }) != 1)
                    throw OrderRevisionConflict();
            }
            if (connection.Execute("""
                UPDATE dbo.SalesOrder SET State = 2, Revision = Revision + 1, ConfirmedCurrency = @BaseCurrency,
                    TaxRate = @taxRate, Subtotal = @subtotal, TaxAmount = @taxAmount, Total = @total,
                    ReservationOrderId = @reservationOrderId
                WHERE Id = @id AND Revision = @revision AND State = 1;
                """, new { id, revision, company.BaseCurrency, taxRate, subtotal, taxAmount, total, reservationOrderId }) != 1)
                throw OrderRevisionConflict();
        });
        return new(id, revision + 1, SalesOrderState.Confirmed, reservationOrderId);
    }

    public SalesOrderResult Close(IUnitOfWork uow, long id, long revision) =>
        FinishOrder(uow, id, revision, SalesOrderState.Closed, WarehousePermissionKeys.Close);

    public SalesOrderResult Cancel(IUnitOfWork uow, long id, long revision) =>
        FinishOrder(uow, id, revision, SalesOrderState.Cancelled, WarehousePermissionKeys.Cancel);

    private SalesOrderResult FinishOrder(IUnitOfWork uow, long id, long revision, SalesOrderState state, string permission)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var order = LockAndAuthorizeOrder(uow, connection, id, permission);
        RequireRevision(order, revision);
        var closing = state == SalesOrderState.Closed;
        if (order.Status != SalesOrderState.Confirmed && (closing || order.Status != SalesOrderState.Draft))
            throw OrderTransitionInvalid();

        if (connection.Query<int>("""
            SELECT TOP (1) 1 FROM dbo.SalesDelivery AS delivery
            JOIN dbo.InventoryDocument AS document ON document.Id = delivery.DocumentId
            WHERE delivery.SalesOrderId = @id AND document.State IN (1, 2);
            """, new { id }).Any())
            throw Error(nameof(SalesValidation.SalesOrderPendingDeliveries), SalesValidation.SalesOrderPendingDeliveries);

        InventoryWrites.Atomic(connection, "SalesOrderFinish", () =>
        {
            // Release seals the reservation only after moving its quantities and reserved balance.
            // The sales lifecycle trigger checks those facts when the parent becomes terminal.
            if (order.ReservationOrderId is long reservationOrderId)
                reservations.ReleaseSalesOrder(uow, id, reservationOrderId, closing ? ReservationRelease.Close : ReservationRelease.Cancel);
            if (connection.Execute("""
                UPDATE dbo.SalesOrder SET State = @next, Revision = Revision + 1
                WHERE Id = @id AND Revision = @revision AND State = @previous;
                """, new { id, revision, next = (byte)state, previous = order.State }) != 1)
                throw OrderRevisionConflict();
        });
        return new(id, revision + 1, state, order.ReservationOrderId);
    }

    internal static string LifecycleResource(long id) => FormattableString.Invariant($"Sales:Order:{id}");

    private StoredOrder LockAndAuthorizeOrder(IUnitOfWork uow, IDbConnection connection, long id, string permission,
        int? proposedWarehouse = null)
    {
        context.Permissions.ValidatePermission(permission, context.Localizer);
        var order = LockOrder(connection, id);
        warehouseScope.RequireForWrite(uow, permission, proposedWarehouse is int newWarehouse
            ? [order.WarehouseId, newWarehouse] : [order.WarehouseId]);
        return order;
    }

    private StoredOrder LockOrder(IDbConnection connection, long id)
    {
        if (id <= 0)
            throw InvalidOrder();
        InventoryLocks.Acquire(connection, LifecycleResource(id), context.Localizer);
        return connection.Query<StoredOrder>("""
            SELECT Id, WarehouseId, TaxId, State, Revision, ConfirmedCurrency, ReservationOrderId
            FROM dbo.SalesOrder WITH (UPDLOCK, HOLDLOCK, ROWLOCK, INDEX(1)) WHERE Id = @id;
            """, new { id }).SingleOrDefault() ??
            throw Error(nameof(SalesValidation.SalesOrderNotFound), SalesValidation.SalesOrderNotFound);
    }

    private long NextReservationOrderId(IDbConnection connection)
    {
        while (true)
        {
            var key = connection.Query<long>("SELECT NEXT VALUE FOR dbo.SalesReservationOrderKey;").Single();
            InventoryLocks.Acquire(connection, InventoryReservations.OrderResource(key), context.Localizer);
            if (!connection.Query<int>("""
                SELECT 1 FROM dbo.InventoryReservationOrder WHERE OrderId = @key
                UNION ALL
                SELECT 1 FROM dbo.SalesReservationClaim WHERE ReservationOrderId = @key;
                """, new { key }).Any())
                return key;
        }
    }

    private SalesOrderDraftLine[] ValidateOrderDraft(SalesOrderDraft? draft)
    {
        var lines = draft?.Lines?.ToArray();
        if (draft is null || draft.WarehouseId <= 0 || draft.CustomerId <= 0 || draft.OrderDate == default || draft.TaxId is <= 0 ||
            lines is not { Length: > 0 } || lines.Any(line => line is null || line.LineId <= 0 || line.ProductId <= 0 ||
                line.UnitMeasureId <= 0 || !ValidQuantity(line.Quantity) || line.UnitPrice is not decimal price ||
                price < 0 || price > CommercialAmounts.MaxQuantityOrPrice || decimal.Round(price, 6) != price) ||
            lines.Select(line => line.LineId).Distinct().Count() != lines.Length)
            throw InvalidOrder();
        return lines;
    }

    private void ValidateOrderReferences(IDbConnection connection, SalesOrderDraft draft, IReadOnlyList<SalesOrderDraftLine> lines)
    {
        if (!connection.Query<int>("SELECT 1 FROM dbo.Customer WHERE Id = @CustomerId;", new { draft.CustomerId }).Any() ||
            (draft.TaxId.HasValue && !connection.Query<int>("SELECT 1 FROM dbo.Tax WHERE Id = @TaxId;", new { draft.TaxId }).Any()))
            throw InvalidOrder();

        foreach (var (productId, unitId) in lines.Select(line => (line.ProductId, line.UnitMeasureId)).Distinct())
        {
            if (!connection.Query<int>("""
                SELECT 1 FROM dbo.Product AS product CROSS JOIN dbo.UnitMeasure AS unit WHERE product.Id = @productId AND unit.Id = @unitId;
                """, new { productId, unitId }).Any())
                throw InvalidOrder();
        }
    }

    private void RequireRevision(StoredOrder order, long? revision)
    {
        if (revision != order.Revision || revision == long.MaxValue)
            throw OrderRevisionConflict();
    }

    private void RequireOpen(StoredOrder order)
    {
        if (order.Status != SalesOrderState.Confirmed)
            throw OrderTransitionInvalid();
    }

    private void RequireCurrency(StoredOrder order, string? currency)
    {
        if (order.ConfirmedCurrency is null || !string.Equals(order.ConfirmedCurrency, currency, StringComparison.Ordinal))
            throw Error(nameof(SalesValidation.SalesCurrencyMismatch), SalesValidation.SalesCurrencyMismatch);
    }

    private static bool ValidQuantity(decimal quantity) =>
        quantity is > 0 and <= CommercialAmounts.MaxQuantityOrPrice && decimal.Round(quantity, 6) == quantity;

    private ValidationError InvalidOrder() => Error(nameof(SalesValidation.InvalidSalesOrder), SalesValidation.InvalidSalesOrder);
    private ValidationError OrderTransitionInvalid() => Error(nameof(SalesValidation.SalesOrderTransitionInvalid), SalesValidation.SalesOrderTransitionInvalid);
    private ValidationError OrderRevisionConflict() => Error(nameof(SalesValidation.SalesOrderRevisionConflict), SalesValidation.SalesOrderRevisionConflict);
    private ValidationError InvalidDelivery() => Error(nameof(SalesValidation.InvalidSalesDelivery), SalesValidation.InvalidSalesDelivery);
    private ValidationError Error(string code, LocalText text) => new(code, text.ToString(context.Localizer));

    private sealed record StoredOrder(long Id, int WarehouseId, int? TaxId, byte State, long Revision, string? ConfirmedCurrency,
        long? ReservationOrderId)
    {
        public SalesOrderState Status => (SalesOrderState)State;
    }
}
