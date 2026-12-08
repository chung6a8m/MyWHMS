using System.Data;
using System.Globalization;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Reports;

public sealed class WarehouseReports(IRequestContext context)
{
    private const int PageLimit = 100;
    private const int ExportLimit = 10_000;
    private const int RecentOrderLineLimit = 30;
    private const string TextPrefix = "Site.WarehouseReports.";

    private static readonly Column[] stockColumns =
    [
        new("Warehouse", "Warehouse"), new("Product", "Product"), new("Unit", "Base unit"),
        new("OnHand", "On hand", "Quantity"), new("Reserved", "Reserved", "Quantity"),
        new("Available", "Available", "Quantity"), new("Value", "Inventory value", "Money")
    ];

    private static readonly Column[] movementColumns =
    [
        new("Warehouse", "Warehouse"), new("Product", "Product"), new("Unit", "Base unit"),
        new("In", "Inbound", "Quantity"), new("Out", "Outbound", "Quantity"),
        new("Net", "Net movement", "Quantity"), new("Value", "Inventory value", "Money")
    ];

    private static readonly Column[] transactionColumns =
    [
        new("LedgerId", "Ledger entry"), new("Warehouse", "Warehouse"), new("Product", "Product"), new("Unit", "Base unit"),
        new("Quantity", "Quantity", "Quantity"), new("Value", "Inventory value", "Money"),
        new("DocumentType", "Document type"), new("DocumentNumber", "Source document"),
        new("BusinessDate", "Posting business date", "Date"), new("DocumentDate", "Document date", "Date"),
        new("PostedAtUtc", "Posting time (UTC)", "Utc")
    ];

    private static readonly Column[] orderColumns =
    [
        new("Number", "Number"), new("Warehouse", "Warehouse"), new("Party", "Business partner"),
        new("DocumentDate", "Document date", "Date"), new("State", "State"), new("Subtotal", "Subtotal", "Money"),
        new("Tax", "Tax", "Money"), new("Total", "Total", "Money"), new("Currency", "Currency")
    ];

    private const string SelectedWarehouses = $"""
        WITH GrantedWarehouses AS (
            {WarehouseScope.ReadableWarehousesSql}
        ), SelectedWarehouses AS (
            SELECT Id, Name FROM GrantedWarehouses WHERE @WarehouseId IS NULL OR Id = @WarehouseId
        )
        """;

    private const string ScopedLedger = $"""
        {SelectedWarehouses}, ScopedLedger AS (
            SELECT movement.Id, movement.OperationId, movement.WarehouseId, movement.ProductId, movement.BaseUnitMeasureId,
                movement.QuantityDelta, movement.ValueDelta, operation.BusinessDate, operation.DocumentDate,
                operation.PostedAtUtc, operation.DocumentType, operation.ReversesOperationId
            FROM SelectedWarehouses AS warehouse
            INNER JOIN dbo.InventoryLedger AS movement ON movement.WarehouseId = warehouse.Id
            INNER JOIN dbo.InventoryOperation AS operation ON operation.OperationId = movement.OperationId
            WHERE (@FromDate IS NULL OR operation.BusinessDate >= CONVERT(date, @FromDate, 23))
                AND (@ToDate IS NULL OR operation.BusinessDate <= CONVERT(date, @ToDate, 23))
        )
        """;

    private const string ProductSearch = """
        (@Search IS NULL OR CHARINDEX(@Search, warehouse.Name) > 0 OR CHARINDEX(@Search, product.Name) > 0
            OR CHARINDEX(@Search, product.Number) > 0 OR CHARINDEX(@Search, unit.Name) > 0)
        """;

    private const string Paging = "OFFSET @Skip ROWS FETCH NEXT @Fetch ROWS ONLY;";

    private const string StockSql = $"""
        {SelectedWarehouses}
        SELECT warehouse.Name, product.Name, unit.Name,
            CONVERT(varchar(48), balance.OnHandQuantity), CONVERT(varchar(48), balance.ReservedQuantity),
            CONVERT(varchar(48), balance.OnHandQuantity - balance.ReservedQuantity), CONVERT(varchar(48), balance.InventoryValue)
        FROM SelectedWarehouses AS warehouse
        INNER JOIN dbo.InventoryBalance AS balance ON balance.WarehouseId = warehouse.Id
        INNER JOIN dbo.Product AS product ON product.Id = balance.ProductId
        INNER JOIN dbo.UnitMeasure AS unit ON unit.Id = balance.BaseUnitMeasureId
        WHERE {ProductSearch}
        ORDER BY warehouse.Name, product.Name, balance.WarehouseId, balance.ProductId {Paging}
        """;

