using System.Globalization;
using MyWHMS.Adjustments;
using MyWHMS.Inventory;
using MyWHMS.Purchasing;
using MyWHMS.Returns;
using MyWHMS.Sales;
using MyWHMS.StockCounts;
using MyWHMS.Transfers;
using MyWHMS.WarehouseSecurity;
using ReportText = MyWHMS.Reports.WarehouseReportUiTexts;
using PurchaseText = MyWHMS.Purchasing.PurchasingUiTexts;
using SalesText = MyWHMS.Sales.SalesUiTexts;
using TransferText = MyWHMS.Transfers.TransferUiTexts;
using AdjustmentText = MyWHMS.Adjustments.StockAdjustmentUiTexts;
using CountText = MyWHMS.StockCounts.StockCountUiTexts;

namespace MyWHMS.Reports.Pages;

internal sealed class WarehouseDocumentPrintData(IRequestContext context, IUnitOfWork work)
{
    private readonly WarehouseScope scope = new(context);

    internal WarehouseDocumentPrintModel? Read(string kind, long id, string? revision) => kind switch
    {
        "PurchaseOrder" => PurchaseOrder(id.ToString(CultureInfo.InvariantCulture)),
        "PurchaseReceipt" => PurchaseReceipt(id.ToString(CultureInfo.InvariantCulture)),
        "SalesOrder" => SalesOrder(id.ToString(CultureInfo.InvariantCulture)),
        "SalesDelivery" => SalesDelivery(id.ToString(CultureInfo.InvariantCulture)),
        "TransferDispatch" => Transfer(id, receipt: false),
        "TransferReceipt" => Transfer(id, receipt: true, revision),
        "StockAdjustment" => Adjustment(id),
        "StockCount" => Count(id),
        _ => null
    };

    private WarehouseDocumentPrintModel PurchaseOrder(string id)
    {
        var detail = new PurchasingDetails(context).Order(work, id);
        var order = detail.Entity;
        RequireScope(order.WarehouseId);
        var currency = order.ConfirmedCurrency;
        return new(Title(PurchaseText.PurchaseOrder, order.Number),
            [(PurchaseText.Warehouse, order.WarehouseName), (PurchaseText.Vendor, order.VendorName),
                (PurchaseText.OrderDate, Date(order.OrderDate)), (PurchaseText.Status, OrderState(order.State)),
                (PurchaseText.Subtotal, Amount(order.Subtotal, currency)), (PurchaseText.Tax, Amount(order.TaxAmount, currency)),
                (PurchaseText.Total, Amount(order.Total, currency))],
            [PurchaseText.Product, PurchaseText.Quantity, PurchaseText.BaseQuantity, PurchaseText.UnitPrice,
                PurchaseText.LineAmount, PurchaseText.ReceivedQuantity],
            detail.Lines.Select(line => new[]
            {
                line.ProductName, Amount(line.Quantity, line.UnitName), Amount(line.BaseQuantity, line.BaseUnitName),
                Amount(line.UnitPrice, currency), Amount(line.LineAmount, currency), Amount(line.ReceivedQuantity, line.BaseUnitName)
            }).ToArray());
    }

    private WarehouseDocumentPrintModel PurchaseReceipt(string id)
    {
        var detail = new PurchasingDetails(context).Receipt(work, id);
        var receipt = detail.Entity;
        RequireScope(receipt.WarehouseId);
        return new(Title(PurchaseText.GoodsReceipt, receipt.Number),
            [(PurchaseText.Warehouse, receipt.WarehouseName), (PurchaseText.PurchaseOrder, receipt.PurchaseOrderNumber),
                (PurchaseText.ReceiptDate, Date(receipt.DocumentDate)), (PurchaseText.Status, StockState(receipt.State))],
            [PurchaseText.OrderLine, PurchaseText.Product, PurchaseText.Quantity, PurchaseText.BaseQuantity, PurchaseText.AcquisitionAmount],
            detail.Lines.Select(line => new[]
            {
                line.PurchaseOrderLineId, line.ProductName, Amount(line.Quantity, line.UnitName),
                Amount(line.BaseQuantity, line.BaseUnitName), Amount(line.AcquisitionAmount, receipt.ConfirmedCurrency)
            }).ToArray(), ReversalNote(receipt.State));
    }

