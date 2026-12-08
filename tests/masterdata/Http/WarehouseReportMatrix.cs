using System.Globalization;
using System.IO.Compression;
using System.Net;
using System.Text.Json;
using System.Xml.Linq;
using Microsoft.Data.SqlClient;

internal static class WarehouseReportMatrix
{
    private const string Path = "Reports/WarehouseReport";
    private const string Grant = "WarehouseSecurity/UserWarehouseGrant";
    private const string Purchase = "Purchasing/PurchaseOrder";
    private const string Receipt = "Purchasing/PurchaseReceipt";
    private const string Sales = "Sales/SalesOrder";
    private const string Delivery = "Sales/SalesDelivery";
    private const string Transfer = "Transfers/WarehouseTransfer";
    private const string Adjustment = "Adjustments/StockAdjustment";
    private const string Date = "2026-12-07";
    private const string LegacyDate = "2026-12-01";
    private const string LegacyProduct = "=05B historical unvalued";
    private const string ExactProduct = "05B exact stock";
    private const string SettledProduct = "05B settled deficit";
    private const string MixedProduct = "05B mixed adjustment stock";
    private const string ZeroValueProduct = "05R zero value stock";
    private const string AllowedName = "05B Main Warehouse";
    private const string SecondaryName = "05B Second Warehouse";
    private const string HiddenName = "05B Hidden Warehouse";
    private const string Reason = "05B report ledger fixture";
    private static readonly string[] Tabs = ["Stock", "Movements", "Transactions", "Purchasing", "Sales"];
    private static readonly string[] RecentFields = ["RecentPurchaseLines", "RecentSalesLines"];