    private const string MovementsSql = $"""
        {ScopedLedger}, Events AS (
            SELECT WarehouseId, ProductId, BaseUnitMeasureId, QuantityDelta, ValueDelta
            FROM ScopedLedger
            UNION ALL
            SELECT movement.WarehouseId, movement.ProductId, movement.BaseUnitMeasureId, CONVERT(decimal(19,6), 0), settlement.ValueDelta
            FROM ScopedLedger AS movement
            INNER JOIN dbo.InventoryValueAdjustment AS settlement ON settlement.ReceiptLedgerId = movement.Id
        ), Totals AS (
            SELECT WarehouseId, ProductId, BaseUnitMeasureId,
                SUM(CASE WHEN QuantityDelta > 0 THEN QuantityDelta ELSE 0 END) AS Inbound,
                SUM(CASE WHEN QuantityDelta < 0 THEN -QuantityDelta ELSE 0 END) AS Outbound,
                SUM(QuantityDelta) AS Net,
                CASE WHEN COUNT_BIG(ValueDelta) = COUNT_BIG(*) THEN SUM(ValueDelta) END AS InventoryValue
            FROM Events
            GROUP BY WarehouseId, ProductId, BaseUnitMeasureId
        )
        SELECT warehouse.Name, product.Name, unit.Name,
            CONVERT(varchar(48), totals.Inbound), CONVERT(varchar(48), totals.Outbound), CONVERT(varchar(48), totals.Net),
            CONVERT(varchar(48), totals.InventoryValue)
        FROM Totals AS totals
        INNER JOIN SelectedWarehouses AS warehouse ON warehouse.Id = totals.WarehouseId
        INNER JOIN dbo.Product AS product ON product.Id = totals.ProductId
        INNER JOIN dbo.UnitMeasure AS unit ON unit.Id = totals.BaseUnitMeasureId
        WHERE {ProductSearch}
        ORDER BY warehouse.Name, product.Name, totals.WarehouseId, totals.ProductId, totals.BaseUnitMeasureId {Paging}
        """;

    private const string TransactionsSql = $"""
        {ScopedLedger}
        SELECT CONVERT(varchar(20), movement.Id), warehouse.Name, product.Name, unit.Name,
            CONVERT(varchar(48), movement.QuantityDelta),
            CASE WHEN movement.ValueDelta IS NOT NULL THEN CONVERT(varchar(48), valuation.Total) END,
            movement.DocumentType, visible.Number, movement.BusinessDate, visible.DocumentDate, movement.PostedAtUtc
        FROM ScopedLedger AS movement
        INNER JOIN SelectedWarehouses AS warehouse ON warehouse.Id = movement.WarehouseId
        INNER JOIN dbo.Product AS product ON product.Id = movement.ProductId
        INNER JOIN dbo.UnitMeasure AS unit ON unit.Id = movement.BaseUnitMeasureId
        LEFT JOIN dbo.InventoryOperation AS original ON original.OperationId = movement.ReversesOperationId
        LEFT JOIN dbo.InventoryDocument AS document ON document.PostedOperationId = COALESCE(original.OperationId, movement.OperationId)
        LEFT JOIN dbo.PurchaseReceipt AS receipt ON receipt.DocumentId = document.Id
        LEFT JOIN dbo.SalesDelivery AS delivery ON delivery.DocumentId = document.Id
        LEFT JOIN dbo.CommercialReturn AS returned ON returned.DocumentId = document.Id
        LEFT JOIN dbo.StockAdjustment AS adjustment ON adjustment.DocumentId = document.Id
        LEFT JOIN dbo.StockCount AS counted ON counted.VarianceDocumentId = document.Id
        LEFT JOIN dbo.WarehouseTransferCommand AS transferCommand ON transferCommand.OperationId = movement.OperationId
        LEFT JOIN dbo.WarehouseTransfer AS transfer ON transfer.Id = transferCommand.TransferId
        LEFT JOIN GrantedWarehouses AS sourceScope ON sourceScope.Id = transfer.SourceWarehouseId
        LEFT JOIN GrantedWarehouses AS destinationScope ON destinationScope.Id = transfer.DestinationWarehouseId
        CROSS APPLY (VALUES (CASE WHEN transfer.Id IS NOT NULL
            OR COALESCE(original.DocumentType, movement.DocumentType) IN ('TransferOut', 'TransferIn', 'Transfer') THEN 1 ELSE 0 END)) AS kind(IsTransfer)
        CROSS APPLY (VALUES (CASE
            WHEN kind.IsTransfer = 1 AND (sourceScope.Id IS NULL OR destinationScope.Id IS NULL) THEN 0
            WHEN EXISTS (
                SELECT 1 FROM dbo.InventoryLedger AS sourceMovement
                WHERE sourceMovement.OperationId = COALESCE(original.OperationId, movement.OperationId)
                    AND NOT EXISTS (SELECT 1 FROM GrantedWarehouses AS sourceLeg WHERE sourceLeg.Id = sourceMovement.WarehouseId)
            ) THEN 0 ELSE 1 END)) AS access(CanShowSource)
        CROSS APPLY (VALUES (
            CASE WHEN access.CanShowSource = 1 THEN
                COALESCE(transfer.Number, receipt.Number, delivery.Number, returned.Number, adjustment.Number, counted.Number) END,
            CASE WHEN access.CanShowSource = 1 THEN movement.DocumentDate END
        )) AS visible(Number, DocumentDate)
        CROSS APPLY (
            SELECT SUM(events.ValueDelta) AS Total
            FROM (
                SELECT movement.ValueDelta AS ValueDelta
                UNION ALL
                SELECT settlement.ValueDelta FROM dbo.InventoryValueAdjustment AS settlement WHERE settlement.ReceiptLedgerId = movement.Id
            ) AS events
        ) AS valuation
        WHERE {ProductSearch} OR CHARINDEX(@Search, visible.Number) > 0 OR CHARINDEX(@Search, movement.DocumentType) > 0
        ORDER BY movement.BusinessDate DESC, movement.Id DESC {Paging}
        """;