    private WarehouseDocumentPrintModel SalesOrder(string id)
    {
        var detail = new SalesDetails(context).Order(work, id);
        var order = detail.Entity;
        RequireScope(order.WarehouseId);
        var currency = order.ConfirmedCurrency;
        return new(Title(SalesText.SalesOrder, order.Number),
            [(SalesText.Warehouse, order.WarehouseName), (SalesText.Customer, order.CustomerName),
                (SalesText.OrderDate, Date(order.OrderDate)), (SalesText.Status, OrderState(order.State)),
                (SalesText.Subtotal, Amount(order.Subtotal, currency)), (SalesText.Tax, Amount(order.TaxAmount, currency)),
                (SalesText.Total, Amount(order.Total, currency))],
            [SalesText.Product, SalesText.Quantity, SalesText.BaseQuantity, SalesText.UnitPrice,
                SalesText.LineAmount, SalesText.DeliveredQuantity],
            detail.Lines.Select(line => new[]
            {
                line.ProductName, Amount(line.Quantity, line.UnitName), Amount(line.BaseQuantity, line.BaseUnitName),
                Amount(line.UnitPrice, currency), Amount(line.LineAmount, currency), Amount(line.DeliveredQuantity, line.BaseUnitName)
            }).ToArray());
    }

    private WarehouseDocumentPrintModel SalesDelivery(string id)
    {
        var detail = new SalesDetails(context).Delivery(work, id);
        var delivery = detail.Entity;
        RequireScope(delivery.WarehouseId);
        return new(Title(SalesText.Delivery, delivery.Number),
            [(SalesText.Warehouse, delivery.WarehouseName), (SalesText.SalesOrder, delivery.SalesOrderNumber),
                (SalesText.DeliveryDate, Date(delivery.DocumentDate)), (SalesText.Status, StockState(delivery.State))],
            [SalesText.OrderLine, SalesText.Product, SalesText.Quantity, SalesText.BaseQuantity, SalesText.StockValue],
            detail.Lines.Select(line => new[]
            {
                line.SalesOrderLineId, line.ProductName, Amount(line.Quantity, line.UnitName),
                Amount(line.BaseQuantity, line.BaseUnitName), Amount(line.StockValue, delivery.ConfirmedCurrency)
            }).ToArray(), ReversalNote(delivery.State));
    }

    private WarehouseDocumentPrintModel? Transfer(long id, bool receipt, string? revision = null)
    {
        new TransferWorkflow(context).LockAuthorized(work, id, WarehousePermissionKeys.View);
        var detail = new WarehouseTransferReader(scope, new TransferTransport(context.Localizer)).Retrieve(work, id);
        var transfer = detail.Entity;
        if (receipt)
            return TransferReceipt(id, revision, transfer);
        var state = (TransferState)transfer.State.GetValueOrDefault() switch
        {
            TransferState.Draft => TransferText.Draft,
            TransferState.Confirmed => TransferText.Confirmed,
            TransferState.Dispatched => TransferText.Dispatched,
            TransferState.Received => TransferText.Received,
            TransferState.Cancelled => TransferText.Cancelled,
            TransferState.Reversed => TransferText.Reversed,
            _ => throw new InvalidOperationException("Unexpected transfer status.")
        };
        var currency = transfer.ConfirmedCurrency;
        return new(Title(ReportText.DocumentType.TransferOut, transfer.Number),
            [(TransferText.SourceWarehouse, transfer.SourceWarehouseName), (TransferText.DestinationWarehouse, transfer.DestinationWarehouseName),
                (TransferText.DocumentDate, Date(transfer.DocumentDate)), (TransferText.ReceiptDate, Date(transfer.ReceiptDate)),
                (ReportText.Column.State, Localize(state))],
            [TransferText.Product, TransferText.Quantity, TransferText.BaseQuantity,
                TransferText.DispatchedQuantity, TransferText.DispatchedValue],
            detail.Lines.Select(line => new[]
            {
                line.ProductName, Amount(line.Quantity, line.UnitName), Amount(line.BaseQuantity, line.BaseUnitName),
                Amount(line.DispatchedQuantity, line.BaseUnitName), Amount(line.DispatchedValue, currency)
            }).ToArray(), transfer.State == (int)TransferState.Reversed ? ReturnUiTexts.ReversedPrintNote : null);
    }