    internal static async Task<BrowserFixture> Run(Session admin, Session actor, int adminId, int actorId, string database,
        CancellationToken token)
    {
        var options = await admin.Post(Path + "/Options", new { });
        Check("the native warehouse report options endpoint exposes scoped choices", options.Success &&
            options.Value.TryGetProperty("Warehouses", out var warehouses) && warehouses.ValueKind == JsonValueKind.Array, options);
        var grants = Require(await admin.Post(Grant + "/List", new { }), "read fixture grants");
        foreach (var row in Items(grants, "Entities").Where(row => row.GetProperty("UserId").GetInt32() == actorId))
            Require(await admin.Post(Grant + "/Delete", new { EntityId = row.GetProperty("Id").GetInt32() }), "clear prior fixture grants");
        if (!Items(grants, "Entities").Any(row => row.GetProperty("UserId").GetInt32() == adminId && row.GetProperty("AllWarehouses").GetBoolean()))
            await AddGrant(adminId, null);

        int first = await Create("MasterData/Warehouse", new { Name = AllowedName });
        int second = await Create("MasterData/Warehouse", new { Name = SecondaryName });
        int hidden = await Create("MasterData/Warehouse", new { Name = HiddenName });
        int firstGrant = await AddGrant(actorId, first);
        int secondGrant = await AddGrant(actorId, second);
        int unit = await Create("MasterData/UnitMeasure", new { Name = "05B reporting each" });
        int group = await Create("MasterData/ProductGroup", new { Name = "05B products" });
        int exact = await Product(ExactProduct);
        int legacy = await Product(LegacyProduct);
        int settled = await Product(SettledProduct);
        int mixedProduct = await Product(MixedProduct);
        int zeroValue = await Product(ZeroValueProduct);
        int vendor = await Partner("Vendor");
        int customer = await Partner("Customer");
        int tax = await Create("Settings/Tax", new { Name = "05B report tax", PercentageText = "7.125001" });
        int carton = await Create("MasterData/UnitMeasure", new { Name = "06A reporting case" });
        int serviceItem = await Product("06A nonphysical service", physical: false);
        Require(await admin.Post(Purchase + "/Create", new
        {
            WarehouseId = first, VendorId = vendor, OrderDate = Date,
            Lines = new[]
            {
                new { LineId = "1", ProductId = exact, UnitMeasureId = carton, Quantity = "0.250001", UnitPrice = "1" },
                new { LineId = "2", ProductId = serviceItem, UnitMeasureId = unit, Quantity = "19", UnitPrice = "1" }
            }
        }), "create draft classification fixture with mixed order units and nonphysical line");

        const string maxPrecisionQuantity = "1234567890123.123456";
        var mainOrder = await Buy(first, exact, maxPrecisionQuantity, "1.234567");
        await Buy(first, exact, "1", "4", receive: false);
        await Buy(second, settled, "2", "3");
        await Buy(second, zeroValue, "2", "0");
        await Buy(hidden, exact, "4.500001", "8.123456");
        var sale = await Sell(first, exact, "2.345678", "0.123456");
        await Sell(hidden, exact, "2", "0.654321");
        var transferNumber = await TransferAndReverse(first, hidden, exact);
        var mixedNumber = await AdjustAndReverse(first, hidden, mixedProduct);

        await using var sql = new SqlConnection(database);
        await sql.OpenAsync(token);
        using (var historical = new SqlCommand("""
            INSERT dbo.InventoryOperation(OperationId, DocumentType, DocumentId, BusinessDate, BaseCurrency, PostedAtUtc)
            SELECT @operation, 'ReportFixtureLegacy', 1, @date, BaseCurrency, CONVERT(datetime2(7), '2026-12-01T01:02:03.1234567')
            FROM dbo.CompanySettings WHERE Id = 1;
            INSERT dbo.InventoryLedger(OperationId, LineId, WarehouseId, ProductId, BaseUnitMeasureId, QuantityDelta)
            VALUES (@operation, 1, @warehouse, @product, @unit, 4.123456);
            INSERT dbo.InventoryBalance(WarehouseId, ProductId, BaseUnitMeasureId, OnHandQuantity)
            VALUES (@warehouse, @product, @unit, 4.123456);
            INSERT dbo.InventoryNegativePolicy(WarehouseId, ProductId, AllowNegative) VALUES (@policyWarehouse, @policyProduct, 1);
            """, sql))
        {
            historical.Parameters.AddWithValue("@operation", Guid.NewGuid());
            historical.Parameters.AddWithValue("@date", LegacyDate);
            historical.Parameters.AddWithValue("@warehouse", second);
            historical.Parameters.AddWithValue("@product", legacy);
            historical.Parameters.AddWithValue("@unit", unit);
            historical.Parameters.AddWithValue("@policyWarehouse", first);
            historical.Parameters.AddWithValue("@policyProduct", settled);
            await historical.ExecuteNonQueryAsync(token);
        }
        await Buy(first, settled, "2", "6");
        var negative = Identity(Require(await admin.Post(Adjustment + "/Create", new
        {
            Kind = 2, DocumentDate = Date, Reason,
            Lines = new[] { new { WarehouseId = first, ProductId = settled, UnitMeasureId = unit, Quantity = "3" } }
        }), "create controlled negative adjustment"));
        negative = await Change(Adjustment, "Confirm", negative);
        await Post(Adjustment, negative);
        await Buy(first, settled, "1", "5");

        actor.SetCulture("en-US");
        await Permissions("Export");
        foreach (var action in new[] { "Options", "List", "Dashboard", "Export" })
        {
            var denied = await actor.Post(Path + "/" + action, new { Report = "Stock" });
            Check(action + " denies exporting authority without View", denied.ErrorCode == "AccessDenied", denied);
        }
        using (var noView = await actor.Get(PrintUrl("Stock", first)))
            Check("direct Print requires View as well as Export", !noView.IsSuccessStatusCode);
        await Permissions("View");
        var deniedExport = await actor.Post(Path + "/Export", new { Report = "Stock", WarehouseId = first });
        Check("View alone does not allow XLSX export", deniedExport.ErrorCode == "AccessDenied", deniedExport);
        using (var noExport = await actor.Get(PrintUrl("Stock", first)))
            Check("View alone does not allow the printable endpoint", !noExport.IsSuccessStatusCode);
        await Permissions("View", "Export");
        Check("warehouse choices contain exactly the two current grants", (await Options()).SetEquals([first, second]));

        foreach (string report in Tabs)
        {
            var visible = await List(report);
            Check(report + " contains no row from the ungranted warehouse", visible.Rows.Length > 0 &&
                visible.Rows.All(row => visible.Cell(row, "Warehouse") is AllowedName or SecondaryName));
            var unauthorized = await List(report, hidden);
            var nonexistent = await List(report, int.MaxValue);
            Check(report + " returns the same empty page for an ungranted or nonexistent warehouse",
                unauthorized.Rows.Length == 0 && nonexistent.Rows.Length == 0 && !unauthorized.HasMore && !nonexistent.HasMore &&
                unauthorized.Columns.Select(column => column.Key).SequenceEqual(nonexistent.Columns.Select(column => column.Key)));
        }

        var stock = await List("Stock", first);
        var projected = await ReadSql("""
            SELECT product.Name, balance.OnHandQuantity, balance.ReservedQuantity, balance.InventoryValue
            FROM dbo.InventoryBalance AS balance JOIN dbo.Product AS product ON product.Id = balance.ProductId
            WHERE balance.WarehouseId = @warehouse;
            """, first);
        Check("stock rows contain exactly the independently queried projection keys", stock.Rows.Length == projected.Count);
        foreach (var projection in projected)
        {
            var row = stock.Rows.Single(row => stock.Cell(row, "Product") == (string)projection[0]!);
            var onHand = (decimal)projection[1]!;
            var reserved = (decimal)projection[2]!;
            Check($"stock exact on-hand, reservations, availability and value reconcile for {projection[0]}",
                stock.Decimal(row, "OnHand") == onHand && stock.Decimal(row, "Reserved") == reserved &&
                stock.Decimal(row, "Available") == onHand - reserved && stock.Decimal(row, "Value") == (decimal?)projection[3]);
        }
        var exactRow = stock.Rows.Single(row => stock.Cell(row, "Product") == ExactProduct);
        Check("high-precision stock transport preserves all six fractional digits beyond JavaScript safe integer range",
            stock.Cell(exactRow, "OnHand") == "1234567890123.000000" && stock.Cell(exactRow, "Reserved") == "2.222222" &&
            stock.Cell(exactRow, "Available") == "1234567890120.777778");

        var movements = await List("Movements", first);
        var sums = await ReadSql("""
            SELECT product.Name, SUM(CASE WHEN ledger.QuantityDelta > 0 THEN ledger.QuantityDelta ELSE 0 END),
                 SUM(CASE WHEN ledger.QuantityDelta < 0 THEN -ledger.QuantityDelta ELSE 0 END), SUM(ledger.QuantityDelta),
                 CASE WHEN COUNT_BIG(*) <> COUNT_BIG(ledger.ValueDelta) THEN NULL ELSE SUM(ledger.ValueDelta) END,
                 SUM(COALESCE(settlement.ValueDelta,0))
            FROM dbo.InventoryLedger AS ledger JOIN dbo.Product AS product ON product.Id = ledger.ProductId
            OUTER APPLY (SELECT SUM(ValueDelta) AS ValueDelta FROM dbo.InventoryValueAdjustment WHERE ReceiptLedgerId = ledger.Id) AS settlement
            WHERE ledger.WarehouseId = @warehouse GROUP BY product.Name;
            """, first);
        Check("movement report returns one warehouse/product/unit row per SQL aggregate", movements.Rows.Length == sums.Count);
        foreach (var sum in sums)
        {
            var row = movements.Rows.Single(row => movements.Cell(row, "Product") == (string)sum[0]!);
            Check($"movement report reconciles signed and gross quantities plus valuation adjustments for {sum[0]}",
                movements.Decimal(row, "In") == (decimal)sum[1]! && movements.Decimal(row, "Out") == (decimal)sum[2]! &&
                movements.Decimal(row, "Net") == (decimal)sum[3]! &&
                movements.Decimal(row, "Value") == ((decimal?)sum[4] + (decimal)sum[5]!));
        }
        var settledFacts = sums.Single(row => (string)row[0]! == SettledProduct);
        Check("the valuation fixture actually includes a settlement omitted by a ledger-only value sum",
            (decimal)settledFacts[4]! == -1m && (decimal)settledFacts[5]! == 1m);

        var legacyStock = await List("Stock", second, text: LegacyProduct);
        Check("unknown legacy stock value stays null while quantity remains exact", legacyStock.Rows.Length == 1 &&
            legacyStock.Cell(legacyStock.Rows[0], "OnHand") == "4.123456" && legacyStock.Cell(legacyStock.Rows[0], "Value") is null);
        var legacyMove = await List("Movements", second, LegacyDate, LegacyDate);
        Check("single-day movement includes the unvalued historical quantity and keeps its value unknown",
            legacyMove.Rows.Length == 1 && legacyMove.Cell(legacyMove.Rows[0], "Net") == "4.123456" &&
            legacyMove.Cell(legacyMove.Rows[0], "Value") is null);
        var legacyTransactions = await List("Transactions", second, LegacyDate, LegacyDate);
        Check("inclusive stock business date filters independent of document date and recorded UTC time",
            legacyTransactions.Rows.Length == 1 && legacyTransactions.Cell(legacyTransactions.Rows[0], "BusinessDate") == LegacyDate &&
            legacyTransactions.Cell(legacyTransactions.Rows[0], "DocumentDate") is null &&
            legacyTransactions.Cell(legacyTransactions.Rows[0], "Value") is null &&
            DateTimeOffset.Parse(legacyTransactions.Cell(legacyTransactions.Rows[0], "PostedAtUtc")!, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal).UtcDateTime == new DateTime(2026, 12, 1, 1, 2, 3, DateTimeKind.Utc).AddTicks(1234567));

        var transactions = await List("Transactions", first);
        var ledger = await ReadSql("""
            SELECT ledger.Id, ledger.QuantityDelta, ledger.ValueDelta, adjustment.ValueDelta
            FROM dbo.InventoryLedger AS ledger
            OUTER APPLY (SELECT SUM(ValueDelta) ValueDelta FROM dbo.InventoryValueAdjustment WHERE ReceiptLedgerId = ledger.Id) AS adjustment
            WHERE ledger.WarehouseId = @warehouse;
            """, first);
        Check("transaction report retains every immutable ledger line, including compensations", transactions.Rows.Length == ledger.Count);
        foreach (var line in ledger)
        {
            var row = transactions.Rows.Single(row => transactions.Cell(row, "LedgerId") == Convert.ToString(line[0], CultureInfo.InvariantCulture));
            Check($"transaction {(long)line[0]!} agrees with the independently read signed quantity and net value",
                transactions.Decimal(row, "Quantity") == (decimal)line[1]! && transactions.Decimal(row, "Value") ==
                ((decimal?)line[2] + ((decimal?)line[3] ?? 0m)));
        }
        var transferRows = transactions.Rows.Where(row => transactions.Cell(row, "Product") == ExactProduct &&
            transactions.Cell(row, "DocumentNumber") is null).ToArray();
        Check("single-side transfer movements and compounding reversal remain in own ledger without counterpart source metadata",
            transferRows.Length == 2 && transferRows.All(row => transactions.Cell(row, "DocumentDate") is null) &&
            transferRows.Sum(row => transactions.Decimal(row, "Quantity")) == 0);
        Check("search does not discover an ungranted route from its document number",
            (await List("Transactions", first, text: transferNumber)).Rows.Length == 0);
        var mixedRows = transactions.Rows.Where(row => transactions.Cell(row, "Product") == MixedProduct).ToArray();
        Check("cross-warehouse adjustment and compensation retain only their own quantities without source metadata",
            mixedRows.Length == 2 && mixedRows.All(row => transactions.Cell(row, "DocumentNumber") is null &&
                transactions.Cell(row, "DocumentDate") is null) && mixedRows.Sum(row => transactions.Decimal(row, "Quantity")) == 0 &&
            (await List("Transactions", first, text: mixedNumber)).Rows.Length == 0);
        int hiddenGrant = await AddGrant(actorId, hidden);
        var fullRoute = await List("Transactions", first, text: transferNumber);
        Check("the same caller with both grants can resolve both the original and compensation transfer identifiers",
            fullRoute.Rows.Length == 2 && fullRoute.Rows.All(row => fullRoute.Cell(row, "DocumentNumber") == transferNumber));
        var fullAdjustment = await List("Transactions", first, text: mixedNumber);
        Check("both grants also reveal the original adjustment number on its local movement and compensation",
            fullAdjustment.Rows.Length == 2 && fullAdjustment.Rows.All(row => fullAdjustment.Cell(row, "DocumentNumber") == mixedNumber));
        Require(await admin.Post(Grant + "/Delete", new { EntityId = hiddenGrant }), "remove counterpart scope again");

        var pageOne = await List("Transactions", first, skip: 0, take: 1);
        var pageTwo = await List("Transactions", first, skip: 1, take: 1);
        Check("row limit and stable offset page preserve unique ordered ledger IDs", pageOne.HasMore && pageTwo.HasMore &&
            pageOne.Rows.Length == 1 && pageTwo.Rows.Length == 1 && pageOne.Cell(pageOne.Rows[0], "LedgerId") == transactions.Cell(transactions.Rows[0], "LedgerId") &&
            pageTwo.Cell(pageTwo.Rows[0], "LedgerId") == transactions.Cell(transactions.Rows[1], "LedgerId"));
        await VerifyOrders("Purchasing", "dbo.PurchaseOrder", mainOrder);
        await VerifyOrders("Sales", "dbo.SalesOrder", sale);

        var dashboard = await Dashboard();
        Check("dashboard returns only its independently granted warehouse IDs", dashboard.Keys.ToHashSet().SetEquals([first, second]));
        foreach (int id in new[] { first, second })
        {
            var counts = (await ReadSql("""
                SELECT (SELECT COUNT_BIG(*) FROM dbo.InventoryBalance WHERE WarehouseId = @warehouse),
                    (SELECT COUNT_BIG(*) FROM dbo.InventoryBalance WHERE WarehouseId = @warehouse AND InventoryValue IS NULL),
                    (SELECT SUM(InventoryValue) FROM dbo.InventoryBalance WHERE WarehouseId = @warehouse),
                    (SELECT COUNT_BIG(*) FROM dbo.InventoryLedger WHERE WarehouseId = @warehouse),
                    (SELECT COUNT_BIG(*) FROM dbo.PurchaseOrder WHERE WarehouseId = @warehouse AND State = 2),
                    (SELECT COUNT_BIG(*) FROM dbo.SalesOrder WHERE WarehouseId = @warehouse AND State = 2);
                """, id)).Single();
            var report = dashboard[id];
            var unvalued = (long)counts[1]!;
            Check($"dashboard SQL reconciliation for authorized warehouse {id}",
                Numeric(report, "StockItems") == (long)counts[0]! && Numeric(report, "UnvaluedItems") == unvalued &&
                Numeric(report, "InventoryValue") == (unvalued > 0 ? null : (decimal?)counts[2] ?? 0m) &&
                Numeric(report, "PostedMovements") == (long)counts[3]! && Numeric(report, "OpenPurchaseOrders") == (long)counts[4]! &&
                Numeric(report, "OpenSalesOrders") == (long)counts[5]!);
        }
        var historicDashboard = await Dashboard(new { FromDate = LegacyDate, ToDate = LegacyDate });
        Check("dashboard dates limit movement counts without turning current stock into historical stock",
            Numeric(historicDashboard[first], "PostedMovements") == 0 && Numeric(historicDashboard[second], "PostedMovements") == 1 &&
            Numeric(historicDashboard[first], "InventoryValue") == Numeric(dashboard[first], "InventoryValue"));

        var classifications = await Classifications();
        foreach (var kind in new[] { "VendorGroup", "VendorCategory", "CustomerGroup", "CustomerCategory" })
        {
            bool purchase = kind.StartsWith("Vendor", StringComparison.Ordinal);
            string name = "05B " + (purchase ? "Vendor" : "Customer") +
                (kind.EndsWith("Group", StringComparison.Ordinal) ? " group" : " category");
            var rows = classifications.Where(row => row.GetProperty("Kind").GetString() == kind).ToArray();
            var table = purchase ? "PurchaseOrder" : "SalesOrder";
            var expected = (await ReadSql($"""
                SELECT SUM(line.Quantity)
                FROM dbo.{table}Line AS line
                JOIN dbo.{table} AS orders ON orders.Id = line.{table}Id
                WHERE orders.State = 2 AND orders.WarehouseId IN (@warehouse, @id);
                """, first, second)).Single()[0];
            Check($"06A dashboard {kind} uses exact quantities from visible physical lines in each state and order UOM",
                rows.Length == (purchase ? 3 : 1) && rows.All(row => row.GetProperty("Name").GetString() == name) &&
                Quantity(2, "05B reporting each") == ((decimal)expected!).ToString("F6", CultureInfo.InvariantCulture) &&
                (!purchase || Quantity(1, "05B reporting each") == "1.000000" &&
                    Quantity(1, "06A reporting case") == "0.250001"));
            string? Quantity(int state, string unit) => rows.Single(row => row.GetProperty("State").GetInt32() == state &&
                row.GetProperty("Unit").GetString() == unit).GetProperty("Quantity").GetString();
        }
        Check("06A dashboard classifications contain no data for a hidden warehouse, an unknown warehouse or an order date with no orders",
            (await Classifications(new { WarehouseId = hidden })).Length == 0 &&
            (await Classifications(new { WarehouseId = int.MaxValue })).Length == 0 &&
            (await Classifications(new { FromDate = LegacyDate, ToDate = LegacyDate })).Length == 0);

        var workbook = await Export("Stock", first);
        Check("xlsx output contains only scoped rows and stores the exact high-precision quantity as text",
            workbook.Any(row => row.Contains(AllowedName) && row.Contains(ExactProduct) && row.Contains(stock.Cell(exactRow, "Available"))) &&
            workbook.All(row => !row.Contains(HiddenName) && !row.Contains(SecondaryName)));
        string englishTitle = stock.Columns.Single(column => column.Key == "Warehouse").Title;
        Check("English workbook uses the same visible warehouse caption as the report", workbook.Any(row => row.Contains(englishTitle)));
        actor.SetCulture("vi-VN");
        var vietnameseStock = await List("Stock", first);
        string vietnameseTitle = vietnameseStock.Columns.Single(column => column.Key == "Warehouse").Title;
        var vietnameseWorkbook = await Export("Stock", first);
        Check("Vietnamese XLSX localizes the caption and preserves invariant decimal text", vietnameseTitle != englishTitle &&
            vietnameseWorkbook.Any(row => row.Contains(vietnameseTitle)) && vietnameseWorkbook.Any(row => row.Contains(stock.Cell(exactRow, "Available"))));
        var fullWorkbook = await Export("Stock", null);
        Check("XLSX keeps a formula-looking product label as literal text", fullWorkbook.Any(row => row.Contains(LegacyProduct)));
        string baseCurrency = (string)(await ReadSql("SELECT BaseCurrency FROM dbo.CompanySettings WHERE Id = 1;", first)).Single()[0]!;
        var postingDates = (await ReadSql("""
            SELECT CONVERT(varchar(10), MIN(operation.BusinessDate), 23), CONVERT(varchar(10), MAX(operation.BusinessDate), 23)
            FROM dbo.InventoryOperation AS operation JOIN dbo.InventoryLedger AS movement ON movement.OperationId = operation.OperationId
            WHERE movement.WarehouseId = @warehouse OR movement.ProductId = @id;
            """, first, zeroValue)).Single();
        foreach (var (culture, valueCaption) in new[] { ("vi-VN", "Giá trị tồn kho"), ("en-US", "Inventory value") })
        {
            actor.SetCulture(culture);
            foreach (string inventoryReport in new[] { "Stock", "Movements", "Transactions" })
            {
                string? day = inventoryReport == "Stock" ? null : (string)postingDates[0]!;
                string? through = inventoryReport == "Stock" ? null : (string)postingDates[1]!;
                var exactData = await Export(inventoryReport, first, day, ExactProduct, through);
                int amountColumn = Array.IndexOf(exactData[0], $"{valueCaption} ({baseCurrency})");
                Check($"{culture} {inventoryReport} XLSX uses the SQL base currency in its localized value header",
                    amountColumn >= 0);
                var expected = inventoryReport switch { "Stock" => stock, "Movements" => movements, _ => transactions };
                var exactAmounts = expected.Rows.Where(row => expected.Cell(row, "Product") == ExactProduct)
                    .Select(row => expected.Cell(row, "Value")).Order().ToArray();
                Check($"{culture} {inventoryReport} XLSX preserves exact text values and scopes the applied filters",
                    exactData.Skip(1).All(row => row.Contains(AllowedName) && row.Contains(ExactProduct) &&
                        !row.Contains(HiddenName) && !row.Contains(SecondaryName)) &&
                    exactData.Skip(1).Select(row => row[amountColumn]).Order().SequenceEqual(exactAmounts));

                var zero = await Export(inventoryReport, second, day, ZeroValueProduct, through);
                var unknown = await Export(inventoryReport, second, inventoryReport == "Stock" ? null : LegacyDate, LegacyProduct);
                Check($"{culture} {inventoryReport} XLSX distinguishes exact zero text from an unknown value",
                    zero.Length == 2 && zero[1][amountColumn] == "0.000000" && unknown.Length == 2 &&
                    unknown[1].Contains(LegacyProduct) && unknown[1].ElementAtOrDefault(amountColumn) is null or "");

                var empty = await Export(inventoryReport, hidden, day, through: through);
                Check($"{culture} {inventoryReport} XLSX retains its currency when warehouse scope yields an empty workbook",
                    empty.Length == 1 && empty[0][amountColumn] == $"{valueCaption} ({baseCurrency})");
            }
        }
        // Model a historical currency change in the disposable fixture, with only read requests while the FK is relaxed.
        string differentCurrency = baseCurrency == "USD" ? "EUR" : "USD";
        await SetTestCurrency(differentCurrency, restore: false);
        try
        {
            foreach (string culture in new[] { "vi-VN", "en-US" })
            {
                actor.SetCulture(culture);
                await VerifyOrderExport("Purchasing", "dbo.PurchaseOrder", mainOrder, culture);
                await VerifyOrderExport("Sales", "dbo.SalesOrder", sale, culture);
            }
        }
        finally { await SetTestCurrency(baseCurrency, restore: true); }
        actor.SetCulture("vi-VN");
        var printedVi = await Print("Stock", first);
        Check("Vietnamese print shows the localized caption, own warehouse and formatted decimals", printedVi.Contains(vietnameseTitle) &&
            printedVi.Contains(AllowedName) && !printedVi.Contains(HiddenName) && printedVi.Contains("1234567890120,777778"));
        actor.SetCulture("en-US");
        var printedEn = await Print("Stock", first);
        Check("English print localizes the same scoped high-precision rows", printedEn.Contains(englishTitle) &&
            printedEn.Contains(AllowedName) && !printedEn.Contains(HiddenName) && printedEn.Contains("1234567890120.777778"));

        int recentProduct = await Product("06A recent order stock");
        await Create("MasterData/ProductUnitConversion", new { ProductId = recentProduct, UnitMeasureId = carton, FactorText = "2" });
        const string recentDate = "2026-12-09";
        const string tieDate = "2026-12-08";
        const string excludedDate = "2026-12-11";
        var receivedStock = await Buy(first, recentProduct, "2469135780300", "1", date: excludedDate);
        await Change(Purchase, "Close", receivedStock);
        await Buy(hidden, recentProduct, "50", "1");
        var browserOrders = new List<RecentOrderBrowser>();
        foreach (var (route, partnerId, partnerKey) in new[] { (Purchase, vendor, "VendorId"), (Sales, customer, "CustomerId") })
        {
            var latest = await Change(route, "Confirm", await NewRecentOrder(first, recentDate, 2, highPrecision: true));
            await Change(route, "Confirm", await NewRecentOrder(first, tieDate, 16));
            await Change(route, "Confirm", await NewRecentOrder(first, tieDate, 17));
            await Change(route, "Confirm", await NewRecentOrder(hidden, "2026-12-10", 2));
            await NewRecentOrder(first, excludedDate, 1);
            await Change(route, "Cancel", await NewRecentOrder(first, excludedDate, 1));
            if (route == Sales)
                await Change(route, "Close", await Change(route, "Confirm", await NewRecentOrder(first, excludedDate, 1)));
            browserOrders.Add(new(latest.Id, Require(await actor.Post(route + "/Retrieve", new { latest.Id }), "read recent browser order")
                .GetProperty("Entity").GetProperty("Number").GetString()!));

            async Task<Document> NewRecentOrder(int warehouseId, string date, int count, bool highPrecision = false) =>
                Identity(Require(await admin.Post(route + "/Create", new Dictionary<string, object>
                {
                    ["WarehouseId"] = warehouseId, [partnerKey] = partnerId, ["OrderDate"] = date,
                    ["Lines"] = Enumerable.Range(1, count).Reverse().Select(line => new
                    {
                        LineId = line.ToString(CultureInfo.InvariantCulture), ProductId = recentProduct,
                        UnitMeasureId = highPrecision && line == 1 ? carton : unit,
                        Quantity = highPrecision && line == 1 ? maxPrecisionQuantity : "0.123456", UnitPrice = "1.234567"
                    }).ToArray()
                }), "create recent confirmed-line feed fixture"));
        }
        await VerifyRecentFeeds(new[] { first, second });
        var scopedRecent = await ReadDashboard(new { WarehouseId = hidden });
        var unknownRecent = await ReadDashboard(new { WarehouseId = int.MaxValue });
        var datedRecent = await ReadDashboard(new { FromDate = recentDate, ToDate = recentDate });
        Check("06A-RECENT-LINES-01 each feed applies warehouse and date filters before the cap",
            RecentFields.All(field => Items(scopedRecent, field).Length == 0 && Items(unknownRecent, field).Length == 0 &&
                Items(datedRecent, field).Length == 2));
        await Permissions("Export");
        var recentWithoutView = await actor.Post(Path + "/Dashboard", new { });
        Check("06A-RECENT-LINES-01 the existing session loses both feeds without View",
            recentWithoutView.ErrorCode == "AccessDenied", recentWithoutView);
        await Permissions("View", "Export");

        Require(await admin.Post(Grant + "/Delete", new { EntityId = firstGrant }), "revoke a previously visible warehouse");
        Check("same browser session loses the revoked warehouse in Options, Stock and Dashboard", (await Options()).SetEquals([second]) &&
            (await List("Stock", first)).Rows.Length == 0 && (await Dashboard()).Keys.ToHashSet().SetEquals([second]));
        var reducedClassifications = await Classifications();
        Check("06A dashboard recomputes published partner totals within the remaining scope after same-session revocation",
            reducedClassifications.Length == 2 && reducedClassifications.All(row => row.GetProperty("Quantity").GetString() == "4.000000"));
        await VerifyRecentFeeds(new[] { second });
        var revokedPrint = await Print("Stock", first);
        Check("the same session cannot export or print the previously visible warehouse after scope revocation",
            (await Export("Stock", first)).All(row => !row.Contains(AllowedName) && !row.Contains(ExactProduct)) &&
            !revokedPrint.Contains(AllowedName) && !revokedPrint.Contains(ExactProduct));
        Require(await admin.Post(Grant + "/Delete", new { EntityId = secondGrant }), "revoke the final warehouse grant");
        Check("permission without warehouse scope returns no rows, lookup choices or aggregate", (await Options()).Count == 0 &&
            (await List("Stock")).Rows.Length == 0 && (await Dashboard()).Count == 0 && (await Classifications()).Length == 0);
        var noRecentGrants = await ReadDashboard();
        Check("06A-RECENT-LINES-01 both recent feeds remain empty with no warehouse grants",
            RecentFields.All(field => Items(noRecentGrants, field).Length == 0));
        await AddGrant(actorId, first);
        await AddGrant(actorId, second);

        return new(first, second, hidden, AllowedName, SecondaryName, HiddenName, ExactProduct, LegacyProduct, LegacyDate,
            browserOrders[0], browserOrders[1]);

        async Task<int> Create(string route, object entity) => Require(await admin.Post(route + "/Create", new { Entity = entity }),
            "create " + route).GetProperty("EntityId").GetInt32();
        Task<int> AddGrant(int userId, int? warehouseId) => Create(Grant, new { UserId = userId, WarehouseId = warehouseId, AllWarehouses = warehouseId is null });
        Task<int> Product(string name, bool physical = true) => Create("MasterData/Product", new { Name = name, BaseUnitMeasureId = unit, ProductGroupId = group,
            UnitPriceText = "0", Physical = physical });
        async Task<int> Partner(string kind)
        {
            int partnerGroup = await Create("MasterData/" + kind + "Group", new { Name = "05B " + kind + " group" });
            int category = await Create("MasterData/" + kind + "Category", new { Name = "05B " + kind + " category" });
            var entity = new Dictionary<string, object>
            {
                ["Name"] = "05B " + kind, ["Street"] = "05B Fixture Street", ["City"] = "Fixture City", ["State"] = "Fixture State",
                ["ZipCode"] = "01234", ["Country"] = "VN", ["PhoneNumber"] = "0123456789", ["EmailAddress"] = "05b-" + kind + "@example.test",
                [kind + "GroupId"] = partnerGroup, [kind + "CategoryId"] = category
            };
            return await Create("MasterData/" + kind, entity);
        }
        async Task Permissions(params string[] keys) => Require(await admin.Post("Administration/UserPermission/Update", new
        {
            UserId = actorId, Permissions = keys.Select(key => new { PermissionKey = "Warehouse:" + key, Granted = true }).ToArray()
        }), "replace report permissions in existing session");
        async Task<Document> Change(string route, string action, Document doc) => Identity(Require(await admin.Post(route + "/" + action, doc),
            action + " " + route));
        async Task Post(string route, Document doc) => Require(await admin.Post(route + "/Post", new { doc.Id, doc.Revision, OperationId = Guid.NewGuid() }),
            "post " + route);
        async Task<Document> Buy(int warehouseId, int productId, string quantity, string price, bool receive = true, string date = Date)
        {
            var draft = Identity(Require(await admin.Post(Purchase + "/Create", new
            {
                WarehouseId = warehouseId, VendorId = vendor, TaxId = tax, OrderDate = date,
                Lines = new[] { new { LineId = "1", ProductId = productId, UnitMeasureId = unit, Quantity = quantity, UnitPrice = price } }
            }), "create commercial purchase seed"));
            if (!receive)
                return draft;
            var order = await Change(Purchase, "Confirm", draft);
            var receipt = Identity(Require(await admin.Post(Receipt + "/Create", new
            {
                PurchaseOrderId = order.Id, DocumentDate = date,
                Lines = new[] { new { LineId = "1", PurchaseOrderLineId = "1", UnitMeasureId = unit, Quantity = quantity } }
            }), "create linked goods receipt"));
            await Post(Receipt, await Change(Receipt, "Confirm", receipt));
            return order;
        }
        async Task<Document> Sell(int warehouseId, int productId, string ordered, string delivered)
        {
            var draft = Identity(Require(await admin.Post(Sales + "/Create", new
            {
                WarehouseId = warehouseId, CustomerId = customer, TaxId = tax, OrderDate = Date,
                Lines = new[] { new { LineId = "1", ProductId = productId, UnitMeasureId = unit, Quantity = ordered, UnitPrice = "5.123456" } }
            }), "create commercial sales seed"));
            var order = await Change(Sales, "Confirm", draft);
            var delivery = Identity(Require(await admin.Post(Delivery + "/Create", new
            {
                SalesOrderId = order.Id, DocumentDate = Date,
                Lines = new[] { new { LineId = "1", SalesOrderLineId = "1", UnitMeasureId = unit, Quantity = delivered } }
            }), "create linked delivery"));
            await Post(Delivery, await Change(Delivery, "Confirm", delivery));
            return order;
        }
        async Task<string> TransferAndReverse(int sourceId, int destinationId, int productId)
        {
            var draft = Identity(Require(await admin.Post(Transfer + "/Create", new
            {
                SourceWarehouseId = sourceId, DestinationWarehouseId = destinationId, DocumentDate = Date,
                Lines = new[] { new { ProductId = productId, UnitMeasureId = unit, Quantity = "1.000001" } }
            }), "create cross-warehouse transfer for metadata redaction"));
            var confirmed = await Change(Transfer, "Confirm", draft);
            var dispatched = Identity(Require(await admin.Post(Transfer + "/Dispatch", new
            {
                confirmed.Id, confirmed.Revision, OperationId = Guid.NewGuid()
            }), "dispatch a cross-warehouse movement"));
            var received = Identity(Require(await admin.Post(Transfer + "/Receive", new
            {
                dispatched.Id, dispatched.Revision, OperationId = Guid.NewGuid(), ReceiptDate = Date
            }), "receive a cross-warehouse movement"));
            var reversed = Identity(Require(await admin.Post(Transfer + "/ReverseReceipt", new
            {
                received.Id, received.Revision, OperationId = Guid.NewGuid(), Reason
            }), "reverse cross-warehouse receipt"));
            Require(await admin.Post(Transfer + "/ReverseDispatch", new
            {
                reversed.Id, reversed.Revision, OperationId = Guid.NewGuid(), Reason
            }), "reverse cross-warehouse dispatch");
            return Require(await admin.Post(Transfer + "/Retrieve", new { draft.Id }), "retrieve original transfer number")
                .GetProperty("Entity").GetProperty("Number").GetString()!;
        }
        async Task<string> AdjustAndReverse(int firstWarehouse, int secondWarehouse, int productId)
        {
            var adjustment = Identity(Require(await admin.Post(Adjustment + "/Create", new
            {
                Kind = 1, DocumentDate = Date, Reason,
                Lines = new[] { firstWarehouse, secondWarehouse }.Select(id => new
                { WarehouseId = id, ProductId = productId, UnitMeasureId = unit, Quantity = "1.123456", BaseUnitCost = "4.25" }).ToArray()
            }), "create adjustment with a second warehouse leg"));
            adjustment = await Change(Adjustment, "Confirm", adjustment);
            var posted = Identity(Require(await admin.Post(Adjustment + "/Post", new
            {
                adjustment.Id, adjustment.Revision, OperationId = Guid.NewGuid()
            }), "post mixed-warehouse adjustment"));
            Require(await admin.Post(Adjustment + "/Reverse", new { posted.Id, posted.Revision, OperationId = Guid.NewGuid(), Reason }),
                "reverse mixed-warehouse adjustment");
            return Require(await admin.Post(Adjustment + "/Retrieve", new { adjustment.Id }), "retrieve original adjustment number")
                .GetProperty("Entity").GetProperty("Number").GetString()!;
        }
        async Task<HashSet<int>> Options() => Items(Require(await actor.Post(Path + "/Options", new { }), "read scoped warehouse options"),
            "Warehouses").Select(row => row.GetProperty("Id").GetInt32()).ToHashSet();
        async Task<Report> List(string report, int? warehouseId = null, string? from = null, string? to = null, string? text = null,
            int skip = 0, int take = 50) => Report.Parse(Require(await actor.Post(Path + "/List", new
            { Report = report, WarehouseId = warehouseId, FromDate = from, ToDate = to, ContainsText = text, Skip = skip, Take = take }),
            "load " + report + " report"));
        async Task<JsonElement> ReadDashboard(object? request = null) =>
            Require(await actor.Post(Path + "/Dashboard", request ?? new { }), "load scoped dashboard");
        async Task<Dictionary<int, JsonElement>> Dashboard(object? request = null) => Items(await ReadDashboard(request), "Warehouses")
            .ToDictionary(row => row.GetProperty("WarehouseId").GetInt32());
        async Task<JsonElement[]> Classifications(object? request = null) => Items(
            await ReadDashboard(request), "PartnerClassifications");
        async Task VerifyRecentFeeds(int[] authorizedWarehouses)
        {
            var output = await ReadDashboard();
            foreach (var (table, partner, field) in new[]
            {
                ("PurchaseOrder", "Vendor", RecentFields[0]), ("SalesOrder", "Customer", RecentFields[1])
            })
            {
                var source = await ReadSql($"""
                    SELECT orders.WarehouseId, orders.Id, line.LineId, orders.OrderDate, orders.State, orders.Number,
                        warehouse.Name, party.Name, product.Name, unit.Name, line.Quantity, line.UnitPrice, orders.ConfirmedCurrency
                    FROM dbo.{table}Line AS line
                    JOIN dbo.{table} AS orders ON orders.Id = line.{table}Id
                    JOIN dbo.{partner} AS party ON party.Id = orders.{partner}Id
                    JOIN dbo.Warehouse AS warehouse ON warehouse.Id = orders.WarehouseId
                    JOIN dbo.Product AS product ON product.Id = line.ProductId
                    JOIN dbo.UnitMeasure AS unit ON unit.Id = line.UnitMeasureId;
                    """, first);
                var eligible = source.Where(row => authorizedWarehouses.Contains((int)row[0]!) && (byte)row[4]! == 2).ToArray();
                if (authorizedWarehouses.Length == 2)
                {
                    Check($"06A-RECENT-LINES-01 {field} SQL fixture exceeds 30, ties across orders, uses mixed UOM and includes newer hidden or nonconfirmed rows",
                        eligible.Length > 30 &&
                        eligible.Count(row => (DateTime)row[3]! == DateTime.Parse(tieDate, CultureInfo.InvariantCulture)) == 33 &&
                        eligible.Any(row => (decimal)row[10]! == decimal.Parse(maxPrecisionQuantity, CultureInfo.InvariantCulture) &&
                            (string)row[9]! == "06A reporting case") &&
                        source.Any(row => (int)row[0]! == hidden && (byte)row[4]! == 2 &&
                            (DateTime)row[3]! > DateTime.Parse(recentDate, CultureInfo.InvariantCulture)) &&
                        source.Where(row => (int)row[0]! == first && (DateTime)row[3]! == DateTime.Parse(excludedDate, CultureInfo.InvariantCulture))
                            .Select(row => (byte)row[4]!).ToHashSet().IsSupersetOf(new byte[] { 1, 3, 4 }));
                }
                var expected = eligible.OrderByDescending(row => (DateTime)row[3]!).ThenByDescending(row => (long)row[1]!)
                    .ThenBy(row => (long)row[2]!).Take(30).Select(row => new[]
                    {
                        ((int)row[0]!).ToString(CultureInfo.InvariantCulture), ((long)row[1]!).ToString(CultureInfo.InvariantCulture),
                        ((long)row[2]!).ToString(CultureInfo.InvariantCulture), ((DateTime)row[3]!).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                        (string)row[5]!, (string)row[6]!, (string)row[7]!, (string)row[8]!, (string)row[9]!,
                        ((decimal)row[10]!).ToString("F6", CultureInfo.InvariantCulture),
                        ((decimal)row[11]!).ToString("F6", CultureInfo.InvariantCulture), (string)row[12]!
                    }).ToArray();
                var actual = Items(output, field).Select(row => new[]
                    {
                        row.GetProperty("WarehouseId").GetInt32().ToString(CultureInfo.InvariantCulture),
                        row.GetProperty("OrderId").GetString()!, row.GetProperty("LineId").GetString()!,
                        row.GetProperty("OrderDate").GetString()!, row.GetProperty("OrderNumber").GetString()!,
                        row.GetProperty("WarehouseName").GetString()!, row.GetProperty("Partner").GetString()!,
                        row.GetProperty("Product").GetString()!, row.GetProperty("Unit").GetString()!,
                        row.GetProperty("Quantity").GetString()!, row.GetProperty("UnitPrice").GetString()!,
                        row.GetProperty("Currency").GetString()!
                    }).ToArray();
                Check($"06A-RECENT-LINES-01 {field} agrees with raw SQL sequencing and every stored field across {authorizedWarehouses.Length} visible warehouse(s)",
                    actual.Length == expected.Length && actual.Zip(expected).All(pair => pair.First.SequenceEqual(pair.Second)));
            }
        }
        async Task<List<object?[]>> ReadSql(string query, int warehouseId, long? documentId = null)
        {
            using var command = new SqlCommand(query, sql);
            command.Parameters.AddWithValue("@warehouse", warehouseId);
            if (documentId is long id)
                command.Parameters.AddWithValue("@id", id);
            var rows = new List<object?[]>();
            await using var reader = await command.ExecuteReaderAsync(token);
            while (await reader.ReadAsync(token))
                rows.Add(Enumerable.Range(0, reader.FieldCount).Select(index => reader.IsDBNull(index) ? null : reader.GetValue(index)).ToArray());
            return rows;
        }
        async Task VerifyOrders(string report, string table, Document order)
        {
            var facts = (await ReadSql($"""
                SELECT Number, Subtotal, TaxAmount, Total, ConfirmedCurrency, OrderDate FROM {table} WHERE Id = @id AND WarehouseId = @warehouse;
                """, first, long.Parse(order.Id, CultureInfo.InvariantCulture))).Single();
            var orders = await List(report, first, Date, Date, (string)facts[0]!);
            Check(report + " report returns the independent order number, date and immutable exact subtotal, tax and total",
                orders.Rows is [var row] && orders.Cell(row, "Number") == (string)facts[0]! &&
                orders.Decimal(row, "Subtotal") == (decimal)facts[1]! && orders.Decimal(row, "Tax") == (decimal)facts[2]! &&
                orders.Decimal(row, "Total") == (decimal)facts[3]! && orders.Cell(row, "Currency") == (string)facts[4]! &&
                orders.Cell(row, "DocumentDate") == ((DateTime)facts[5]!).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        }
        async Task SetTestCurrency(string currency, bool restore)
        {
            using var command = new SqlCommand(restore ? """
                SET XACT_ABORT ON;
                BEGIN TRANSACTION;
                UPDATE dbo.CompanySettings SET BaseCurrency = @currency WHERE Id = 1;
                ALTER TABLE dbo.InventoryOperation WITH CHECK CHECK CONSTRAINT FK_InventoryOperation_CompanySettings;
                COMMIT TRANSACTION;
                """ : """
                SET XACT_ABORT ON;
                BEGIN TRANSACTION;
                ALTER TABLE dbo.InventoryOperation NOCHECK CONSTRAINT FK_InventoryOperation_CompanySettings;
                UPDATE dbo.CompanySettings SET BaseCurrency = @currency WHERE Id = 1;
                COMMIT TRANSACTION;
                """, sql);
            command.Parameters.AddWithValue("@currency", currency);
            await command.ExecuteNonQueryAsync(restore ? CancellationToken.None : token);
        }
        async Task VerifyOrderExport(string report, string table, Document order, string culture)
        {
            var facts = (await ReadSql($"""
                SELECT Number, Subtotal, TaxAmount, Total, ConfirmedCurrency FROM {table} WHERE Id = @id;
                """, first, long.Parse(order.Id, CultureInfo.InvariantCulture))).Single();
            var cells = await Export(report, first, Date, (string)facts[0]!);
            Check($"{culture} {report} XLSX preserves the recorded order currency and exact amounts as text",
                cells.Length == 2 && cells[1][0] == (string)facts[0]! && cells[1][1] == AllowedName &&
                cells[1][8] == (string)facts[4]! && cells[1][8] != differentCurrency &&
                cells[1][5..8].SequenceEqual(facts[1..4].Cast<decimal>().Select(value => value.ToString("F6", CultureInfo.InvariantCulture))));
        }
        async Task<string[][]> Export(string report, int? warehouseId, string? day = null, string? text = null, string? through = null)
        {
            using var response = await actor.PostResponse(Path + "/Export", new
            { Report = report, WarehouseId = warehouseId, FromDate = day, ToDate = through ?? day, ContainsText = text });
            Check("scoped XLSX responds with download MIME type", response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType ==
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
            using var workbookStream = new MemoryStream(await response.Content.ReadAsByteArrayAsync(token));
            using var archive = new ZipArchive(workbookStream);
            XNamespace openXml = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            var sharedTable = archive.GetEntry("xl/sharedStrings.xml");
            string[] shared = [];
            if (sharedTable is not null)
            {
                using var stream = sharedTable.Open();
                shared = XDocument.Load(stream).Descendants(openXml + "si").Select(element => element.Value).ToArray();
            }
            using var worksheet = archive.GetEntry("xl/worksheets/sheet1.xml")!.Open();
            var sheet = XDocument.Load(worksheet);
            Check("XLSX worksheet stores no external formula or spreadsheet formulas from report data", !sheet.Descendants(openXml + "f").Any() &&
                !archive.Entries.Any(entry => entry.FullName.StartsWith("xl/externalLinks/", StringComparison.Ordinal)));
            var rows = sheet.Descendants(openXml + "row").ToArray();
            int width = rows[0].Elements(openXml + "c").Count();
            return rows.Select(row =>
            {
                var values = new string[width];
                Array.Fill(values, "");
                foreach (var cell in row.Elements(openXml + "c"))
                {
                    int column = 0;
                    foreach (char letter in cell.Attribute("r")!.Value.TakeWhile(char.IsAsciiLetterUpper))
                        column = column * 26 + letter - 'A' + 1;
                    string? value = cell.Element(openXml + "v")?.Value;
                    values[column - 1] = (string?)cell.Attribute("t") switch
                    {
                        "s" when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int index) => shared[index],
                        "inlineStr" => cell.Element(openXml + "is")?.Value ?? "",
                        _ => value is null ? "" : "<numeric>" + value
                    };
                }
                return values;
            }).ToArray();
        }
        async Task<string> Print(string report, int warehouseId)
        {
            using var response = await actor.Get(PrintUrl(report, warehouseId));
            Check("printable report returns HTML under both required permissions", response.IsSuccessStatusCode &&
                response.Content.Headers.ContentType?.MediaType == "text/html");
            return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync(token));
        }
    }

