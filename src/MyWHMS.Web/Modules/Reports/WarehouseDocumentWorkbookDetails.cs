using System.Globalization;
using MyWHMS.Adjustments;
using MyWHMS.Purchasing;
using MyWHMS.Returns;
using MyWHMS.Sales;
using MyWHMS.StockCounts;
using MyWHMS.Transfers;
using MyWHMS.WarehouseSecurity;
using AdjustmentText = MyWHMS.Adjustments.StockAdjustmentUiTexts;
using CountText = MyWHMS.StockCounts.StockCountUiTexts;
using ExportText = MyWHMS.Reports.WarehouseDocumentExportTexts;
using PurchaseText = MyWHMS.Purchasing.PurchasingUiTexts;
using ReportText = MyWHMS.Reports.WarehouseReportUiTexts;
using SalesText = MyWHMS.Sales.SalesUiTexts;
using TransferText = MyWHMS.Transfers.TransferUiTexts;

namespace MyWHMS.Reports;

internal sealed partial class WarehouseDocumentWorkbook
{
    internal DocumentExportTable? Detail(string kind, long id, string? revision) => kind switch
    {
        "PurchaseOrder" => PurchaseOrder(id.ToString(CultureInfo.InvariantCulture)),
        "PurchaseReceipt" => PurchaseReceipt(id.ToString(CultureInfo.InvariantCulture)),
        "SalesOrder" => SalesOrder(id.ToString(CultureInfo.InvariantCulture)),
        "SalesDelivery" => SalesDelivery(id.ToString(CultureInfo.InvariantCulture)),
        "CommercialReturn" => Return(id.ToString(CultureInfo.InvariantCulture)),
        "TransferDispatch" => Transfer(id, receiptRevision: null),
        "TransferReceipt" when long.TryParse(revision, NumberStyles.None, CultureInfo.InvariantCulture,
            out var resultingRevision) && resultingRevision > 1 => Transfer(id, resultingRevision),
        "StockAdjustment" => Adjustment(id),
        "StockCount" => Count(id),
        _ => null
    };

    private DocumentExportTable PurchaseOrder(string id)
    {
        var detail = new PurchasingDetails(context).Order(work, id);
        var order = detail.Entity;
        RequireExport(order.WarehouseId);
        return Lines(Header(id, order.Number, PurchaseText.PurchaseOrder, Date(order.OrderDate), OrderState(order.State),
            order.WarehouseName, order.Revision, order.ConfirmedCurrency),
            [PurchaseText.Vendor, ExportText.LineId, PurchaseText.Product, PurchaseText.Quantity, PurchaseText.Unit, PurchaseText.BaseQuantity,
                ExportText.BaseUnit, PurchaseText.Factor, PurchaseText.UnitPrice, PurchaseText.LineAmount, PurchaseText.ReceivedQuantity,
                PurchaseText.ReceivedAmount, PurchaseText.UnfulfilledQuantity, PurchaseText.UnfulfilledAmount],
            detail.Lines, line => [order.VendorName, line.LineId, line.ProductName, line.Quantity, line.UnitName, line.BaseQuantity,
                line.BaseUnitName, line.ConversionFactor, line.UnitPrice, line.LineAmount, line.ReceivedQuantity, line.ReceivedAmount,
                line.UnfulfilledQuantity, line.UnfulfilledAmount]);
    }

    private DocumentExportTable PurchaseReceipt(string id)
    {
        var detail = new PurchasingDetails(context).Receipt(work, id);
        var receipt = detail.Entity;
        RequireExport(receipt.WarehouseId);
        return Lines(Header(id, receipt.Number, PurchaseText.GoodsReceipt, Date(receipt.DocumentDate), StockState(receipt.State),
            receipt.WarehouseName, receipt.Revision, receipt.ConfirmedCurrency),
            [ExportText.SourceId, ExportText.SourceNumber, ExportText.LineId, PurchaseText.OrderLine, PurchaseText.Product,
                PurchaseText.Quantity, PurchaseText.Unit, PurchaseText.BaseQuantity, ExportText.BaseUnit, PurchaseText.Factor,
                PurchaseText.AcquisitionUnitCost, PurchaseText.AcquisitionAmount],
            detail.Lines, line => [receipt.PurchaseOrderId, receipt.PurchaseOrderNumber, line.LineId, line.PurchaseOrderLineId,
                line.ProductName, line.Quantity, line.UnitName, line.BaseQuantity, line.BaseUnitName, line.ConversionFactor,
                line.AcquisitionUnitCost, line.AcquisitionAmount]);
    }