    private const string DashboardSql = $"""
        {ScopedLedger}, StockTotals AS (
            SELECT balance.WarehouseId, COUNT_BIG(*) AS StockItems,
                COUNT_BIG(*) - COUNT_BIG(balance.InventoryValue) AS UnvaluedItems, SUM(balance.InventoryValue) AS InventoryValue
            FROM SelectedWarehouses AS warehouse
            INNER JOIN dbo.InventoryBalance AS balance ON balance.WarehouseId = warehouse.Id
            GROUP BY balance.WarehouseId
        ), PurchaseTotals AS (
            SELECT header.WarehouseId, COUNT_BIG(*) AS OpenOrders
            FROM SelectedWarehouses AS warehouse
            INNER JOIN dbo.PurchaseOrder AS header ON header.WarehouseId = warehouse.Id
            WHERE header.State = 2
            GROUP BY header.WarehouseId
        ), SalesTotals AS (
            SELECT header.WarehouseId, COUNT_BIG(*) AS OpenOrders
            FROM SelectedWarehouses AS warehouse
            INNER JOIN dbo.SalesOrder AS header ON header.WarehouseId = warehouse.Id
            WHERE header.State = 2
            GROUP BY header.WarehouseId
        ), LedgerTotals AS (
            SELECT WarehouseId, COUNT_BIG(*) AS PostedMovements FROM ScopedLedger GROUP BY WarehouseId
        )
        SELECT warehouse.Id AS WarehouseId, warehouse.Name AS WarehouseName,
            CASE WHEN COALESCE(stock.UnvaluedItems, 0) = 0 THEN CONVERT(varchar(48), COALESCE(stock.InventoryValue, 0)) END AS InventoryValue,
            COALESCE(stock.UnvaluedItems, 0) AS UnvaluedItems, COALESCE(stock.StockItems, 0) AS StockItems,
            COALESCE(purchase.OpenOrders, 0) AS OpenPurchaseOrders, COALESCE(sales.OpenOrders, 0) AS OpenSalesOrders,
            COALESCE(ledger.PostedMovements, 0) AS PostedMovements
        FROM SelectedWarehouses AS warehouse
        LEFT JOIN StockTotals AS stock ON stock.WarehouseId = warehouse.Id
        LEFT JOIN PurchaseTotals AS purchase ON purchase.WarehouseId = warehouse.Id
        LEFT JOIN SalesTotals AS sales ON sales.WarehouseId = warehouse.Id
        LEFT JOIN LedgerTotals AS ledger ON ledger.WarehouseId = warehouse.Id
        WHERE @Search IS NULL OR CHARINDEX(@Search, warehouse.Name) > 0
        ORDER BY warehouse.Name, warehouse.Id;
        """;

