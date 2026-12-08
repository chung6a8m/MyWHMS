using System.Collections;
using System.Globalization;
using System.IO.Compression;
using System.Security.Claims;
using System.Xml.Linq;
using Microsoft.Data.SqlClient;
using MyWHMS.Common;
using MyWHMS.Reports;
using MyWHMS.Transfers;
using MyWHMS.WarehouseSecurity;
using Serenity;
using Serenity.Abstractions;
using Serenity.Data;
using Serenity.Services;

internal static class DocumentExcelMatrix
{
    private const string Export = "Reports/WarehouseDocumentExport/";
    private const string Grant = "WarehouseSecurity/UserWarehouseGrant";
    private const string Warehouse = "04A HTTP source";

    internal static async Task Run(Session admin, Session viewer, int adminId, string database, Uri address, CancellationToken token)
    {
        await using var sql = new SqlConnection(database);
        await sql.OpenAsync(token);
        admin.SetCulture("en-US");
        await EnsureSalesReturn();

        // References come directly from SQL. Downloaded records are never used to choose an oracle row.
        foreach (var fixture in Cases())
        {
            var saved = await Query(fixture.Headers);
            Check(saved.Count > 0, $"{fixture.Name} SQL has a persisted document");
            var chosen = saved[0];
            var number = chosen["Number"]!;
            var expected = saved.Where(row => row["Number"] == number).ToArray();
            var list = await Download(admin, fixture.ListKind + "/ListExcel", new
            {
                ContainsText = number, EqualityFilter = new { Number = number }, Skip = 37, Take = 1
            });
            Check(list.Rows.Count == expected.Length, $"{fixture.Name} filtered export returns all matching SQL rows despite UI paging");
            foreach (var row in expected)
                Check(list.Rows.Any(actual => Matches(actual, row)), $"{fixture.Name} list header {row["Revision"]} matches independent SQL");

            string id = chosen["Document ID"]!;
            string? revision = fixture.DetailKind == "TransferReceipt" ? chosen["Revision"] : null;
            var actualLines = await Download(admin, fixture.DetailKind + "/DetailExcel", new { Id = id, Revision = revision });
            var expectedLines = await Query(fixture.Lines, ("@id", long.Parse(id, CultureInfo.InvariantCulture)),
                ("@revision", revision is null ? (object)DBNull.Value : long.Parse(revision, CultureInfo.InvariantCulture)));
            Check(expectedLines.Count > 0 && actualLines.Rows.Count == expectedLines.Count,
                $"{fixture.Name} detail contains every persisted line");
            for (var index = 0; index < expectedLines.Count; index++)
            {
                Check(Matches(actualLines.Rows[index], expectedLines[index]) &&
                    actualLines.Rows[index]["Document ID"] == id &&
                    actualLines.Rows[index]["Currency"] == chosen["Currency"] &&
                    actualLines.Rows[index]["Revision"] == chosen["Revision"],
                    $"{fixture.Name} saved line {index + 1} reconciles quantity, UOM, source and recorded value with independent SQL");
            }
        }

        await VerifyPrecision();
        await VerifyPermissions();
        await VerifyTransferRevisionRace();

        async Task<List<Dictionary<string, string?>>> Query(string statement, params (string Name, object Value)[] parameters)
        {
            await using var command = new SqlCommand(statement, sql);
            foreach (var parameter in parameters)
                command.Parameters.AddWithValue(parameter.Name, parameter.Value);
            await using var rows = await command.ExecuteReaderAsync(token);
            var results = new List<Dictionary<string, string?>>();
            while (await rows.ReadAsync(token))
            {
                var row = new Dictionary<string, string?>(StringComparer.Ordinal);
                for (var index = 0; index < rows.FieldCount; index++)
                    row.Add(rows.GetName(index), rows.IsDBNull(index) ? null : Convert.ToString(rows.GetValue(index), CultureInfo.InvariantCulture));
                results.Add(row);
            }
            return results;
        }

        async Task EnsureSalesReturn()
        {
            // The browser suite posts sales returns itself. Give HTTP-only qualification an equivalent saved document.
            if ((await Query("""
                SELECT TOP (1) [Id] FROM dbo.InventoryDocument WHERE DocumentType = 'SalesReturn' AND State IN (3, 5);
                """)).Count > 0)
                return;

            var source = (await Query("""
                SELECT TOP (1) delivery.DocumentId, line.LineId, line.SnapshotBaseUnitMeasureId AS UnitId
                FROM dbo.SalesDelivery AS delivery
                JOIN dbo.SalesOrder AS orders ON orders.Id = delivery.SalesOrderId
                JOIN dbo.Warehouse AS warehouse ON warehouse.Id = orders.WarehouseId
                JOIN dbo.InventoryDocument AS document ON document.Id = delivery.DocumentId AND document.State = 3
                JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = document.Id AND line.SnapshotBaseQuantity >= 0.5
                WHERE warehouse.Name = N'05A visible warehouse'
                ORDER BY delivery.DocumentId, line.LineId;
                """)).Single();
            const string service = "Returns/CommercialReturn/";
            var draft = await admin.Post(service + "Create", new
            {
                Kind = "SalesReturn", SourceId = source["DocumentId"], DocumentDate = "2026-12-07",
                Lines = new[] { new { SourceLineId = source["LineId"],
                    UnitMeasureId = int.Parse(source["UnitId"]!, CultureInfo.InvariantCulture), Quantity = "0.5" } }
            });
            Check(draft.Success, $"create sales return for HTTP-only workbook qualification ({draft.ErrorCode})");
            var id = draft.Value.GetProperty("Id").GetString();
            var confirmed = await admin.Post(service + "Confirm", new { Id = id, Revision = draft.Value.GetProperty("Revision").GetString() });
            Check(confirmed.Success, $"confirm sales return workbook fixture ({confirmed.ErrorCode})");
            var posted = await admin.Post(service + "Post", new
            {
                Id = id, Revision = confirmed.Value.GetProperty("Revision").GetString(), OperationId = Guid.NewGuid()
            });
            Check(posted.Success, $"post sales return workbook fixture ({posted.ErrorCode})");
        }

        async Task VerifyPrecision()
        {
            const string formulaText = "=1+1";
            const string exactPrice = "9999999999999.123456";
            var master = (await Query("""
                SELECT (SELECT Id FROM dbo.Warehouse WHERE Name = N'Purchasing assigned warehouse') AS WarehouseId,
                    (SELECT Id FROM dbo.UnitMeasure WHERE Name = N'Purchasing security each') AS UnitId,
                    (SELECT Id FROM dbo.ProductGroup WHERE Name = N'Purchasing security products') AS GroupId,
                    (SELECT Id FROM dbo.Vendor WHERE Name = N'Purchasing security vendor') AS VendorId;
                """)).Single();
            int Key(string name) => int.Parse(master[name]!, CultureInfo.InvariantCulture);
            var product = await admin.Post("MasterData/Product/Create", new { Entity = new
            {
                Name = formulaText, BaseUnitMeasureId = Key("UnitId"), ProductGroupId = Key("GroupId"), Physical = true
            } });
            Check(product.Success, "create formula-like product name in disposable fixture");
            var order = await admin.Post("Purchasing/PurchaseOrder/Create", new
            {
                WarehouseId = Key("WarehouseId"), VendorId = Key("VendorId"), OrderDate = "2026-12-07",
                Lines = new[] { new { LineId = "17", ProductId = product.Value.GetProperty("EntityId").GetInt32(),
                    UnitMeasureId = Key("UnitId"), Quantity = "1.000001", UnitPrice = exactPrice } }
            });
            Check(order.Success, "create high-precision saved draft through service");
            var id = order.Value.GetProperty("Id").GetString()!;
            var expected = (await Query("""
                SELECT Product.Name AS Product, line.Quantity, line.UnitPrice AS [Unit price before tax]
                FROM dbo.PurchaseOrderLine AS line JOIN dbo.Product AS Product ON Product.Id = line.ProductId
                WHERE line.PurchaseOrderId = @id AND line.LineId = 17;
                """, ("@id", long.Parse(id, CultureInfo.InvariantCulture)))).Single();
            var book = await Download(admin, "PurchaseOrder/DetailExcel", new { Id = id });
            Check(expected["Unit price before tax"] == exactPrice && Matches(book.Rows.Single(), expected) &&
                book.Rows.Single()["Currency"] is null, "draft XLSX preserves 19-digit price, exact quantity and literal formula-looking cell");
            admin.SetCulture("vi-VN");
            var translated = await Download(admin, "PurchaseOrder/DetailExcel", new { Id = id });
            Check(translated.Rows.Single()["Đơn giá chưa thuế"] == exactPrice && translated.Rows.Single()["Sản phẩm"] == formulaText,
                "Vietnamese workbook localizes captions and retains invariant exact plain text");
            admin.SetCulture("en-US");
        }

        async Task VerifyPermissions()
        {
            var seed = (await Query("""
                SELECT TOP (1) transfer.Id, transfer.Number, transfer.DestinationWarehouseId, receive.ResultingRevision,
                    (SELECT UserId FROM dbo.Users WHERE Username = 'masterdataviewer') AS ActorId
                FROM dbo.WarehouseTransfer AS transfer
                JOIN dbo.Warehouse AS source ON source.Id = transfer.SourceWarehouseId
                JOIN dbo.WarehouseTransferCommand AS receive ON receive.TransferId = transfer.Id AND receive.Action = 4
                WHERE source.Name = @warehouse ORDER BY receive.ResultingRevision;
                """, ("@warehouse", Warehouse))).Single();
            var detailRequest = new { Id = seed["Id"], Revision = seed["ResultingRevision"] };
            var listRequest = new { ContainsText = seed["Number"], EqualityFilter = new { Number = seed["Number"] } };
            var viewerId = int.Parse(seed["ActorId"]!, CultureInfo.InvariantCulture);
            var otherWarehouse = int.Parse(seed["DestinationWarehouseId"]!, CultureInfo.InvariantCulture);
            using var anonymous = new Session(address, token);
            using var login = await anonymous.Get("/Account/Login");
            Check(login.IsSuccessStatusCode && (await anonymous.Post(Export + "WarehouseTransfer/ListExcel", listRequest)).ErrorCode == "NotLoggedIn" &&
                (await anonymous.Post(Export + "TransferReceipt/DetailExcel", detailRequest)).ErrorCode == "NotLoggedIn",
                "anonymous list and saved receipt Excel are denied");
            await Allow("View");
            Check((await viewer.Post(Export + "WarehouseTransfer/ListExcel", listRequest)).ErrorCode == "AccessDenied", "View-only list Excel denied");
            await Allow("Export");
            Check((await viewer.Post(Export + "TransferReceipt/DetailExcel", detailRequest)).ErrorCode == "AccessDenied", "Export-only detail Excel denied");
            await Allow("View", "Export");
            viewer.SetCulture("en-US");
            await AssertUnavailable();
            var grant = await admin.Post(Grant + "/Create", new { Entity = new
            {
                UserId = viewerId, WarehouseId = otherWarehouse, AllWarehouses = false
            } });
            Check(grant.Success, "grant the transfer destination in the same session");
            Check((await Download(viewer, "WarehouseTransfer/ListExcel", listRequest)).Rows.Count >= 2 &&
                (await Download(viewer, "TransferReceipt/DetailExcel", detailRequest)).Rows.Count > 0,
                "both warehouse grants permit the dispatch and historical receipt workbooks");
            Check((await admin.Post(Grant + "/Delete", new { EntityId = grant.Value.GetProperty("EntityId").GetInt32() })).Success,
                "revoke transfer destination grant");
            await AssertUnavailable();

            async Task Allow(params string[] allowed) => Check((await admin.Post("Administration/UserPermission/Update", new
            {
                UserID = viewerId, Permissions = allowed.Select(action => new { PermissionKey = "Warehouse:" + action, Granted = true }).ToArray()
            })).Success, "set explicit fixture Excel permissions");

            async Task AssertUnavailable()
            {
                Check((await Download(viewer, "WarehouseTransfer/ListExcel", listRequest)).Rows.Count == 0,
                    "single-side transfer scope excludes dispatch and every receipt row");
                var denied = await viewer.Post(Export + "TransferReceipt/DetailExcel", detailRequest);
                var missing = await viewer.Post(Export + "TransferReceipt/DetailExcel",
                    new { Id = long.MaxValue.ToString(CultureInfo.InvariantCulture), detailRequest.Revision });
                Check(denied.ErrorCode == "DocumentUnavailable" && denied.ErrorCode == missing.ErrorCode,
                    "historical receipt XLSX has the same result for missing ID and same-session scope denial");
            }
        }

        async Task<Workbook> Download(Session session, string action, object request)
        {
            using var response = await session.PostResponse(Export + action, request);
            Check(response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType ==
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" &&
                response.Content.Headers.ContentDisposition?.DispositionType == "attachment" &&
                response.Headers.CacheControl?.NoStore == true,
                $"{action} serves an uncached workbook (HTTP {(int)response.StatusCode})");
            using var data = new MemoryStream(await response.Content.ReadAsByteArrayAsync(token));
            return Workbook.Read(data);
        }

        async Task VerifyTransferRevisionRace()
        {
            const string transfer = "Transfers/WarehouseTransfer/";
            const string date = "2026-12-07";
            var seed = (await Query("""
                SELECT source.Id AS SourceId, destination.Id AS DestinationId, product.Id AS ProductId,
                    product.BaseUnitMeasureId AS UnitId
                FROM dbo.Warehouse AS source CROSS JOIN dbo.Warehouse AS destination CROSS JOIN dbo.Product AS product
                WHERE source.Name = N'04A HTTP source' AND destination.Name = N'04A HTTP destination'
                    AND product.Name = N'04A HTTP product';
                """)).Single();
            int Key(string name) => int.Parse(seed[name]!, CultureInfo.InvariantCulture);
            var draft = await admin.Post(transfer + "Create", new
            {
                SourceWarehouseId = Key("SourceId"), DestinationWarehouseId = Key("DestinationId"), DocumentDate = date,
                Lines = new[] { new { ProductId = Key("ProductId"), UnitMeasureId = Key("UnitId"), Quantity = "0.5" } }
            });
            Check(draft.Success, "F25-03 create transfer for both export interleavings");
            string id = draft.Value.GetProperty("Id").GetString()!;
            var confirmed = await Change("Confirm", draft.Value.GetProperty("Revision").GetString()!);
            var dispatched = await Change("Dispatch", confirmed);
            string number = (await Query("SELECT Number FROM dbo.WarehouseTransfer WHERE Id = @id;",
                ("@id", long.Parse(id, CultureInfo.InvariantCulture)))).Single()["Number"]!;

            string received = await Race("Receive", dispatched, TransferState.Dispatched, "Received", "Posted");
            await Race("ReverseReceipt", received, TransferState.Received, "In transit", "Reversed");

            async Task<string> Change(string action, string revision)
            {
                var reply = await admin.Post(transfer + action, action switch
                {
                    "Confirm" => (object)new { Id = id, Revision = revision },
                    "Receive" => new { Id = id, Revision = revision, OperationId = Guid.NewGuid(), ReceiptDate = date },
                    "ReverseReceipt" => new { Id = id, Revision = revision, OperationId = Guid.NewGuid(), Reason = "F25-03 workbook race" },
                    _ => new { Id = id, Revision = revision, OperationId = Guid.NewGuid() }
                });
                Check(reply.Success, $"F25-03 {action} commits through the native workflow ({reply.ErrorCode})");
                return reply.Value.GetProperty("Revision").GetString()!;
            }

            async Task<string> Race(string action, string before, TransferState priorState, string dispatchState, string receiptState)
            {
                string? committed = null;
                var behavior = new AfterTransferSelection(async row =>
                {
                    Check(row.Id == id && row.Revision == before && row.State == (int)priorState,
                        $"F25-03 scoped SQL list observed {priorState} revision {before} before {action}");
                    committed = await Change(action, before);
                });
                using (var connection = new WrappedConnection(new SqlConnection(database), SqlServer2012Dialect.Instance))
                using (var work = BusinessUnitOfWork.Begin(connection))
                {
                    try
                    {
                        var document = await new WarehouseDocumentWorkbook(new TransferExportContext(adminId, behavior), work)
                            .List("WarehouseTransfer", new ListRequest { EqualityFilter = new() { ["Number"] = number } }, token);
                        var facts = string.Join(", ", document.Rows.Select(row => $"{row[2]} {row[4]} r{row[6]}"));
                        throw new FixtureFailure($"FAIL F25-03 {action} exported {facts} after revision {committed} committed; expected a retryable conflict");
                    }
                    catch (ValidationError error) when (error.ErrorCode == "InventoryDocumentRevisionConflict")
                    {
                        Check(committed is not null, $"F25-03 workbook requests retry after {action} commits between its SQL reads");
                    }
                }

                var retry = await Download(admin, "WarehouseTransfer/ListExcel", new { EqualityFilter = new { Number = number } });
                Check(retry.Rows.Count == 2 && retry.Rows.All(row => row["Document ID"] == id && row["Number"] == number) &&
                    retry.Rows[0]["Status"] == dispatchState && retry.Rows[0]["Revision"] == committed &&
                    retry.Rows[1]["Status"] == receiptState && retry.Rows[1]["Revision"] == (action == "Receive" ? committed : before),
                    $"F25-03 HTTP retry returns coherent {dispatchState} and {receiptState} rows with the committed revisions");
                return committed!;
            }
        }
    }