    private static string PrintUrl(string report, int warehouseId) => $"/Reports/Warehouse/Print?Report={report}&WarehouseId={warehouseId}";

    private static JsonElement[] Items(JsonElement payload, string field) => payload.GetProperty(field).EnumerateArray().ToArray();

    private static decimal? Numeric(JsonElement payload, string field)
    {
        if (field == "InventoryValue" && !payload.TryGetProperty(field, out _))
            return null;
        var value = payload.GetProperty(field);
        return value.ValueKind switch
        {
            JsonValueKind.Null => null,
            JsonValueKind.Number => value.GetDecimal(),
            _ => decimal.Parse(value.GetString()!, NumberStyles.Number, CultureInfo.InvariantCulture)
        };
    }

    private static Document Identity(JsonElement response) => new(response.GetProperty("Id").GetString()!,
        response.GetProperty("Revision").GetString()!);

    private static JsonElement Require(Reply reply, string action)
    {
        Check(action, reply.Success, reply);
        return reply.Value;
    }

    private static void Check(string label, bool passed, Reply? reply = null)
    {
        if (!passed)
            throw new FixtureFailure($"FAIL 05B-REPORT-01 {label}{(reply is null ? "" : $" (HTTP {(int)reply.Status}, code {reply.SafeErrorCode})")}");
        Console.WriteLine("PASS 05B-REPORT-01 " + label);
    }