    private static readonly string dashboardClassificationSql = $"""
        {SelectedWarehouses}, ClassifiedLines AS (
            {ClassificationLinesSql("PurchaseOrder", "Vendor")}
            UNION ALL
            {ClassificationLinesSql("SalesOrder", "Customer")}
        )
        SELECT Kind, ClassificationName, State, UnitName, CONVERT(varchar(48), SUM(Quantity))
        FROM ClassifiedLines
        GROUP BY Kind, ClassificationId, ClassificationName, State, UnitId, UnitName
        ORDER BY Kind, ClassificationName, ClassificationId, State, UnitName, UnitId;
        """;

    private static string ClassificationLinesSql(string order, string partner) => $"""
        SELECT classification.Kind, classification.ClassificationId, classification.ClassificationName,
            header.State, unit.Id AS UnitId, unit.Name AS UnitName, line.Quantity
        FROM SelectedWarehouses AS warehouse
        INNER JOIN dbo.{order} AS header ON header.WarehouseId = warehouse.Id
        INNER JOIN dbo.{order}Line AS line ON line.{order}Id = header.Id
        INNER JOIN dbo.Product AS product ON product.Id = line.ProductId AND product.Physical = 1
        INNER JOIN dbo.UnitMeasure AS unit ON unit.Id = line.UnitMeasureId
        INNER JOIN dbo.{partner} AS party ON party.Id = header.{partner}Id
        INNER JOIN dbo.{partner}Group AS partyGroup ON partyGroup.Id = party.{partner}GroupId
        INNER JOIN dbo.{partner}Category AS partyCategory ON partyCategory.Id = party.{partner}CategoryId
        CROSS APPLY (VALUES
            ('{partner}Group', partyGroup.Id, partyGroup.Name),
            ('{partner}Category', partyCategory.Id, partyCategory.Name)
        ) AS classification(Kind, ClassificationId, ClassificationName)
        WHERE (@FromDate IS NULL OR header.OrderDate >= CONVERT(date, @FromDate, 23))
            AND (@ToDate IS NULL OR header.OrderDate <= CONVERT(date, @ToDate, 23))
            AND (@Search IS NULL OR CHARINDEX(@Search, warehouse.Name) > 0)
        """;

    private static readonly string dashboardSql = string.Join("\n", DashboardSql, dashboardClassificationSql,
        RecentOrderLinesSql("PurchaseOrder", "Vendor"), RecentOrderLinesSql("SalesOrder", "Customer"));

    private static string RecentOrderLinesSql(string order, string partner) => $"""
        {SelectedWarehouses}
        SELECT TOP ({RecentOrderLineLimit}) CONVERT(varchar(20), header.Id), CONVERT(varchar(20), line.LineId),
            header.Number, CONVERT(varchar(10), header.OrderDate, 23), warehouse.Id, warehouse.Name, party.Name,
            product.Name, unit.Name, CONVERT(varchar(40), line.Quantity), CONVERT(varchar(40), line.UnitPrice), header.ConfirmedCurrency
        FROM SelectedWarehouses AS warehouse
        INNER JOIN dbo.{order} AS header ON header.WarehouseId = warehouse.Id
        INNER JOIN dbo.{order}Line AS line ON line.{order}Id = header.Id
        INNER JOIN dbo.{partner} AS party ON party.Id = header.{partner}Id
        INNER JOIN dbo.Product AS product ON product.Id = line.ProductId
        INNER JOIN dbo.UnitMeasure AS unit ON unit.Id = line.UnitMeasureId
        WHERE header.State = 2
            AND (@FromDate IS NULL OR header.OrderDate >= CONVERT(date, @FromDate, 23))
            AND (@ToDate IS NULL OR header.OrderDate <= CONVERT(date, @ToDate, 23))
            AND (@Search IS NULL OR CHARINDEX(@Search, warehouse.Name) > 0)
        ORDER BY header.OrderDate DESC, header.Id DESC, line.LineId;
        """;