    private sealed class TransferExportContext(int adminId, AfterTransferSelection behavior) : IRequestContext, IPermissionService, IBehaviorProvider
    {
        public ClaimsPrincipal User { get; } = new(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, adminId.ToString(CultureInfo.InvariantCulture))], "LocalFixture"));
        public IPermissionService Permissions => this;
        public IBehaviorProvider Behaviors => this;
        public ITextLocalizer Localizer => NullTextLocalizer.Instance;
        public ITwoLevelCache Cache => throw new NotSupportedException();
        public bool HasPermission(string permission) => permission is WarehousePermissionKeys.View or WarehousePermissionKeys.Export;
        public IEnumerable Resolve(Type handlerType, Type rowType, Type behaviorType) => new[] { behavior };
    }

    private sealed class AfterTransferSelection(Func<WarehouseTransferRow, Task> callback) : BaseListBehaviorAsync
    {
        public override Task OnAfterExecuteQueryAsync(IListRequestHandler handler, CancellationToken cancellationToken = default) =>
            callback(((ListResponse<WarehouseTransferRow>)handler.Response).Entities.Single());
    }

    private static bool Matches(Dictionary<string, string?> actual, Dictionary<string, string?> expected) =>
        expected.All(cell => actual.TryGetValue(cell.Key, out var actualValue) && actualValue == cell.Value);

    private static IEnumerable<Case> Cases()
    {
        yield return new("purchase order", "PurchaseOrder", "PurchaseOrder", OrderHeaders("PurchaseOrder", "Purchase Order"),
            OrderLines("PurchaseOrder"));
        yield return new("goods receipt", "PurchaseReceipt", "PurchaseReceipt", CommercialHeaders("PurchaseReceipt", "PurchaseOrder", "Goods Receipt"), """
            SELECT receipt.PurchaseOrderId AS [Source ID], receipt.PurchaseOrderLineId AS [Order line], receipt.LineId AS [Line ID],
                p.Name AS Product, unit.Name AS Unit, line.Quantity, line.SnapshotBaseQuantity AS [Base quantity],
                amount.Amount AS [Posted acquisition amount]
            FROM dbo.PurchaseReceiptLine AS receipt
            JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = receipt.DocumentId AND line.LineId = receipt.LineId
            JOIN dbo.Product AS p ON p.Id = line.ProductId JOIN dbo.UnitMeasure AS unit ON unit.Id = line.UnitMeasureId
            LEFT JOIN dbo.InventoryDocumentReceiptAmount AS amount ON amount.DocumentId = line.DocumentId AND amount.LineId = line.LineId
            WHERE receipt.DocumentId = @id ORDER BY receipt.LineId;
            """);
        yield return new("sales order", "SalesOrder", "SalesOrder", OrderHeaders("SalesOrder", "Sales Order"), OrderLines("SalesOrder"));
        yield return new("sales delivery", "SalesDelivery", "SalesDelivery", CommercialHeaders("SalesDelivery", "SalesOrder", "Delivery"), """
            SELECT delivery.SalesOrderId AS [Source ID], line.ReservationLineId AS [Order line], line.LineId AS [Line ID],
                p.Name AS Product, unit.Name AS Unit, line.Quantity, line.SnapshotBaseQuantity AS [Base quantity],
                ledger.ValueDelta AS [Posted stock value change]
            FROM dbo.SalesDelivery AS delivery JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = delivery.DocumentId
            JOIN dbo.Product AS p ON p.Id = line.ProductId JOIN dbo.UnitMeasure AS unit ON unit.Id = line.UnitMeasureId
            JOIN dbo.InventoryDocument AS d ON d.Id = line.DocumentId
            LEFT JOIN dbo.InventoryLedger AS ledger ON ledger.OperationId = d.PostedOperationId AND ledger.LineId = line.LineId
            WHERE delivery.DocumentId = @id ORDER BY line.LineId;
            """);
        foreach (var (kind, source, label) in new[]
        {
            ("PurchaseReturn", "PurchaseReceipt", "Purchase return"), ("SalesReturn", "SalesDelivery", "Sales return")
        })
        {
            yield return new(label, "CommercialReturn", "CommercialReturn", $"""
                SELECT metadata.DocumentId AS [Document ID], metadata.Number, '{label}' AS [Document type],
                    warehouse.Name AS Warehouse, d.Revision, d.ConfirmedCurrency AS Currency, CONVERT(char(10), d.DocumentDate, 23) AS [Document date],
                    d.DependsOnDocumentId AS [Source ID], original.Number AS [Source document],
                    {StockStatus("d.State")} AS Status
                FROM dbo.CommercialReturn AS metadata JOIN dbo.InventoryDocument AS d ON d.Id = metadata.DocumentId
                JOIN dbo.[{source}] AS original ON original.DocumentId = d.DependsOnDocumentId
                JOIN dbo.Warehouse AS warehouse ON warehouse.Id = metadata.WarehouseId
                WHERE d.DocumentType = '{kind}'
                ORDER BY CASE WHEN d.State = 5 THEN 0 WHEN d.State = 3 THEN 1 ELSE 2 END, metadata.DocumentId;
                """, """
                SELECT d.DependsOnDocumentId AS [Source ID], original.LineId AS [Source line], p.Name AS Product,
                    unit.Name AS Unit, line.Quantity AS [Return quantity], line.SnapshotBaseQuantity AS [Quantity in base units],
                    ledger.ValueDelta AS [Posted value change]
                FROM dbo.InventoryDocumentLine AS line JOIN dbo.InventoryDocument AS d ON d.Id = line.DocumentId
                JOIN dbo.InventoryLedger AS original ON original.Id = line.OriginalLedgerId
                JOIN dbo.Product AS p ON p.Id = line.ProductId JOIN dbo.UnitMeasure AS unit ON unit.Id = line.UnitMeasureId
                LEFT JOIN dbo.InventoryLedger AS ledger ON ledger.OperationId = d.PostedOperationId AND ledger.LineId = line.LineId
                WHERE line.DocumentId = @id ORDER BY line.LineId;
                """);
        }
        yield return new("transfer dispatch", "WarehouseTransfer", "TransferDispatch", TransferHeaders("Transfer dispatch"), """
            SELECT line.LineId AS [Line ID], p.Name AS Product, unit.Name AS Unit, line.Quantity,
                line.SnapshotBaseQuantity AS [Base quantity], -ledger.QuantityDelta AS [Dispatched quantity], -ledger.ValueDelta AS [Dispatched value]
            FROM dbo.WarehouseTransfer AS transfer JOIN dbo.InventoryDocument AS d ON d.Id = transfer.DispatchDocumentId
            JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = d.Id JOIN dbo.Product AS p ON p.Id = line.ProductId
            JOIN dbo.UnitMeasure AS unit ON unit.Id = line.UnitMeasureId
            LEFT JOIN dbo.InventoryLedger AS ledger ON ledger.OperationId = d.PostedOperationId AND ledger.LineId = line.LineId
            WHERE transfer.Id = @id ORDER BY line.LineId;
            """);
        yield return new("historical transfer receipt", "WarehouseTransfer", "TransferReceipt", TransferHeaders("Transfer receipt"), """
            SELECT line.LineId AS [Line ID], p.Name AS Product, unit.Name AS Unit, line.Quantity,
                ledger.QuantityDelta AS [Received quantity], ledger.ValueDelta AS [Received value]
            FROM dbo.WarehouseTransferCommand AS cmd JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = cmd.InventoryDocumentId
            JOIN dbo.Product AS p ON p.Id = line.ProductId JOIN dbo.UnitMeasure AS unit ON unit.Id = line.UnitMeasureId
            JOIN dbo.InventoryLedger AS ledger ON ledger.OperationId = cmd.OperationId AND ledger.LineId = line.LineId
            WHERE cmd.TransferId = @id AND cmd.Action = 4 AND cmd.ResultingRevision = @revision ORDER BY line.LineId;
            """);
        foreach (var (kind, label) in new[] { (1, "Positive adjustment"), (2, "Negative adjustment"), (3, "Scrap") })
        {
            yield return new(label, "StockAdjustment", "StockAdjustment", $"""
                SELECT adjustment.DocumentId AS [Document ID], adjustment.Number, '{label}' AS [Document type],
                    d.Revision, d.ConfirmedCurrency AS Currency, CONVERT(char(10), d.DocumentDate, 23) AS [Document date],
                    {StockStatus("d.State")} AS Status
                FROM dbo.StockAdjustment AS adjustment JOIN dbo.InventoryDocument AS d ON d.Id = adjustment.DocumentId
                WHERE adjustment.Kind = {kind}
                ORDER BY CASE WHEN d.State = 5 THEN 0 WHEN d.State = 3 THEN 1 ELSE 2 END, adjustment.DocumentId;
                """, """
                SELECT line.LineId AS [Line ID], warehouse.Name AS Warehouse, p.Name AS Product, unit.Name AS Unit, line.Quantity,
                    line.SnapshotBaseQuantity AS [Base quantity], ledger.QuantityDelta AS [Posted quantity change],
                    ledger.ValueDelta AS [Posted value change]
                FROM dbo.InventoryDocumentLine AS line JOIN dbo.InventoryDocument AS d ON d.Id = line.DocumentId
                JOIN dbo.Product AS p ON p.Id = line.ProductId JOIN dbo.UnitMeasure AS unit ON unit.Id = line.UnitMeasureId
                JOIN dbo.Warehouse AS warehouse ON warehouse.Id = line.WarehouseId
                LEFT JOIN dbo.InventoryLedger AS ledger ON ledger.OperationId = d.PostedOperationId AND ledger.LineId = line.LineId
                WHERE line.DocumentId = @id ORDER BY line.LineId;
                """);
        }
        yield return new("audit-only stock count", "StockCount", "StockCount", """
            SELECT count.Id AS [Document ID], count.Number, 'Stock Count' AS [Document type], warehouse.Name AS Warehouse,
                count.Revision, count.ConfirmedCurrency AS Currency, CONVERT(char(10), count.DocumentDate, 23) AS [Document date], 'Posted' AS Status
            FROM dbo.StockCount AS count JOIN dbo.Warehouse AS warehouse ON warehouse.Id = count.WarehouseId
            WHERE count.State = 3 AND count.VarianceDocumentId IS NULL ORDER BY count.Id;
            """, """
            SELECT line.LineId AS [Line ID], p.Name AS Product, unit.Name AS Unit, line.CountedQuantity AS [Counted quantity],
                line.SnapshotBaseQuantity AS [Count in base units], line.SnapshotOnHandQuantity AS [System quantity],
                line.SnapshotBaseQuantity - line.SnapshotOnHandQuantity AS [Variance quantity], 'No' AS [Has variance]
            FROM dbo.StockCountLine AS line JOIN dbo.Product AS p ON p.Id = line.ProductId
            JOIN dbo.UnitMeasure AS unit ON unit.Id = line.UnitMeasureId WHERE line.CountId = @id ORDER BY line.LineId;
            """);
    }

    private static string OrderLines(string table) => $"""
        SELECT line.LineId AS [Line ID], p.Name AS Product, unit.Name AS Unit, line.Quantity,
            line.SnapshotBaseQuantity AS [Base quantity], line.UnitPrice AS [Unit price before tax], line.LineAmount AS [Line amount before tax]
        FROM dbo.[{table}Line] AS line JOIN dbo.Product AS p ON p.Id = line.ProductId
        JOIN dbo.UnitMeasure AS unit ON unit.Id = line.UnitMeasureId WHERE line.[{table}Id] = @id ORDER BY line.LineId;
        """;

    private static string OrderHeaders(string table, string label) => $"""
        SELECT doc.Id AS [Document ID], doc.Number, '{label}' AS [Document type], warehouse.Name AS Warehouse,
            doc.Revision, doc.ConfirmedCurrency AS Currency, CONVERT(char(10), doc.OrderDate, 23) AS [Document date],
            CASE doc.State WHEN 1 THEN 'Draft' WHEN 2 THEN 'Confirmed' WHEN 3 THEN 'Closed' WHEN 4 THEN 'Cancelled' END AS Status
        FROM dbo.[{table}] AS doc JOIN dbo.Warehouse AS warehouse ON warehouse.Id = doc.WarehouseId
        ORDER BY CASE WHEN doc.State = 3 THEN 0 WHEN doc.State = 2 THEN 1 ELSE 2 END, doc.Id;
        """;

    private static string CommercialHeaders(string table, string parent, string label) => $"""
        SELECT doc.DocumentId AS [Document ID], doc.Number, '{label}' AS [Document type], warehouse.Name AS Warehouse,
            d.Revision, d.ConfirmedCurrency AS Currency, CONVERT(char(10), d.DocumentDate, 23) AS [Document date],
            original.Id AS [Source ID], original.Number AS [Source document], {StockStatus("d.State")} AS Status
        FROM dbo.[{table}] AS doc JOIN dbo.InventoryDocument AS d ON d.Id = doc.DocumentId
        JOIN dbo.[{parent}] AS original ON original.Id = doc.[{parent}Id]
        JOIN dbo.Warehouse AS warehouse ON warehouse.Id = original.WarehouseId
        ORDER BY CASE WHEN d.State = 5 THEN 0 WHEN d.State = 3 THEN 1 ELSE 2 END, doc.DocumentId;
        """;

    private static string TransferHeaders(string preferredStage) => $"""
        WITH target AS (
            SELECT TOP (1) t.Id, t.Number, t.Revision, w.Name AS Warehouse, d.Name AS Destination, t.State,
                doc.DocumentDate, doc.ConfirmedCurrency
            FROM dbo.WarehouseTransfer AS t JOIN dbo.Warehouse AS w ON w.Id = t.SourceWarehouseId
            JOIN dbo.Warehouse AS d ON d.Id = t.DestinationWarehouseId
            JOIN dbo.InventoryDocument AS doc ON doc.Id = t.DispatchDocumentId
            WHERE w.Name = '{Warehouse}' AND EXISTS (SELECT 1 FROM dbo.WarehouseTransferCommand WHERE TransferId = t.Id AND Action = 4)
            ORDER BY t.Id
        ), facts AS (
            SELECT target.Id AS [Document ID], target.Number, 'Transfer dispatch' AS [Document type], target.Warehouse,
                target.Destination AS [Destination warehouse], target.Revision, ConfirmedCurrency AS Currency,
                CONVERT(char(10), target.DocumentDate, 23) AS [Document date],
                CASE target.State WHEN 3 THEN 'In transit' WHEN 4 THEN 'Received' WHEN 6 THEN 'Reversed' END AS Status
            FROM target
            UNION ALL
            SELECT target.Id, target.Number, 'Transfer receipt', target.Warehouse, target.Destination, command.ResultingRevision,
                receipt.ConfirmedCurrency, CONVERT(char(10), receipt.DocumentDate, 23), {StockStatus("receipt.State")}
            FROM target JOIN dbo.WarehouseTransferCommand AS command ON command.TransferId = target.Id AND command.Action = 4
            JOIN dbo.InventoryDocument AS receipt ON receipt.Id = command.InventoryDocumentId
        )
        SELECT * FROM facts ORDER BY CASE WHEN [Document type] = '{preferredStage}' THEN 0 ELSE 1 END, Revision;
        """;

    private static string StockStatus(string state) =>
        $"CASE {state} WHEN 1 THEN 'Draft' WHEN 2 THEN 'Confirmed' WHEN 3 THEN 'Posted' WHEN 4 THEN 'Cancelled' WHEN 5 THEN 'Reversed' END";

    private static void Check(bool passed, string message)
    {
        if (!passed)
            throw new FixtureFailure("FAIL 06A-DOCUMENT-XLSX " + message);
        Console.WriteLine("PASS 06A-DOCUMENT-XLSX " + message);
    }

    private sealed record Workbook(List<Dictionary<string, string?>> Rows)
    {
        internal static Workbook Read(Stream stream)
        {
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
            XNamespace sheetNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            var sheet = Load("xl/worksheets/sheet1.xml") ?? throw new FixtureFailure("Missing worksheet.");
            Check(!sheet.Descendants(sheetNs + "f").Any(), "workbook cells contain no executable formulas");
            var strings = Load("xl/sharedStrings.xml")?.Descendants(sheetNs + "si")
                .Select(item => string.Concat(item.Descendants(sheetNs + "t").Select(text => text.Value))).ToArray() ?? [];
            var rows = sheet.Descendants(sheetNs + "row").ToArray();
            var columns = rows[0].Elements(sheetNs + "c").ToDictionary(Column, cell => Value(cell)!);
            var values = new List<Dictionary<string, string?>>();
            foreach (var row in rows.Skip(1))
            {
                var cells = row.Elements(sheetNs + "c").ToDictionary(Column, Value);
                values.Add(columns.ToDictionary(column => column.Value, column =>
                {
                    var value = cells.GetValueOrDefault(column.Key);
                    return string.IsNullOrEmpty(value) ? null : value;
                }));
            }
            return new(values);

            XDocument? Load(string path)
            {
                using var part = archive.GetEntry(path)?.Open();
                return part is null ? null : XDocument.Load(part);
            }

            static string Column(XElement cell) => new((cell.Attribute("r")?.Value ?? "").TakeWhile(char.IsAsciiLetter).ToArray());
            string? Value(XElement cell)
            {
                var value = cell.Element(sheetNs + "v")?.Value;
                if (cell.Attribute("t")?.Value == "s")
                    return strings[int.Parse(value!, CultureInfo.InvariantCulture)];
                if (cell.Attribute("t")?.Value == "inlineStr")
                    return string.Concat(cell.Descendants(sheetNs + "t").Select(text => text.Value));
                if (value is not null)
                    throw new FixtureFailure("Document workbook value is not a text cell.");
                return null;
            }
        }
    }

    private sealed record Case(string Name, string ListKind, string DetailKind, string Headers, string Lines);
}