    internal sealed record BrowserFixture(int First, int Second, int Hidden, string FirstName, string SecondName, string HiddenName,
        string ExactProduct, string LegacyProduct, string LegacyDate, RecentOrderBrowser RecentPurchase, RecentOrderBrowser RecentSale);
    internal sealed record RecentOrderBrowser(string Id, string Number);
    private sealed record Document(string Id, string Revision);
    private sealed record Column(string Key, string Title);

    private sealed record Report(Column[] Columns, string?[][] Rows, bool HasMore)
    {
        public static Report Parse(JsonElement payload) => new(Items(payload, "Columns").Select(column => new Column(
            column.GetProperty("Key").GetString()!, column.GetProperty("Title").GetString()!)).ToArray(),
            Items(payload, "Rows").Select(row => Items(row, "Values").Select(value => value.GetString()).ToArray()).ToArray(),
            payload.GetProperty("HasMore").GetBoolean());

        public string? Cell(string?[] row, string key)
        {
            int index = Array.FindIndex(Columns, column => column.Key == key);
            if (index < 0)
                throw new FixtureFailure($"FAIL 05B-REPORT-01 missing report column {key}");
            return row[index];
        }

        public decimal? Decimal(string?[] row, string key) => Cell(row, key) is string value ? decimal.Parse(value, NumberStyles.Number,
            CultureInfo.InvariantCulture) : null;
    }
}