    public WarehouseReportResponse List(IDbConnection connection, WarehouseReportRequest request, bool export = false)
    {
        var userId = new WarehouseScope(context).ReadQueryUserId(WarehousePermissionKeys.View);
        if (export)
            context.Permissions.ValidatePermission(WarehousePermissionKeys.Export, context.Localizer);
        var parameters = Filters(userId, request);
        var (columns, sql) = request.Report switch
        {
            "Stock" when request.FromDate is null && request.ToDate is null => (stockColumns, StockSql),
            "Movements" => (movementColumns, MovementsSql),
            "Transactions" => (transactionColumns, TransactionsSql),
            "Purchasing" => (orderColumns, OrderSql("PurchaseOrder", "Vendor", "VendorId")),
            "Sales" => (orderColumns, OrderSql("SalesOrder", "Customer", "CustomerId")),
            _ => throw InvalidRequest()
        };

        var limit = export ? ExportLimit : request.Take == 0 ? PageLimit : Math.Min(request.Take, PageLimit);
        parameters["@Skip"] = export ? 0 : request.Skip;
        parameters["@Fetch"] = limit + 1;

        var settings = ReadSettings(connection);
        using var reader = SqlHelper.ExecuteReader(connection, sql, parameters);
        var rows = new List<WarehouseReportRow>();
        while (rows.Count < limit && reader.Read())
        {
            var cells = new string?[columns.Length];
            for (var index = 0; index < cells.Length; index++)
                cells[index] = ReadValue(reader, index, columns[index]);
            rows.Add(new() { Values = cells });
        }
        var hasMore = rows.Count == limit && reader.Read();
        if (export && hasMore)
            throw Error("ExportLimit", "The report exceeds 10,000 rows. Narrow the filters before exporting.");

        return new()
        {
            Currency = settings.Currency,
            DisplayDecimals = settings.DisplayDecimals,
            HasMore = hasMore,
            Rows = [.. rows],
            Columns = [.. columns.Select(column => new WarehouseReportColumn
            {
                Key = column.Key,
                Format = column.Format,
                Title = Localize("Column." + column.Key, column.Title)
            })]
        };
    }

    public WarehouseReportOptionsResponse Options(IDbConnection connection)
    {
        var userId = new WarehouseScope(context).ReadQueryUserId(WarehousePermissionKeys.View);
        return new()
        {
            Warehouses = [.. connection.Query<WarehouseReportWarehouse>(
                WarehouseScope.ReadableWarehousesSql + "\nORDER BY scopeWarehouse.Name, scopeWarehouse.Id;", new { ScopeUserId = userId })]
        };
    }

    public WarehouseDashboardResponse Dashboard(IDbConnection connection, WarehouseReportRequest request)
    {
        var userId = new WarehouseScope(context).ReadQueryUserId(WarehousePermissionKeys.View);
        var parameters = Filters(userId, request);
        var settings = ReadSettings(connection);
        using var reader = SqlHelper.ExecuteReader(connection, dashboardSql, parameters);
        var warehouses = new List<WarehouseDashboardRow>();
        while (reader.Read())
            warehouses.Add(new()
            {
                WarehouseId = reader.GetInt32(0),
                WarehouseName = reader.GetString(1),
                InventoryValue = reader.IsDBNull(2) ? null : reader.GetString(2),
                UnvaluedItems = ReadCount(reader, 3),
                StockItems = ReadCount(reader, 4),
                OpenPurchaseOrders = ReadCount(reader, 5),
                OpenSalesOrders = ReadCount(reader, 6),
                PostedMovements = ReadCount(reader, 7)
            });

        var classifications = new List<WarehouseDashboardClassification>();
        if (reader.NextResult())
        {
            while (reader.Read())
                classifications.Add(new()
                {
                    Kind = reader.GetString(0),
                    Name = reader.GetString(1),
                    State = reader.GetByte(2),
                    Unit = reader.GetString(3),
                    Quantity = reader.GetString(4)
                });
        }

        return new()
        {
            Currency = settings.Currency, DisplayDecimals = settings.DisplayDecimals,
            Warehouses = [.. warehouses], PartnerClassifications = [.. classifications],
            RecentPurchaseLines = ReadRecentOrderLines(reader), RecentSalesLines = ReadRecentOrderLines(reader)
        };
    }

    private static WarehouseDashboardOrderLine[] ReadRecentOrderLines(IDataReader reader)
    {
        var lines = new List<WarehouseDashboardOrderLine>();
        if (reader.NextResult())
        {
            while (reader.Read())
                lines.Add(new()
                {
                    OrderId = reader.GetString(0), LineId = reader.GetString(1), OrderNumber = reader.GetString(2),
                    OrderDate = reader.GetString(3), WarehouseId = reader.GetInt32(4), WarehouseName = reader.GetString(5),
                    Partner = reader.GetString(6), Product = reader.GetString(7), Unit = reader.GetString(8),
                    Quantity = reader.GetString(9), UnitPrice = reader.GetString(10), Currency = reader.GetString(11)
                });
        }
        return [.. lines];
    }

