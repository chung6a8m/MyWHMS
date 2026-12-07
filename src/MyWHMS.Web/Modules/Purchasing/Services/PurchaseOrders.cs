using System.Data;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.MasterData;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Purchasing;

public sealed partial class PurchaseOrders
{
    private readonly IRequestContext context;
    private readonly InventoryDocuments documents;
    private readonly WarehouseScope warehouseScope;
    private readonly CommercialAmounts amounts;

    public PurchaseOrders(IRequestContext context, TimeProvider? clock = null)
    {
        this.context = context;
        documents = new(context, clock);
        warehouseScope = new(context);
        amounts = new(() => Error(nameof(PurchaseValidation.PurchaseAmountOverflow), PurchaseValidation.PurchaseAmountOverflow));
    }

    public PurchaseOrderResult Save(IUnitOfWork uow, long? id, long? revision, PurchaseOrderDraft draft)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var permission = id.HasValue ? WarehousePermissionKeys.Update : WarehousePermissionKeys.Create;
        context.Permissions.ValidatePermission(permission, context.Localizer);
        var lines = ValidateOrderDraft(draft);

        if (id is long orderId)
        {
            var order = LockAndAuthorizeOrder(uow, connection, orderId, permission, draft.WarehouseId);
            RequireRevision(order, revision);
            if (order.Status != PurchaseOrderState.Draft)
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
        InventoryWrites.Atomic(connection, "PurchaseOrderSave", () =>
        {
            if (id.HasValue)
            {
                if (connection.Execute("""
                    UPDATE dbo.PurchaseOrder SET WarehouseId = @WarehouseId, VendorId = @VendorId, OrderDate = @orderDate,
                        TaxId = @TaxId, Revision = Revision + 1 WHERE Id = @savedId AND Revision = @revision AND State = 1;
                    """, new { savedId, draft.WarehouseId, draft.VendorId, orderDate, draft.TaxId, revision }) != 1)
                    throw OrderRevisionConflict();
                connection.Execute("DELETE dbo.PurchaseOrderLine WHERE PurchaseOrderId = @savedId;", new { savedId });
            }
            else
            {
                var number = DocumentNumberAllocator.Next(uow, "PurchaseOrder", context.Localizer);
                savedId = connection.Query<long>("""
                    INSERT dbo.PurchaseOrder(Number, WarehouseId, VendorId, OrderDate, TaxId, State, Revision)
                    VALUES (@number, @WarehouseId, @VendorId, @orderDate, @TaxId, 1, 1);
                    SELECT CONVERT(bigint, SCOPE_IDENTITY());
                    """, new { number, draft.WarehouseId, draft.VendorId, orderDate, draft.TaxId }).Single();
            }

            foreach (var line in lines)
            {
                connection.Execute("""
                    INSERT dbo.PurchaseOrderLine (PurchaseOrderId, LineId, ProductId, UnitMeasureId, Quantity, UnitPrice)
                    VALUES (@savedId, @LineId, @ProductId, @UnitMeasureId, @Quantity, @UnitPrice);
                    """, new { savedId, line.LineId, line.ProductId, line.UnitMeasureId, line.Quantity, line.UnitPrice });
            }
        });
        return new(savedId, revision.GetValueOrDefault() + 1, PurchaseOrderState.Draft);
    }

    public PurchaseOrderResult Confirm(IUnitOfWork uow, long id, long revision)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var order = LockAndAuthorizeOrder(uow, connection, id, WarehousePermissionKeys.Confirm);
        RequireRevision(order, revision);
        if (order.Status != PurchaseOrderState.Draft)
            throw OrderTransitionInvalid();

        var company = InventoryMasterData.LockCompany(connection);
        var taxRate = order.TaxId is int taxId
            ? connection.Query<decimal>("SELECT Percentage FROM dbo.Tax WITH (HOLDLOCK) WHERE Id = @taxId;", new { taxId }).Single()
            : 0m;
        var lines = connection.Query<PurchaseOrderDraftLine>("""
            SELECT LineId, ProductId, UnitMeasureId, Quantity, UnitPrice FROM dbo.PurchaseOrderLine
            WHERE PurchaseOrderId = @id ORDER BY ProductId, LineId;
            """, new { id }).ToArray();
        if (lines.Length == 0)
            throw InvalidOrder();