    private DocumentExportTable SalesOrder(string id)
    {
        var detail = new SalesDetails(context).Order(work, id);
        var order = detail.Entity;
        RequireExport(order.WarehouseId);
        return Lines(Header(id, order.Number, SalesText.SalesOrder, Date(order.OrderDate), OrderState(order.State),
            order.WarehouseName, order.Revision, order.ConfirmedCurrency),
            [SalesText.Customer, ExportText.LineId, SalesText.Product, SalesText.Quantity, SalesText.Unit, SalesText.BaseQuantity,
                ExportText.BaseUnit, SalesText.Factor, SalesText.UnitPrice, SalesText.LineAmount, SalesText.DeliveredQuantity,
                SalesText.ReservedQuantity, SalesText.ReleasedQuantity, SalesText.UnfulfilledQuantity],
            detail.Lines, line => [order.CustomerName, line.LineId, line.ProductName, line.Quantity, line.UnitName, line.BaseQuantity,
                line.BaseUnitName, line.ConversionFactor, line.UnitPrice, line.LineAmount, line.DeliveredQuantity, line.ReservedQuantity,
                line.ReleasedQuantity, line.UnfulfilledQuantity]);
    }

    private DocumentExportTable SalesDelivery(string id)
    {
        var detail = new SalesDetails(context).Delivery(work, id);
        var delivery = detail.Entity;
        RequireExport(delivery.WarehouseId);
        return Lines(Header(id, delivery.Number, SalesText.Delivery, Date(delivery.DocumentDate), StockState(delivery.State),
            delivery.WarehouseName, delivery.Revision, delivery.ConfirmedCurrency),
            [ExportText.SourceId, ExportText.SourceNumber, ExportText.LineId, SalesText.OrderLine, SalesText.Product,
                SalesText.Quantity, SalesText.Unit, SalesText.BaseQuantity, ExportText.BaseUnit, SalesText.Factor,
                SalesText.UnitCost, SalesText.StockValue],
            detail.Lines, line => [delivery.SalesOrderId, delivery.SalesOrderNumber, line.LineId, line.SalesOrderLineId,
                line.ProductName, line.Quantity, line.UnitName, line.BaseQuantity, line.BaseUnitName, line.ConversionFactor,
                line.UnitCost, line.StockValue]);
    }

    private DocumentExportTable Return(string id)
    {
        var detail = new CommercialReturnReader(context).Retrieve(work, id, forPrint: true);
        return Lines(Header(id, detail.Number, ReturnKind(detail.Kind), detail.DocumentDate, StockState(detail.State),
            detail.WarehouseName, detail.Revision, detail.Currency),
            [ExportText.SourceId, ExportText.SourceNumber, ReturnUiTexts.SourceLine, ReturnUiTexts.Product, ReturnUiTexts.Quantity,
                ReturnUiTexts.Unit, ReturnUiTexts.BaseQuantity, ExportText.BaseUnit, ReturnUiTexts.PostedValue],
            detail.Lines, line => [detail.SourceId, detail.SourceNumber, line.SourceLineId, line.ProductName, line.Quantity,
                line.UnitName, line.BaseQuantity, line.BaseUnitName, line.ValueDelta]);
    }

    private DocumentExportTable? Transfer(long id, long? receiptRevision)
    {
        new TransferWorkflow(context).LockAuthorized(work, id, WarehousePermissionKeys.View);
        var detail = new WarehouseTransferReader(scope, new TransferTransport(context.Localizer)).Retrieve(work, id);
        var transfer = detail.Entity;
        if (receiptRevision is long revision)
        {
            var lines = WarehouseTransferReader.ReceiptLines(work, id, revision);
            if (lines.Length == 0)
                return null;
            return Lines(Header(transfer.Id, transfer.Number, ReportText.DocumentType.TransferIn, Date(lines[0].DocumentDate),
                StockState(lines[0].State), transfer.SourceWarehouseName, revision.ToString(CultureInfo.InvariantCulture), lines[0].ConfirmedCurrency),
                [TransferText.DestinationWarehouse, TransferText.DocumentDate, ExportText.LineId, TransferText.Product,
                    TransferText.Quantity, TransferText.Unit, ExportText.BaseUnit, TransferText.ConversionFactor,
                    TransferText.ReceivedQuantity, TransferText.ReceivedValue],
                lines, line => [transfer.DestinationWarehouseName, Date(transfer.DocumentDate), line.LineId, line.ProductName,
                    line.Quantity, line.UnitName, line.BaseUnitName, line.Factor, line.ReceivedQuantity, line.ReceivedValue]);
        }

        return Lines(Header(transfer.Id, transfer.Number, ReportText.DocumentType.TransferOut, Date(transfer.DocumentDate),
            TransferStateText(transfer.State), transfer.SourceWarehouseName, transfer.Revision, transfer.ConfirmedCurrency),
            [TransferText.DestinationWarehouse, ExportText.LineId, TransferText.Product, TransferText.Quantity, TransferText.Unit,
                TransferText.BaseQuantity, ExportText.BaseUnit, TransferText.ConversionFactor,
                TransferText.DispatchedQuantity, TransferText.DispatchedValue],
            detail.Lines, line => [transfer.DestinationWarehouseName, line.LineId, line.ProductName, line.Quantity, line.UnitName,
                line.BaseQuantity, line.BaseUnitName, line.ConversionFactor, line.DispatchedQuantity, line.DispatchedValue]);
    }

