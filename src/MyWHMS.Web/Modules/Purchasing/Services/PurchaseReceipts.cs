using System.Data;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.MasterData;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Purchasing;

public sealed partial class PurchaseOrders
{
    public PurchaseReceiptResult SaveReceipt(IUnitOfWork uow, long? id, long? revision, PurchaseReceiptDraft draft)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var permission = id.HasValue ? WarehousePermissionKeys.Update : WarehousePermissionKeys.Create;
        context.Permissions.ValidatePermission(permission, context.Localizer);
        var lines = ValidateReceiptDraft(draft);
        StoredOrder order;
        if (id is long existingId)
        {
            var existing = LockReceipt(uow, connection, existingId, permission);
            order = existing.Order;
            if (order.Id != draft.PurchaseOrderId)
                throw InvalidReceipt();
            if (revision != existing.Receipt.Revision || revision == long.MaxValue)
                throw Error(nameof(InventoryDocumentTexts.InventoryDocumentRevisionConflict), InventoryDocumentTexts.InventoryDocumentRevisionConflict);
            if (existing.Receipt.Status != InventoryDocumentState.Draft)
                throw Error(nameof(InventoryDocumentTexts.InventoryDocumentTransitionInvalid), InventoryDocumentTexts.InventoryDocumentTransitionInvalid);
        }
        else
        {
            if (revision.HasValue)
                throw InvalidReceipt();
            order = LockAndAuthorizeOrder(uow, connection, draft.PurchaseOrderId, permission);
        }
        RequireOpen(order);

        var orderProducts = connection.Query<OrderProduct>("""
            SELECT LineId, ProductId FROM dbo.PurchaseOrderLine WHERE PurchaseOrderId = @Id;
            """, new { order.Id }).ToDictionary(line => line.LineId, line => line.ProductId);
        foreach (var unitId in lines.Select(line => line.UnitMeasureId).Distinct())
        {
            if (!connection.Query<int>("SELECT 1 FROM dbo.UnitMeasure WHERE Id = @unitId;", new { unitId }).Any())
                throw InvalidReceipt();
        }
        var inventoryLines = new List<InventoryDocumentLine>(lines.Length);
        foreach (var line in lines)
        {
            if (!orderProducts.TryGetValue(line.PurchaseOrderLineId, out var productId))
                throw InvalidReceipt();
            inventoryLines.Add(new(line.LineId, order.WarehouseId, productId, line.UnitMeasureId, line.Quantity));
        }
        var inventoryDraft = new InventoryDocumentDraft("GoodsReceive", draft.DocumentDate, inventoryLines);

