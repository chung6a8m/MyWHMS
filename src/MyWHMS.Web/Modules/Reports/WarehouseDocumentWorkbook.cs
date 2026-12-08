using System.Globalization;
using System.Text.Json;
using MyWHMS.Adjustments;
using MyWHMS.Inventory;
using MyWHMS.Purchasing;
using MyWHMS.Returns;
using MyWHMS.Sales;
using MyWHMS.StockCounts;
using MyWHMS.Transfers;
using MyWHMS.WarehouseSecurity;
using AdjustmentText = MyWHMS.Adjustments.StockAdjustmentUiTexts;
using CountText = MyWHMS.StockCounts.StockCountUiTexts;
using ReportText = MyWHMS.Reports.WarehouseReportUiTexts;
using TransferText = MyWHMS.Transfers.TransferUiTexts;
using ExportText = MyWHMS.Reports.WarehouseDocumentExportTexts;

namespace MyWHMS.Reports;

internal sealed record DocumentExportTable(LocalText[] Columns, IReadOnlyList<string?[]> Rows);

internal sealed partial class WarehouseDocumentWorkbook(IRequestContext context, IUnitOfWork work)
{
    internal const int RowLimit = 10_000;
    private readonly WarehouseScope scope = new(context);

    internal async Task<DocumentExportTable> List(string kind, ListRequest request, CancellationToken cancellationToken)
    {
        // Retain the grid's search, criteria, equality filters and sort. The export owns selection and paging.
        request = new ListRequest
        {
            ContainsText = request.ContainsText,
            ContainsField = request.ContainsField,
            Criteria = request.Criteria,
            EqualityFilter = request.EqualityFilter,
            Sort = request.Sort,
            ColumnSelection = ColumnSelection.Details,
            Take = RowLimit + 1,
            IncludeMore = true
        };
        var connection = work.Connection;
        return kind switch
        {
            "PurchaseOrder" => Project(await new PurchaseOrderListHandler(context, scope).ListAsync(connection, request, cancellationToken),
                [ReportText.Column.Party, ReportText.Column.Subtotal, ReportText.Column.Tax, ReportText.Column.Total],
                row => Header(row.Id, row.Number, PurchasingUiTexts.PurchaseOrder, Date(row.OrderDate), OrderState(row.State),
                    row.WarehouseName, row.Revision, row.ConfirmedCurrency),
                row => [row.VendorName, row.Subtotal, row.TaxAmount, row.Total]),
            "PurchaseReceipt" => Project(await new PurchaseReceiptListHandler(context, scope).ListAsync(connection, request, cancellationToken),
                [ExportText.SourceId, ExportText.SourceNumber],
                row => Header(row.Id, row.Number, PurchasingUiTexts.GoodsReceipt, Date(row.DocumentDate), StockState(row.State),
                    row.WarehouseName, row.Revision, row.ConfirmedCurrency), row => [row.PurchaseOrderId, row.PurchaseOrderNumber]),
            "SalesOrder" => Project(await new SalesOrderListHandler(context, scope).ListAsync(connection, request, cancellationToken),
                [ReportText.Column.Party, ReportText.Column.Subtotal, ReportText.Column.Tax, ReportText.Column.Total],
                row => Header(row.Id, row.Number, SalesUiTexts.SalesOrder, Date(row.OrderDate), OrderState(row.State),
                    row.WarehouseName, row.Revision, row.ConfirmedCurrency),
                row => [row.CustomerName, row.Subtotal, row.TaxAmount, row.Total]),
            "SalesDelivery" => Project(await new SalesDeliveryListHandler(context, scope).ListAsync(connection, request, cancellationToken),
                [ExportText.SourceId, ExportText.SourceNumber],
                row => Header(row.Id, row.Number, SalesUiTexts.Delivery, Date(row.DocumentDate), StockState(row.State),
                    row.WarehouseName, row.Revision, row.ConfirmedCurrency), row => [row.SalesOrderId, row.SalesOrderNumber]),
            "CommercialReturn" => Project(await new CommercialReturnListHandler(context, scope).ListAsync(connection, request, cancellationToken),
                [ExportText.SourceId, ExportText.SourceNumber],
                row => Header(row.Id, row.Number, ReturnKind(row.Kind), Date(row.DocumentDate), StockState(row.State),
                    row.WarehouseName, row.Revision, row.ConfirmedCurrency), row => [row.SourceId, row.SourceNumber]),
            "WarehouseTransfer" => TransferList(await new WarehouseTransferListHandler(context, scope).ListAsync(connection, request, cancellationToken)),
            "StockAdjustment" => Project(await new StockAdjustmentListHandler(context, scope).ListAsync(connection, request, cancellationToken),
                [AdjustmentText.Reason],
                row => Header(row.Id, row.Number, AdjustmentKind(row.Kind), Date(row.DocumentDate), StockState(row.State),
                    row.ScrapWarehouseName, row.Revision, row.ConfirmedCurrency), row => [row.Reason]),
            "StockCount" => Project(await new StockCountListHandler(context, scope).ListAsync(connection, request, cancellationToken),
                [ExportText.HasVariance],
                row => Header(row.Id, row.Number, CountText.Count, Date(row.DocumentDate), StockState(row.State),
                    row.WarehouseName, row.Revision, row.ConfirmedCurrency), row => [Variance(row.State, row.HasVariance)]),
            _ => throw new ValidationError("DocumentUnavailable", Local(ExportText.Unavailable))
        };
    }