        var snapshots = new List<(long LineId, ProductUnitSnapshot Unit, decimal Amount)>(lines.Length);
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
                snapshots.Add((line.LineId, unit, amount));
            }
        }
        var taxAmount = amounts.Tax(subtotal, taxRate);
        var total = amounts.Add(subtotal, taxAmount);

        InventoryWrites.Atomic(connection, "PurchaseOrderConfirm", () =>
        {
            foreach (var (lineId, unit, amount) in snapshots)
            {
                if (connection.Execute("""
                    UPDATE dbo.PurchaseOrderLine SET SnapshotBaseUnitMeasureId = @BaseUnitMeasureId,
                        SnapshotFactor = @ConversionFactor, SnapshotBaseQuantity = @BaseQuantity, LineAmount = @amount
                    WHERE PurchaseOrderId = @id AND LineId = @lineId;
                    """, new { id, lineId, unit.BaseUnitMeasureId, unit.ConversionFactor, unit.BaseQuantity, amount }) != 1)
                    throw OrderRevisionConflict();
            }
            if (connection.Execute("""
                UPDATE dbo.PurchaseOrder SET State = 2, Revision = Revision + 1, ConfirmedCurrency = @BaseCurrency,
                    TaxRate = @taxRate, Subtotal = @subtotal, TaxAmount = @taxAmount, Total = @total
                WHERE Id = @id AND Revision = @revision AND State = 1;
                """, new { id, revision, company.BaseCurrency, taxRate, subtotal, taxAmount, total }) != 1)
                throw OrderRevisionConflict();
        });
        return new(id, revision + 1, PurchaseOrderState.Confirmed);
    }

    public PurchaseOrderResult Close(IUnitOfWork uow, long id, long revision) =>
        FinishOrder(uow, id, revision, PurchaseOrderState.Closed, WarehousePermissionKeys.Close);

    public PurchaseOrderResult Cancel(IUnitOfWork uow, long id, long revision) =>
        FinishOrder(uow, id, revision, PurchaseOrderState.Cancelled, WarehousePermissionKeys.Cancel);

    private PurchaseOrderResult FinishOrder(IUnitOfWork uow, long id, long revision, PurchaseOrderState state, string permission)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var order = LockAndAuthorizeOrder(uow, connection, id, permission);
        RequireRevision(order, revision);
        var closing = state == PurchaseOrderState.Closed;
        if (order.Status != PurchaseOrderState.Confirmed && (closing || order.Status != PurchaseOrderState.Draft))
            throw OrderTransitionInvalid();

        var receiptStates = connection.Query<byte>("""
            SELECT DISTINCT document.State FROM dbo.PurchaseReceipt AS receipt
            JOIN dbo.InventoryDocument AS document ON document.Id = receipt.DocumentId
            WHERE receipt.PurchaseOrderId = @id;
            """, new { id }).Select(value => (InventoryDocumentState)value).ToHashSet();
        if (receiptStates.Contains(InventoryDocumentState.Draft) || receiptStates.Contains(InventoryDocumentState.Confirmed))
            throw Error(nameof(PurchaseValidation.PurchaseOrderPendingReceipts), PurchaseValidation.PurchaseOrderPendingReceipts);
        if (receiptStates.Contains(InventoryDocumentState.Posted) != closing)
            throw OrderTransitionInvalid();

        if (connection.Execute("""
            UPDATE dbo.PurchaseOrder SET State = @next, Revision = Revision + 1
            WHERE Id = @id AND Revision = @revision AND State = @previous;
            """, new { id, revision, next = (byte)state, previous = order.State }) != 1)
            throw OrderRevisionConflict();
        return new(id, revision + 1, state);
    }

    internal static string LifecycleResource(long id) => FormattableString.Invariant($"Purchasing:Order:{id}");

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
            SELECT Id, WarehouseId, TaxId, State, Revision, ConfirmedCurrency
            FROM dbo.PurchaseOrder WITH (UPDLOCK, HOLDLOCK, ROWLOCK, INDEX(1)) WHERE Id = @id;
            """, new { id }).SingleOrDefault() ??
            throw Error(nameof(PurchaseValidation.PurchaseOrderNotFound), PurchaseValidation.PurchaseOrderNotFound);
    }

    private PurchaseOrderDraftLine[] ValidateOrderDraft(PurchaseOrderDraft? draft)
    {
        var lines = draft?.Lines?.ToArray();
        if (draft is null || draft.WarehouseId <= 0 || draft.VendorId <= 0 || draft.OrderDate == default || draft.TaxId is <= 0 ||
            lines is not { Length: > 0 } || lines.Any(line => line is null || line.LineId <= 0 || line.ProductId <= 0 ||
                line.UnitMeasureId <= 0 || !ValidQuantity(line.Quantity) || line.UnitPrice is not decimal price ||
                price < 0 || price > CommercialAmounts.MaxQuantityOrPrice || decimal.Round(price, 6) != price) ||
            lines.Select(line => line.LineId).Distinct().Count() != lines.Length)
            throw InvalidOrder();
        return lines;
    }

    private void ValidateOrderReferences(IDbConnection connection, PurchaseOrderDraft draft, IReadOnlyList<PurchaseOrderDraftLine> lines)
    {
        if (!connection.Query<int>("SELECT 1 FROM dbo.Vendor WHERE Id = @VendorId;", new { draft.VendorId }).Any() ||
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
        if (order.Status != PurchaseOrderState.Confirmed)
            throw OrderTransitionInvalid();
    }

    private void RequireCurrency(StoredOrder order, string? currency)
    {
        if (order.ConfirmedCurrency is null || !string.Equals(order.ConfirmedCurrency, currency, StringComparison.Ordinal))
            throw Error(nameof(PurchaseValidation.PurchaseCurrencyMismatch), PurchaseValidation.PurchaseCurrencyMismatch);
    }

    private static bool ValidQuantity(decimal quantity) =>
        quantity is > 0 and <= CommercialAmounts.MaxQuantityOrPrice && decimal.Round(quantity, 6) == quantity;

    private ValidationError InvalidOrder() => Error(nameof(PurchaseValidation.InvalidPurchaseOrder), PurchaseValidation.InvalidPurchaseOrder);
    private ValidationError OrderTransitionInvalid() => Error(nameof(PurchaseValidation.PurchaseOrderTransitionInvalid), PurchaseValidation.PurchaseOrderTransitionInvalid);
    private ValidationError OrderRevisionConflict() => Error(nameof(PurchaseValidation.PurchaseOrderRevisionConflict), PurchaseValidation.PurchaseOrderRevisionConflict);
    private ValidationError InvalidReceipt() => Error(nameof(PurchaseValidation.InvalidPurchaseReceipt), PurchaseValidation.InvalidPurchaseReceipt);
    private ValidationError Error(string code, LocalText text) => new(code, text.ToString(context.Localizer));

    private sealed record StoredOrder(long Id, int WarehouseId, int? TaxId, byte State, long Revision, string? ConfirmedCurrency)
    {
        public PurchaseOrderState Status => (PurchaseOrderState)State;
    }
}