    private WarehouseDocumentPrintModel? TransferReceipt(long id, string? revision, WarehouseTransferRow transfer)
    {
        if (!long.TryParse(revision, NumberStyles.None, CultureInfo.InvariantCulture, out var resultingRevision) ||
            resultingRevision <= 1)
            return null;

        // Resolve the specific committed receipt even after compensation or a later receipt.
        var lines = work.Connection.Query<PrintedTransferReceiptLine>("""
            SELECT document.DocumentDate, CONVERT(int, document.State) AS State,
                document.ConfirmedCurrency, product.Name AS ProductName,
                inputUnit.Name AS UnitName, baseUnit.Name AS BaseUnitName,
                CONVERT(varchar(40), line.Quantity) AS Quantity,
                CONVERT(varchar(40), movement.QuantityDelta) AS ReceivedQuantity,
                CONVERT(varchar(40), movement.ValueDelta) AS ReceivedValue
            FROM dbo.WarehouseTransferCommand AS command
            JOIN dbo.InventoryDocument AS document ON document.Id = command.InventoryDocumentId
                AND document.PostedOperationId = command.OperationId
            JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = document.Id
            JOIN dbo.InventoryLedger AS movement ON movement.OperationId = command.OperationId AND movement.LineId = line.LineId
            JOIN dbo.Product AS product ON product.Id = line.ProductId
            JOIN dbo.UnitMeasure AS inputUnit ON inputUnit.Id = line.UnitMeasureId
            JOIN dbo.UnitMeasure AS baseUnit ON baseUnit.Id = line.SnapshotBaseUnitMeasureId
            WHERE command.TransferId = @id AND command.InputRevision = @inputRevision AND command.Action = @receive
            ORDER BY line.LineId;
            """, new { id, inputRevision = resultingRevision - 1, receive = (int)TransferAction.Receive }).ToArray();
        if (lines.Length == 0)
            return null;
        var receipt = lines[0];
        return new(Title(ReportText.DocumentType.TransferIn, transfer.Number),
            [(TransferText.SourceWarehouse, transfer.SourceWarehouseName), (TransferText.DestinationWarehouse, transfer.DestinationWarehouseName),
                (TransferText.DocumentDate, Date(transfer.DocumentDate)), (TransferText.ReceiptDate, Date(receipt.DocumentDate)),
                (TransferText.ReceiptRevision, resultingRevision.ToString(CultureInfo.InvariantCulture)),
                (ReportText.Column.State, StockState(receipt.State))],
            [TransferText.Product, TransferText.Quantity, TransferText.ReceivedQuantity, TransferText.ReceivedValue],
            lines.Select(line => new[]
            {
                line.ProductName, Amount(line.Quantity, line.UnitName), Amount(line.ReceivedQuantity, line.BaseUnitName),
                Amount(line.ReceivedValue, line.ConfirmedCurrency)
            }).ToArray(), ReversalNote(receipt.State));
    }

    private sealed class PrintedTransferReceiptLine
    {
        public DateTime DocumentDate { get; init; }
        public int State { get; init; }
        public string? ConfirmedCurrency { get; init; }
        public string? ProductName { get; init; }
        public string? UnitName { get; init; }
        public string? BaseUnitName { get; init; }
        public string? Quantity { get; init; }
        public string? ReceivedQuantity { get; init; }
        public string? ReceivedValue { get; init; }
    }