        InventoryDocumentResult saved = null!;
        InventoryWrites.Atomic(connection, "PurchaseReceiptSave", () =>
        {
            if (id is long receiptId)
            {
                connection.Execute("DELETE dbo.PurchaseReceiptLine WHERE DocumentId = @receiptId;", new { receiptId });
                saved = documents.Update(uow, receiptId, revision.GetValueOrDefault(), inventoryDraft);
            }
            else
            {
                var number = DocumentNumberAllocator.Next(uow, "PurchaseReceipt", context.Localizer);
                saved = documents.CreateAmountReceipt(uow, inventoryDraft);
                connection.Execute("""
                    INSERT dbo.PurchaseReceipt (DocumentId, PurchaseOrderId, Number) VALUES (@DocumentId, @PurchaseOrderId, @number);
                    """, new { DocumentId = saved.Id, PurchaseOrderId = order.Id, number });
            }

            foreach (var line in lines)
            {
                connection.Execute("""
                    INSERT dbo.PurchaseReceiptLine (DocumentId, LineId, PurchaseOrderId, PurchaseOrderLineId)
                    VALUES (@DocumentId, @LineId, @PurchaseOrderId, @PurchaseOrderLineId);
                    """, new { DocumentId = saved.Id, line.LineId, PurchaseOrderId = order.Id, line.PurchaseOrderLineId });
            }
        });
        return ReceiptResult(connection, saved);
    }

    public PurchaseReceiptResult ConfirmReceipt(IUnitOfWork uow, long id, long revision)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var (order, _) = LockReceipt(uow, connection, id, WarehousePermissionKeys.Confirm);
        RequireOpen(order);
        RequireCurrency(order, InventoryMasterData.LockCompany(connection).BaseCurrency);
        return ReceiptResult(connection, documents.Confirm(uow, id, revision));
    }

    public PurchaseReceiptResult CancelReceipt(IUnitOfWork uow, long id, long revision)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        LockReceipt(uow, connection, id, WarehousePermissionKeys.Cancel);
        return ReceiptResult(connection, documents.Cancel(uow, id, revision));
    }

    public PurchaseReceiptResult PostReceipt(IUnitOfWork uow, long id, long revision, Guid operationId)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var (order, receipt) = LockReceipt(uow, connection, id, WarehousePermissionKeys.Post);
        var result = documents.PostAmountReceipt(uow, id, revision, operationId, () =>
        {
            RequireOpen(order);
            RequireCurrency(order, receipt.ConfirmedCurrency);
            return AllocateReceipt(connection, order.Id, id);
        });
        return ReceiptResult(connection, result);
    }

    public PurchaseReceiptResult ReverseReceipt(IUnitOfWork uow, long id, long revision, Guid operationId, string reason)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var (order, receipt) = LockReceipt(uow, connection, id, WarehousePermissionKeys.Reverse);
        if (receipt.Status == InventoryDocumentState.Posted)
        {
            RequireOpen(order);
            if (connection.Query<int>("""
                SELECT TOP (1) 1
                FROM dbo.PurchaseReceiptLine AS source
                JOIN dbo.InventoryLedger AS original ON original.OperationId = @PostedOperationId AND original.LineId = source.LineId
                JOIN dbo.PurchaseReceiptLine AS later ON later.PurchaseOrderId = source.PurchaseOrderId
                    AND later.PurchaseOrderLineId = source.PurchaseOrderLineId AND later.DocumentId <> source.DocumentId
                JOIN dbo.InventoryDocument AS document ON document.Id = later.DocumentId AND document.State = 3
                JOIN dbo.InventoryLedger AS movement ON movement.OperationId = document.PostedOperationId AND movement.LineId = later.LineId
                WHERE source.DocumentId = @id AND movement.Id > original.Id;
                """, new { id, receipt.PostedOperationId }).Any())
                throw Error(nameof(PurchaseValidation.PurchaseReceiptReversalOrder), PurchaseValidation.PurchaseReceiptReversalOrder);
        }
        return ReceiptResult(connection, documents.Reverse(uow, id, revision, operationId, reason));
    }

    internal string InspectReceiptOperation(IUnitOfWork uow, long id, long revision, Guid operationId, string? reason, bool reverse)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var (order, _) = LockReceipt(uow, connection, id, reverse ? WarehousePermissionKeys.Reverse : WarehousePermissionKeys.Post);
        return documents.InspectCommercialOperation(uow, id, revision, operationId, reason, reverse, order.Status == PurchaseOrderState.Confirmed);
    }

    private (StoredOrder Order, StoredReceipt Receipt) LockReceipt(IUnitOfWork uow, IDbConnection connection, long id, string permission)
    {
        context.Permissions.ValidatePermission(permission, context.Localizer);
        if (id <= 0)
            throw InvalidReceipt();
        var orderId = connection.Query<long?>("SELECT PurchaseOrderId FROM dbo.PurchaseReceipt WHERE DocumentId = @id;", new { id })
            .SingleOrDefault() ?? throw InvalidReceipt();
        var order = LockOrder(connection, orderId);
        InventoryLocks.Acquire(connection, InventoryDocuments.LifecycleResource(id), context.Localizer);
        warehouseScope.RequireForWrite(uow, permission, order.WarehouseId);
        var receipt = connection.Query<StoredReceipt>("""
            SELECT State, Revision, ConfirmedCurrency, PostedOperationId FROM dbo.InventoryDocument WHERE Id = @id;
            """, new { id }).SingleOrDefault() ?? throw InvalidReceipt();
        return (order, receipt);
    }

    private Dictionary<long, decimal> AllocateReceipt(IDbConnection connection, long orderId, long id)
    {
        var lines = connection.Query<AllocationLine>("""
            SELECT link.LineId, link.PurchaseOrderLineId, line.SnapshotBaseUnitMeasureId, line.SnapshotBaseQuantity,
                orderLine.SnapshotBaseUnitMeasureId AS OrderBaseUnitMeasureId, orderLine.SnapshotBaseQuantity AS OrderBaseQuantity,
                orderLine.SnapshotFactor AS PriceFactor, orderLine.UnitPrice, orderLine.LineAmount
            FROM dbo.PurchaseReceiptLine AS link
            JOIN dbo.PurchaseOrderLine AS orderLine ON orderLine.PurchaseOrderId = link.PurchaseOrderId
                AND orderLine.LineId = link.PurchaseOrderLineId
            JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = link.DocumentId AND line.LineId = link.LineId
            WHERE link.DocumentId = @id ORDER BY link.PurchaseOrderLineId;
            """, new { id }).ToArray();
        if (lines.Length == 0)
            throw InvalidReceipt();

        var effective = connection.Query<EffectiveReceipt>("""
            SELECT link.PurchaseOrderLineId, SUM(line.SnapshotBaseQuantity) AS BaseQuantity, SUM(amount.Amount) AS Amount
            FROM dbo.PurchaseReceiptLine AS link
            JOIN dbo.InventoryDocument AS document ON document.Id = link.DocumentId AND document.State = 3
            JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = link.DocumentId AND line.LineId = link.LineId
            JOIN dbo.InventoryDocumentReceiptAmount AS amount ON amount.DocumentId = link.DocumentId AND amount.LineId = link.LineId
            WHERE link.PurchaseOrderId = @orderId GROUP BY link.PurchaseOrderLineId;
            """, new { orderId }).ToDictionary(row => row.PurchaseOrderLineId);
        var allocation = new Dictionary<long, decimal>(lines.Length);
        foreach (var line in lines)
        {
            if (line.SnapshotBaseUnitMeasureId != line.OrderBaseUnitMeasureId || line.SnapshotBaseQuantity is not decimal receiptBase ||
                line.OrderBaseQuantity is not decimal orderBase || line.PriceFactor is not decimal factor ||
                line.LineAmount is not decimal lineAmount)
                throw InvalidReceipt();

            var prior = effective.GetValueOrDefault(line.PurchaseOrderLineId);
            var cumulativeBase = (prior?.BaseQuantity ?? 0m) + receiptBase;
            if (cumulativeBase > orderBase)
                throw Error(nameof(PurchaseValidation.PurchaseQuantityExceeded), PurchaseValidation.PurchaseQuantityExceeded);
            var cumulativeAmount = amounts.CumulativeReceipt(cumulativeBase, line.UnitPrice, factor);
            var previousAmount = prior?.Amount ?? 0m;
            if (cumulativeAmount < previousAmount || cumulativeAmount > lineAmount ||
                (cumulativeBase == orderBase && cumulativeAmount != lineAmount))
                throw amounts.InvalidAmount();
            allocation.Add(line.LineId, cumulativeAmount - previousAmount);
        }
        return allocation;
    }

    private static PurchaseReceiptResult ReceiptResult(IDbConnection connection, InventoryDocumentResult receipt)
    {
        var allocations = receipt.OperationId.HasValue
            ? connection.Query<PurchaseReceiptAmount>("""
                SELECT LineId, Amount * @sign AS Amount FROM dbo.InventoryDocumentReceiptAmount
                WHERE DocumentId = @Id ORDER BY LineId;
                """, new { receipt.Id, sign = receipt.State == InventoryDocumentState.Reversed ? -1 : 1 }).ToArray()
            : [];
        return new(receipt.Id, receipt.Revision, receipt.State, receipt.OperationId, receipt.Replayed, allocations);
    }

    private PurchaseReceiptDraftLine[] ValidateReceiptDraft(PurchaseReceiptDraft? draft)
    {
        var lines = draft?.Lines?.ToArray();
        if (draft is null || draft.PurchaseOrderId <= 0 || draft.DocumentDate == default || lines is not { Length: > 0 } ||
            lines.Any(line => line is null || line.LineId <= 0 || line.PurchaseOrderLineId <= 0 || line.UnitMeasureId <= 0 || !ValidQuantity(line.Quantity)) ||
            lines.Select(line => line.LineId).Distinct().Count() != lines.Length ||
            lines.Select(line => line.PurchaseOrderLineId).Distinct().Count() != lines.Length)
            throw InvalidReceipt();
        return lines;
    }

    private sealed record StoredReceipt(byte State, long Revision, string? ConfirmedCurrency, Guid? PostedOperationId)
    {
        public InventoryDocumentState Status => (InventoryDocumentState)State;
    }

    private sealed record OrderProduct(long LineId, int ProductId);
    private sealed record AllocationLine(long LineId, long PurchaseOrderLineId, int? SnapshotBaseUnitMeasureId,
        decimal? SnapshotBaseQuantity, int? OrderBaseUnitMeasureId, decimal? OrderBaseQuantity, decimal? PriceFactor,
        decimal UnitPrice, decimal? LineAmount);
    private sealed record EffectiveReceipt(long PurchaseOrderLineId, decimal BaseQuantity, decimal Amount);
}
