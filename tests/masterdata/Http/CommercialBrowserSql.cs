using System.Globalization;
using System.Text.Json;
using Microsoft.Data.SqlClient;

internal static class CommercialBrowserSql
{
    internal static async Task Run(string connectionString, string area, CancellationToken token)
    {
        var report = Environment.GetEnvironmentVariable("MYWHMS_BROWSER_REPORT");
        var browser = Environment.GetEnvironmentVariable(area == "sales" ? "MYWHMS_SALES_BROWSER_SCRIPT" : "MYWHMS_PURCHASING_BROWSER_SCRIPT");
        if (report is null || browser is null || Environment.GetEnvironmentVariable("MYWHMS_COMMERCIAL_HARDENING_BASELINE") == "1")
            return;

        await using var raw = File.OpenRead(Path.Combine(report, area, "browser.json"));
        using var evidence = await JsonDocument.ParseAsync(raw, cancellationToken: token);
        var expected = evidence.RootElement.GetProperty("sql");
        await using var sql = new SqlConnection(connectionString);
        await sql.OpenAsync(token);
        foreach (var item in expected.GetProperty("emptyParents").EnumerateArray())
        {
            long parent = long.Parse(item.GetString()!, CultureInfo.InvariantCulture);
            await using var children = new SqlCommand(area == "sales"
                ? "SELECT COUNT(*) FROM dbo.SalesDelivery WHERE SalesOrderId = @parent;"
                : "SELECT COUNT(*) FROM dbo.PurchaseReceipt WHERE PurchaseOrderId = @parent;", sql);
            children.Parameters.AddWithValue("@parent", parent);
            Check($"03R {area} browser lookup left no child document on source {parent}", await children.ExecuteScalarAsync(token) is 0);
        }
        foreach (var draft in expected.GetProperty("drafts").EnumerateArray())
        {
            var id = Id(draft, "id");
            var (header, line, key) = draft.GetProperty("path").GetString() switch
            {
                "Purchasing/PurchaseOrder" => ("PurchaseOrder", "PurchaseOrderLine", "PurchaseOrderId"),
                "Sales/SalesOrder" => ("SalesOrder", "SalesOrderLine", "SalesOrderId"),
                "Purchasing/PurchaseReceipt" or "Sales/SalesDelivery" => ("InventoryDocument", "InventoryDocumentLine", "DocumentId"),
                _ => throw new FixtureFailure("Unknown commercial browser draft path.")
            };
            await using var command = new SqlCommand($"""
                SELECT COUNT(*) FROM dbo.{header} AS header
                JOIN dbo.{line} AS line ON line.{key} = header.Id
                WHERE header.Id = @id AND header.Revision = @revision AND (@state IS NULL OR header.State = @state)
                    AND line.LineId = 1 AND line.Quantity = @quantity;
                """, sql);
            command.Parameters.AddWithValue("@id", id);
            command.Parameters.AddWithValue("@revision", Id(draft, "revision"));
            command.Parameters.Add("@state", System.Data.SqlDbType.Int).Value =
                draft.TryGetProperty("state", out var state) ? state.GetInt32() : DBNull.Value;
            command.Parameters.AddWithValue("@quantity", decimal.Parse(draft.GetProperty("quantity").GetString()!, CultureInfo.InvariantCulture));
            Check($"03R {area} browser draft {id} reconciles to its persisted revision and quantity", await command.ExecuteScalarAsync(token) is 1);
        }

        foreach (var operation in expected.GetProperty("operations").EnumerateArray())
        {
            var id = Id(operation, "id");
            var parent = Id(operation, "parent");
            var post = operation.GetProperty("post").GetGuid();
            var reverse = operation.TryGetProperty("reverse", out var reversed) ? reversed.GetGuid() : (Guid?)null;
            string? reason = reverse.HasValue ? operation.GetProperty("reason").GetString() : null;
            await using var document = new SqlCommand("""
                SELECT COUNT(*) FROM dbo.InventoryDocument
                WHERE Id = @id AND State = @state AND Revision = @revision AND PostedOperationId = @post
                    AND (ReversalOperationId = @reverse OR (ReversalOperationId IS NULL AND @reverse IS NULL));
                """, sql);
            document.Parameters.AddWithValue("@id", id);
            document.Parameters.AddWithValue("@state", reverse.HasValue ? 5 : 3);
            document.Parameters.AddWithValue("@revision", reverse.HasValue ? 4L : 3L);
            document.Parameters.AddWithValue("@post", post);
            document.Parameters.Add("@reverse", System.Data.SqlDbType.UniqueIdentifier).Value = (object?)reverse ?? DBNull.Value;
            Check($"03R {area} browser document {id} binds one exact Post and the expected reversal revision", await document.ExecuteScalarAsync(token) is 1);

            bool sales = area == "sales";
            string source = sales ? """
                SELECT COUNT(*) FROM dbo.SalesDelivery AS delivery
                JOIN dbo.SalesOrder AS sales ON sales.Id = delivery.SalesOrderId
                JOIN dbo.InventoryReservation AS reservation ON reservation.OrderId = sales.ReservationOrderId AND reservation.LineId = 1
                JOIN dbo.InventoryLedger AS ledger ON ledger.OperationId = @post AND ledger.ReservationOrderId = reservation.OrderId
                    AND ledger.ReservationLineId = reservation.LineId AND ledger.ProductId = reservation.ProductId
                WHERE delivery.DocumentId = @id AND delivery.SalesOrderId = @parent AND reservation.RemainingQuantity = @remaining
                    AND reservation.ReleasedQuantity = 0 AND reservation.OriginalQuantity = 2;
                """ : """
                SELECT COUNT(*) FROM dbo.PurchaseReceiptLine AS receipt
                JOIN dbo.PurchaseOrderLine AS source ON source.PurchaseOrderId = receipt.PurchaseOrderId AND source.LineId = receipt.PurchaseOrderLineId
                JOIN dbo.InventoryDocumentReceiptAmount AS amount ON amount.DocumentId = receipt.DocumentId AND amount.LineId = receipt.LineId
                JOIN dbo.InventoryLedger AS ledger ON ledger.OperationId = @post AND ledger.LineId = receipt.LineId AND ledger.ProductId = source.ProductId
                WHERE receipt.DocumentId = @id AND receipt.PurchaseOrderId = @parent AND amount.Amount = 8;
                """;
            await using var binding = new SqlCommand(source, sql);
            binding.Parameters.AddWithValue("@id", id);
            binding.Parameters.AddWithValue("@parent", parent);
            binding.Parameters.AddWithValue("@post", post);
            binding.Parameters.AddWithValue("@remaining", reverse.HasValue ? 2 : 1);
            Check($"03R {area} browser document {id} reconciles source and {(sales ? "reservation" : "acquisition amount")}", await binding.ExecuteScalarAsync(token) is 1);

            await using var movement = new SqlCommand("""
                SELECT COUNT(*) FROM dbo.InventoryOperation AS operation
                JOIN dbo.InventoryLedger AS ledger ON ledger.OperationId = operation.OperationId
                WHERE operation.OperationId = @operation AND operation.DocumentId = @id
                    AND (operation.ReversesOperationId = @original OR (operation.ReversesOperationId IS NULL AND @original IS NULL))
                    AND (operation.ReversalReason = @reason OR (operation.ReversalReason IS NULL AND @reason IS NULL))
                    AND ledger.QuantityDelta = @quantity AND ledger.ValueDelta = @value
                    AND (SELECT COUNT(*) FROM dbo.InventoryLedger WHERE OperationId = @operation) = 1;
                """, sql);
            movement.Parameters.AddWithValue("@id", id);
            var operationParameter = movement.Parameters.Add("@operation", System.Data.SqlDbType.UniqueIdentifier);
            var originalParameter = movement.Parameters.Add("@original", System.Data.SqlDbType.UniqueIdentifier);
            var reasonParameter = movement.Parameters.Add("@reason", System.Data.SqlDbType.NVarChar, 250);
            var quantityParameter = movement.Parameters.Add("@quantity", System.Data.SqlDbType.Int);
            var valueParameter = movement.Parameters.Add("@value", System.Data.SqlDbType.Int);
            operationParameter.Value = post;
            originalParameter.Value = reasonParameter.Value = DBNull.Value;
            quantityParameter.Value = sales ? -1 : 1;
            valueParameter.Value = sales ? -8 : 8;
            Check($"03R {area} browser document {id} records a single original movement and warehouse valuation", await movement.ExecuteScalarAsync(token) is 1);
            if (reverse is Guid compensation)
            {
                operationParameter.Value = compensation;
                originalParameter.Value = post;
                reasonParameter.Value = reason!;
                quantityParameter.Value = sales ? 1 : -1;
                valueParameter.Value = sales ? 8 : -8;
                Check($"03R {area} browser document {id} records a single compensation with the normalized reason", await movement.ExecuteScalarAsync(token) is 1);
            }
            foreach (var losing in operation.GetProperty("losing").EnumerateArray())
            {
                await using var rejected = new SqlCommand("SELECT COUNT(*) FROM dbo.InventoryOperation WHERE OperationId = @operation;", sql);
                rejected.Parameters.AddWithValue("@operation", losing.GetGuid());
                Check($"03R {area} browser document {id} has no operation for a rejected or superseded tuple", await rejected.ExecuteScalarAsync(token) is 0);
            }
        }
    }

    private static long Id(JsonElement item, string key) =>
        long.Parse(item.GetProperty(key).GetString()!, CultureInfo.InvariantCulture);

    private static void Check(string name, bool condition)
    {
        if (!condition) throw new FixtureFailure(name);
        Console.WriteLine($"PASS {name}");
    }
}