    private WarehouseDocumentPrintModel Adjustment(long id)
    {
        new StockAdjustmentWorkflow(context).LockAuthorized(work, id, WarehousePermissionKeys.View);
        var detail = new StockAdjustmentReader(new StockAdjustmentTransport(context.Localizer)).Retrieve(work, id);
        var adjustment = detail.Entity;
        var kind = (StockAdjustmentKind)adjustment.Kind.GetValueOrDefault() switch
        {
            StockAdjustmentKind.Positive => AdjustmentText.Positive,
            StockAdjustmentKind.Negative => AdjustmentText.Negative,
            StockAdjustmentKind.Scrap => AdjustmentText.Scrap,
            _ => throw new InvalidOperationException("Unexpected adjustment kind.")
        };
        return new(Title(kind, adjustment.Number),
            [(AdjustmentText.ScrapWarehouse, adjustment.ScrapWarehouseName),
                (AdjustmentText.DocumentDate, Date(adjustment.DocumentDate)), (ReportText.Column.State, StockState(adjustment.State)),
                (AdjustmentText.Reason, adjustment.Reason)],
            [AdjustmentText.Warehouse, AdjustmentText.Product, AdjustmentText.Quantity, AdjustmentText.BaseQuantity,
                AdjustmentText.PostedQuantity, AdjustmentText.PostedValue, AdjustmentText.SettlementValue],
            detail.Lines.Select(line => new[]
            {
                line.WarehouseName, line.ProductName, Amount(line.Quantity, line.UnitName), Amount(line.BaseQuantity, line.BaseUnitName),
                Amount(line.PostedQuantity, line.BaseUnitName), Amount(line.PostedValue, adjustment.ConfirmedCurrency),
                Amount(line.SettlementValue, adjustment.ConfirmedCurrency)
            }).ToArray(), ReversalNote(adjustment.State));
    }

    private WarehouseDocumentPrintModel Count(long id)
    {
        new StockCountWorkflow(context).LockAuthorized(work, id, WarehousePermissionKeys.View);
        var detail = new StockCountReader(new StockCountTransport(context.Localizer)).Retrieve(work, id);
        var count = detail.Entity;
        var note = count.State == (int)InventoryDocumentState.Posted && count.HasVariance == false ?
            CountText.PostedWithoutVariance : ReversalNote(count.State);
        return new(Title(CountText.Count, count.Number),
            [(CountText.Warehouse, count.WarehouseName), (CountText.DocumentDate, Date(count.DocumentDate)),
                (ReportText.Column.State, StockState(count.State))],
            [CountText.Product, CountText.CountedQuantity, CountText.CountedBaseQuantity, CountText.SystemQuantity,
                CountText.VarianceQuantity, CountText.PostedValue],
            detail.Lines.Select(line => new[]
            {
                line.ProductName, Amount(line.CountedQuantity, line.UnitName), Amount(line.CountedBaseQuantity, line.BaseUnitName),
                Amount(line.SystemQuantity, line.BaseUnitName), Amount(line.VarianceQuantity, line.BaseUnitName),
                Amount(line.PostedValue, count.ConfirmedCurrency)
            }).ToArray(), note);
    }

    private void RequireScope(int? warehouse) =>
        scope.RequireForWrite(work, WarehousePermissionKeys.View, warehouse.GetValueOrDefault());

    private string Title(LocalText kind, string? number) => Localize(kind) + " " + number;
    private string Localize(LocalText text) => text.ToString(context.Localizer);

    private string OrderState(int? state) => Localize(state switch
    {
        1 => ReportText.State.Draft,
        2 => ReportText.State.Confirmed,
        3 => ReportText.State.Closed,
        4 => ReportText.State.Cancelled,
        _ => throw new InvalidOperationException("Unexpected order status.")
    });

    private string StockState(int? state) => Localize((InventoryDocumentState)state.GetValueOrDefault() switch
    {
        InventoryDocumentState.Draft => ReturnUiTexts.Draft,
        InventoryDocumentState.Confirmed => ReturnUiTexts.Confirmed,
        InventoryDocumentState.Posted => ReturnUiTexts.Posted,
        InventoryDocumentState.Cancelled => ReturnUiTexts.Cancelled,
        InventoryDocumentState.Reversed => ReturnUiTexts.Reversed,
        _ => throw new InvalidOperationException("Unexpected stock document status.")
    });

    private static LocalText? ReversalNote(int? state) =>
        state == (int)InventoryDocumentState.Reversed ? ReturnUiTexts.ReversedPrintNote : null;

    private static string? Date(DateTime? date) =>
        date?.ToString("d", CultureInfo.GetCultureInfo(CultureInfo.CurrentCulture.Name));

    private static string? Amount(string? value, string? unit) => value is null ? null :
        value.Replace(".", CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator, StringComparison.Ordinal) +
        (string.IsNullOrEmpty(unit) ? "" : " " + unit);
}