    private DocumentExportTable TransferList(ListResponse<WarehouseTransferRow> list)
    {
        var transfers = Bounded(list);
        var columns = WithHeader([TransferText.DestinationWarehouse]);
        if (transfers.Count == 0)
            return new(columns, []);

        // Hold the authorizing grants while reading receipt history for the selected warehouse pairs.
        scope.RequireForWrite(work, WarehousePermissionKeys.Export, transfers.SelectMany(transfer =>
            new[] { transfer.SourceWarehouseId.GetValueOrDefault(), transfer.DestinationWarehouseId.GetValueOrDefault() }).Distinct().ToArray());
        var selection = JsonSerializer.Serialize(transfers.Select(transfer =>
            new { transfer.Id, transfer.SourceWarehouseId, transfer.DestinationWarehouseId, transfer.Revision }));
        var connection = work.Connection;
        var receipts = connection.Query<TransferReceiptHeader>("""
            SELECT CONVERT(varchar(20), command.TransferId) AS TransferId,
                CONVERT(varchar(20), command.ResultingRevision) AS Revision,
                CONVERT(char(10), document.DocumentDate, 23) AS DocumentDate, CONVERT(int, document.State) AS State,
                document.ConfirmedCurrency AS Currency
            FROM OPENJSON(@selection) WITH (Id bigint, SourceWarehouseId int, DestinationWarehouseId int) AS selected
            JOIN dbo.WarehouseTransfer AS transfer ON transfer.Id = selected.Id
                AND transfer.SourceWarehouseId = selected.SourceWarehouseId
                AND transfer.DestinationWarehouseId = selected.DestinationWarehouseId
            JOIN dbo.WarehouseTransferCommand AS command ON command.TransferId = transfer.Id
            JOIN dbo.InventoryDocument AS document ON document.Id = command.InventoryDocumentId
                AND document.PostedOperationId = command.OperationId
            WHERE command.Action = @receive
            ORDER BY command.TransferId, command.ResultingRevision DESC
            OFFSET 0 ROWS FETCH NEXT @limit ROWS ONLY;
            """, new { selection, receive = (int)TransferAction.Receive, limit = RowLimit - transfers.Count + 1 }).ToArray();

        // Receive and ReverseReceipt change the receipt facts and advance the transfer revision in one transaction.
        // Recheck after reading receipt states so each selected revision spans both reads without taking lifecycle locks.
        var unchanged = connection.Query<int>("""
            SELECT COUNT(*)
            FROM OPENJSON(@selection) WITH (Id bigint, SourceWarehouseId int, DestinationWarehouseId int, Revision bigint) AS selected
            JOIN dbo.WarehouseTransfer AS transfer ON transfer.Id = selected.Id
                AND transfer.SourceWarehouseId = selected.SourceWarehouseId
                AND transfer.DestinationWarehouseId = selected.DestinationWarehouseId
                AND transfer.Revision = selected.Revision;
            """, new { selection }).Single();
        if (unchanged != transfers.Count)
            throw new ValidationError(nameof(InventoryDocumentTexts.InventoryDocumentRevisionConflict),
                InventoryDocumentTexts.InventoryDocumentRevisionConflict.ToString(context.Localizer));
        if (receipts.Length + transfers.Count > RowLimit)
            throw Limit(context.Localizer);

        var byTransfer = receipts.ToLookup(receipt => receipt.TransferId);
        var rows = new List<string?[]>(transfers.Count + receipts.Length);
        foreach (var transfer in transfers)
        {
            rows.Add([..Header(transfer.Id, transfer.Number, ReportText.DocumentType.TransferOut, Date(transfer.DocumentDate),
                TransferStateText(transfer.State), transfer.SourceWarehouseName, transfer.Revision, transfer.ConfirmedCurrency),
                transfer.DestinationWarehouseName]);
            foreach (var receipt in byTransfer[transfer.Id])
            {
                rows.Add([..Header(transfer.Id, transfer.Number, ReportText.DocumentType.TransferIn, receipt.DocumentDate,
                    StockState(receipt.State), transfer.SourceWarehouseName, receipt.Revision, receipt.Currency),
                    transfer.DestinationWarehouseName]);
            }
        }
        return new(columns, rows);
    }