    private static string OrderSql(string table, string partnerTable, string partnerKey) => $"""
        {SelectedWarehouses}
        SELECT header.Number, warehouse.Name, party.Name, header.OrderDate, CONVERT(varchar(3), header.State),
            CONVERT(varchar(48), header.Subtotal), CONVERT(varchar(48), header.TaxAmount), CONVERT(varchar(48), header.Total),
            header.ConfirmedCurrency
        FROM SelectedWarehouses AS warehouse
        INNER JOIN dbo.{table} AS header ON header.WarehouseId = warehouse.Id
        INNER JOIN dbo.{partnerTable} AS party ON party.Id = header.{partnerKey}
        WHERE (@FromDate IS NULL OR header.OrderDate >= CONVERT(date, @FromDate, 23))
            AND (@ToDate IS NULL OR header.OrderDate <= CONVERT(date, @ToDate, 23))
            AND (@Search IS NULL OR CHARINDEX(@Search, warehouse.Name) > 0 OR CHARINDEX(@Search, header.Number) > 0
                OR CHARINDEX(@Search, party.Name) > 0 OR CHARINDEX(@Search, party.Number) > 0)
        ORDER BY header.OrderDate DESC, header.Id DESC {Paging}
        """;

    private Dictionary<string, object?> Filters(int? userId, WarehouseReportRequest? request)
    {
        if (request is null || request.WarehouseId is <= 0 || request.Skip < 0 || request.Take < 0 ||
            request.ContainsText is { Length: > 200 } || request.ContainsText?.Any(char.IsControl) == true)
            throw InvalidRequest();

        var from = ParseDate(request.FromDate);
        var to = ParseDate(request.ToDate);
        if (from > to)
            throw InvalidRequest();
        return new()
        {
            ["@ScopeUserId"] = userId,
            ["@WarehouseId"] = request.WarehouseId,
            ["@FromDate"] = request.FromDate,
            ["@ToDate"] = request.ToDate,
            ["@Search"] = string.IsNullOrWhiteSpace(request.ContainsText) ? null : request.ContainsText.Trim()
        };
    }

    private DateOnly? ParseDate(string? value)
    {
        if (value is null)
            return null;
        if (DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
            return date;
        throw InvalidRequest();
    }

    private string? ReadValue(IDataReader reader, int index, Column column)
    {
        if (reader.IsDBNull(index))
            return null;
        if (column.Format == "Date")
            return reader.GetDateTime(index).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (column.Format == "Utc")
            return reader.GetDateTime(index).ToString("yyyy-MM-dd'T'HH:mm:ss.fffffff'Z'", CultureInfo.InvariantCulture);

        var value = reader.GetString(index);
        if (column.Key == "State")
        {
            var state = value switch { "1" => "Draft", "2" => "Confirmed", "3" => "Closed", "4" => "Cancelled", _ => value };
            return Localize("State." + state, state);
        }
        if (column.Key == "DocumentType")
            return Localize("DocumentType." + value, value switch
            {
                "GoodsReceive" => "Goods receipt", "Delivery" => "Sales delivery", "PurchaseReturn" => "Purchase return",
                "SalesReturn" => "Sales return", "TransferOut" => "Transfer dispatch", "TransferIn" => "Transfer receipt",
                "InventoryReversal" => "Inventory reversal", "PositiveAdjustment" => "Positive adjustment",
                "NegativeAdjustment" => "Negative adjustment", "Scrapping" => "Scrap", "StockCountVariance" => "Stock count variance",
                _ => value
            });
        return value;
    }

    private int ReadCount(IDataReader reader, int index)
    {
        var count = reader.GetInt64(index);
        if (count > int.MaxValue)
            throw Error("ResultTooLarge", "The dashboard count is too large. Narrow the warehouse or dates.");
        return (int)count;
    }

    private static DisplaySettings ReadSettings(IDbConnection connection) => connection.Query<DisplaySettings>(
        "SELECT BaseCurrency AS Currency, CONVERT(int, DisplayDecimals) AS DisplayDecimals FROM dbo.CompanySettings WHERE Id = 1;").Single();

    private ValidationError InvalidRequest() => Error("InvalidRequest", "Enter valid report filters.");

    private ValidationError Error(string code, string fallback) => new(code, Localize("Validation." + code, fallback));

    private string Localize(string key, string fallback) => context.Localizer.TryGet(TextPrefix + key) ?? fallback;

    private sealed record Column(string Key, string Title, string Format = "Text");
    private sealed record DisplaySettings(string Currency, int DisplayDecimals);
}