    private DocumentExportTable Adjustment(long id)
    {
        new StockAdjustmentWorkflow(context).LockAuthorized(work, id, WarehousePermissionKeys.View);
        var detail = new StockAdjustmentReader(new StockAdjustmentTransport(context.Localizer)).Retrieve(work, id);
        var adjustment = detail.Entity;
        return new(WithHeader([ExportText.LineId, AdjustmentText.Product, AdjustmentText.Quantity, AdjustmentText.Unit,
            AdjustmentText.BaseQuantity, ExportText.BaseUnit, AdjustmentText.ConversionFactor, AdjustmentText.BaseUnitCost,
            AdjustmentText.PostedQuantity, AdjustmentText.PostedValue, AdjustmentText.SettlementValue, AdjustmentText.ReversedQuantity,
            AdjustmentText.ReversedValue, AdjustmentText.Reason]),
            detail.Lines.Select(line => (string?[])[
                ..Header(adjustment.Id, adjustment.Number, AdjustmentKind(adjustment.Kind), Date(adjustment.DocumentDate),
                    StockState(adjustment.State), line.WarehouseName, adjustment.Revision, adjustment.ConfirmedCurrency),
                line.LineId, line.ProductName, line.Quantity, line.UnitName, line.BaseQuantity, line.BaseUnitName, line.ConversionFactor,
                line.BaseUnitCost, line.PostedQuantity, line.PostedValue, line.SettlementValue, line.ReversedQuantity, line.ReversedValue,
                adjustment.Reason]).ToArray());
    }

    private DocumentExportTable Count(long id)
    {
        new StockCountWorkflow(context).LockAuthorized(work, id, WarehousePermissionKeys.View);
        var detail = new StockCountReader(new StockCountTransport(context.Localizer)).Retrieve(work, id);
        var count = detail.Entity;
        return Lines(Header(count.Id, count.Number, CountText.Count, Date(count.DocumentDate), StockState(count.State),
            count.WarehouseName, count.Revision, count.ConfirmedCurrency),
            [ExportText.HasVariance, ExportText.LineId, CountText.Product, CountText.CountedQuantity, CountText.Unit, CountText.CountedBaseQuantity,
                ExportText.BaseUnit, CountText.ConversionFactor, CountText.SystemQuantity, CountText.SystemValue, CountText.VarianceQuantity,
                CountText.BaseUnitCost, CountText.AcquisitionAmount, CountText.PostedValue, CountText.ReversedQuantity, CountText.ReversedValue],
            detail.Lines, line => [Variance(count.State, count.HasVariance), line.LineId, line.ProductName, line.CountedQuantity, line.UnitName,
                line.CountedBaseQuantity, line.BaseUnitName, line.ConversionFactor, line.SystemQuantity, line.SystemValue, line.VarianceQuantity,
                line.BaseUnitCost, line.AcquisitionAmount, line.PostedValue, line.ReversedQuantity, line.ReversedValue]);
    }

    private void RequireExport(int? warehouse) =>
        scope.RequireForWrite(work, WarehousePermissionKeys.Export, warehouse.GetValueOrDefault());

    private static DocumentExportTable Lines<T>(string?[] header, LocalText[] suffix, IReadOnlyList<T> lines, Func<T, string?[]> data) =>
        new(WithHeader(suffix), lines.Select(line => (string?[])[..header, ..data(line)]).ToArray());
}