    private sealed class TransferReceiptHeader
    {
        public string? TransferId { get; init; }
        public string? Revision { get; init; }
        public string? DocumentDate { get; init; }
        public int State { get; init; }
        public string? Currency { get; init; }
    }

    private DocumentExportTable Project<T>(ListResponse<T> list, LocalText[] suffix, Func<T, string?[]> header, Func<T, string?[]> values) =>
        new(WithHeader(suffix), Bounded(list).Select(row => (string?[])[..header(row), ..values(row)]).ToArray());

    private List<T> Bounded<T>(ListResponse<T> list)
    {
        if (list.More == true || list.Entities.Count > RowLimit)
            throw Limit(context.Localizer);
        return list.Entities;
    }

    private static LocalText[] WithHeader(LocalText[] suffix) =>
        [ExportText.DocumentId, ReportText.Column.Number, ReportText.Column.DocumentType, ReportText.Column.DocumentDate,
            ReportText.Column.State, ReportText.Column.Warehouse, ExportText.Revision, ReportText.Column.Currency, ..suffix];

    private string?[] Header(string? id, string? number, LocalText type, string? date, LocalText state, string? warehouse,
        string? revision, string? currency) => [id, number, Local(type), date, Local(state), warehouse, revision, currency];

    private static string? Date(DateTime? date) => date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    private string Local(LocalText text) => text.ToString(context.Localizer);
    private string? Variance(int? state, bool? value) => state != (int)InventoryDocumentState.Posted && state != (int)InventoryDocumentState.Reversed
        ? null : Local(value == true ? ExportText.Yes : ExportText.No);

    private static LocalText OrderState(int? state) => state switch
    {
        1 => ReportText.State.Draft,
        2 => ReportText.State.Confirmed,
        3 => ReportText.State.Closed,
        4 => ReportText.State.Cancelled,
        _ => throw new InvalidOperationException("Unexpected order status.")
    };

    private static LocalText StockState(int? state) => (InventoryDocumentState)state.GetValueOrDefault() switch
    {
        InventoryDocumentState.Draft => ReturnUiTexts.Draft,
        InventoryDocumentState.Confirmed => ReturnUiTexts.Confirmed,
        InventoryDocumentState.Posted => ReturnUiTexts.Posted,
        InventoryDocumentState.Cancelled => ReturnUiTexts.Cancelled,
        InventoryDocumentState.Reversed => ReturnUiTexts.Reversed,
        _ => throw new InvalidOperationException("Unexpected stock document status.")
    };

    private static LocalText TransferStateText(int? state) => (TransferState)state.GetValueOrDefault() switch
    {
        TransferState.Draft => TransferText.Draft,
        TransferState.Confirmed => TransferText.Confirmed,
        TransferState.Dispatched => TransferText.Dispatched,
        TransferState.Received => TransferText.Received,
        TransferState.Cancelled => TransferText.Cancelled,
        TransferState.Reversed => TransferText.Reversed,
        _ => throw new InvalidOperationException("Unexpected transfer status.")
    };

    private static LocalText AdjustmentKind(int? kind) => (StockAdjustmentKind)kind.GetValueOrDefault() switch
    {
        StockAdjustmentKind.Positive => AdjustmentText.Positive,
        StockAdjustmentKind.Negative => AdjustmentText.Negative,
        StockAdjustmentKind.Scrap => AdjustmentText.Scrap,
        _ => throw new InvalidOperationException("Unexpected adjustment kind.")
    };

    private static LocalText ReturnKind(string? kind) => kind == CommercialReturns.PurchaseReturn
        ? ReturnUiTexts.PurchaseReturn : ReturnUiTexts.SalesReturn;

    internal static ValidationError Limit(ITextLocalizer localizer) => new("ExportLimit", ExportText.Limit.ToString(localizer));
}
