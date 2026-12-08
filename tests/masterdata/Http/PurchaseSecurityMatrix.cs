using Microsoft.Data.SqlClient;

internal static class PurchaseSecurityMatrix
{
    private const string Order = "Purchasing/PurchaseOrder";
    private const string Receipt = "Purchasing/PurchaseReceipt";
    private const string Grants = "WarehouseSecurity/UserWarehouseGrant";
    private const string PermissionEndpoint = "Administration/UserPermission/Update";
    private const string Reason = "Correct the authorized receipt";
    private static readonly string[] Actions = ["View", "Create", "Update", "Confirm", "Cancel", "Close", "Post", "Reverse", "Export"];

    internal static async Task Run(Session admin, Session actor, int adminId, int actorId, string connectionString, CancellationToken token)
    {
        var grants = await admin.Post(Grants + "/List", new { });
        Require(grants, "read the administrator grant fixture");
        if (!grants.Value.GetProperty("Entities").EnumerateArray().Any(row => row.GetProperty("UserId").GetInt32() == adminId &&
            row.GetProperty("AllWarehouses").GetBoolean()))
            await CreateRow(admin, Grants, new { UserId = adminId, AllWarehouses = true });

        int assigned = await CreateRow(admin, "MasterData/Warehouse", new { Name = "Purchasing assigned warehouse" });
        int other = await CreateRow(admin, "MasterData/Warehouse", new { Name = "Purchasing unassigned warehouse" });
        int grant = await CreateRow(admin, Grants, new { UserId = actorId, WarehouseId = assigned, AllWarehouses = false });
        int unit = await CreateRow(admin, "MasterData/UnitMeasure", new { Name = "Purchasing security each" });
        int group = await CreateRow(admin, "MasterData/ProductGroup", new { Name = "Purchasing security products" });
        int product = await CreateRow(admin, "MasterData/Product", new
        {
            Name = "Purchasing security item", BaseUnitMeasureId = unit, ProductGroupId = group, UnitPriceText = "10.25", Physical = true
        });
        int vendorGroup = await CreateRow(admin, "MasterData/VendorGroup", new { Name = "Purchasing security vendor group" });
        int vendorCategory = await CreateRow(admin, "MasterData/VendorCategory", new { Name = "Purchasing security vendor category" });
        int vendor = await CreateRow(admin, "MasterData/Vendor", new
        {
            Name = "Purchasing security vendor", VendorGroupId = vendorGroup, VendorCategoryId = vendorCategory,
            Street = "Fixture Street", City = "Fixture City", State = "Fixture State", ZipCode = "01234",
            PhoneNumber = "0123456789", EmailAddress = "purchase-vendor@example.test"
        });

        var hiddenOrder = Identity(Require(await admin.Post(Order + "/Create", OrderDraft(other)), "create the hidden order fixture"));
        hiddenOrder = Identity(Require(await admin.Post(Order + "/Confirm", hiddenOrder), "confirm the hidden order fixture"));
        var hiddenReceipt = Identity(Require(await admin.Post(Receipt + "/Create", ReceiptDraft(hiddenOrder.Id)), "create the hidden receipt fixture"));
        hiddenReceipt = Identity(Require(await admin.Post(Receipt + "/Confirm", hiddenReceipt), "confirm the hidden receipt fixture"));

        await PermissionsExcept("View");
        foreach (var (route, hidden) in new[] { (Order, hiddenOrder), (Receipt, hiddenReceipt) })
        {
            await Deny(actor, route + "/List", new { }, "AccessDenied", "without View");
            await Deny(actor, route + "/Retrieve", new { hidden.Id }, "AccessDenied", "without View");
        }
        await PermissionsExcept(null);

        var wrongOperation = Guid.NewGuid();
        (string Path, object Body)[] wrongScope =
        [
            (Order + "/Create", OrderDraft(other)),
            (Order + "/Update", OrderDraft(assigned, hiddenOrder)),
            (Order + "/Confirm", hiddenOrder),
            (Order + "/Cancel", hiddenOrder),
            (Order + "/Close", hiddenOrder),
            (Receipt + "/Create", ReceiptDraft(hiddenOrder.Id)),
            (Receipt + "/Update", ReceiptDraft(hiddenOrder.Id, hiddenReceipt)),
            (Receipt + "/Confirm", hiddenReceipt),
            (Receipt + "/Cancel", hiddenReceipt),
            (Receipt + "/Post", new { hiddenReceipt.Id, hiddenReceipt.Revision, OperationId = wrongOperation }),
            (Receipt + "/Reverse", new { hiddenReceipt.Id, hiddenReceipt.Revision, OperationId = wrongOperation, Reason })
        ];
        foreach (var (path, body) in wrongScope)
            await Deny(actor, path, body, "WarehouseScopeDenied", "against an unassigned warehouse");

        var order = Identity(await Act(Order, "Create", OrderDraft(assigned), expectedState: 1));
        await Deny(actor, Order + "/Update", OrderDraft(other, order), "WarehouseScopeDenied", "moving an authorized draft to an unassigned warehouse");
        order = Identity(await Act(Order, "Update", OrderDraft(assigned, order, "4"), expectedState: 1));
        order = Identity(await Act(Order, "Confirm", order, expectedState: 2));
        var receipt = Identity(await Act(Receipt, "Create", ReceiptDraft(order.Id), expectedState: 1));
        receipt = Identity(await Act(Receipt, "Update", ReceiptDraft(order.Id, receipt, "2"), expectedState: 1));
        receipt = Identity(await Act(Receipt, "Confirm", receipt, expectedState: 2));

        foreach (var (route, visible, hidden) in new[] { (Order, order, hiddenOrder), (Receipt, receipt, hiddenReceipt) })
        {
            await AssertRows(actor, route, new { }, [visible.Id]);
            await AssertRows(actor, route, new { ColumnSelection = 5, EqualityFilter = new { hidden.Id } }, []);
            await Deny(actor, route + "/Retrieve", new { hidden.Id }, "DocumentUnavailable", "without disclosing an out-of-scope document");
            var details = await actor.Post(route + "/Retrieve", new { visible.Id });
            Check(route + " Retrieve returns the authorized identity and its exact line quantity", details.Success &&
                details.Value.GetProperty("Entity").GetProperty("Id").GetString() == visible.Id &&
                details.Value.GetProperty("Lines")[0].GetProperty("Quantity").GetString() == (route == Order ? "4.000000" : "2.000000"), details);
        }

        var post = new { receipt.Id, receipt.Revision, OperationId = Guid.NewGuid() };
        var posted = await Act(Receipt, "Post", post, expectedState: 3);
        Check("authorized Post returns the committed acquisition amount as invariant text", AmountIs(posted, "20.500000"), posted);
        await DocumentPrintMatrix.Printed(actor, "PurchaseOrder", order.Id,
            "Purchase Order", "Purchasing security vendor", "41.000000");
        await DocumentPrintMatrix.Printed(actor, "PurchaseReceipt", receipt.Id,
            "Goods Receipt", "Purchasing security item", "20.500000");
        await DocumentPrintMatrix.Unavailable(actor, "PurchaseOrder", hiddenOrder.Id, "outside warehouse scope");
        await DocumentPrintMatrix.Unavailable(actor, "PurchaseReceipt", hiddenReceipt.Id, "outside warehouse scope");
        await DocumentPrintMatrix.Unavailable(actor, "PurchaseReceipt", "invalid", "with a malformed ID");
        await PermissionsExcept("Export");
        await DocumentPrintMatrix.PermissionDenied(actor, "PurchaseReceipt", receipt.Id, "Export");
        await PermissionsExcept("View");
        await DocumentPrintMatrix.PermissionDenied(actor, "PurchaseOrder", order.Id, "View");
        await PermissionsExcept(null);
        var postedId = Identity(posted);
        var reverse = new { postedId.Id, postedId.Revision, OperationId = Guid.NewGuid(), Reason };
        var reversed = await Act(Receipt, "Reverse", reverse, expectedState: 5);
        Check("authorized Reverse returns the original amount with its compensating sign", AmountIs(reversed, "-20.500000"), reversed);
        await DocumentPrintMatrix.Printed(actor, "PurchaseReceipt", receipt.Id, "20.500000",
            "Original posting shown for reference. Its stock effects have been reversed.");

        var repeatedPost = await actor.Post(Receipt + "/Post", post);
        Check("exact Post after reversal returns the committed amount and original revision", Replayed(repeatedPost, posted, "20.500000"), repeatedPost);
        var repeatedReverse = await actor.Post(Receipt + "/Reverse", reverse);
        Check("exact Reverse returns the committed compensation and original revision", Replayed(repeatedReverse, reversed, "-20.500000"), repeatedReverse);

        var emptyOrder = Identity(Require(await actor.Post(Order + "/Create", OrderDraft(assigned)), "create the order cancellation fixture"));
        await Act(Order, "Cancel", emptyOrder, expectedState: 4);
        var pendingReceipt = Identity(Require(await actor.Post(Receipt + "/Create", ReceiptDraft(order.Id)), "create the receipt cancellation fixture"));
        await Act(Receipt, "Cancel", pendingReceipt, expectedState: 4);

        var finalReceipt = Identity(Require(await actor.Post(Receipt + "/Create", ReceiptDraft(order.Id)), "create the partial-close receipt fixture"));
        finalReceipt = Identity(Require(await actor.Post(Receipt + "/Confirm", finalReceipt), "confirm the partial-close receipt fixture"));
        var finalPost = new { finalReceipt.Id, finalReceipt.Revision, OperationId = Guid.NewGuid() };
        var finalPosted = Require(await actor.Post(Receipt + "/Post", finalPost), "post the partial-close receipt fixture");
        await Act(Order, "Close", order, expectedState: 3);
        var closedReplay = await actor.Post(Receipt + "/Post", finalPost);
        Check("authorized exact Post remains readable after order close", Replayed(closedReplay, finalPosted, "10.250000"), closedReplay);

        await PermissionsExcept("Post");
        await Deny(actor, Receipt + "/Post", post, "AccessDenied", "retrying after Post permission revocation in the same session");
        await PermissionsExcept("Reverse");
        await Deny(actor, Receipt + "/Reverse", reverse, "AccessDenied", "retrying after Reverse permission revocation in the same session");
        await PermissionsExcept(null);
        Require(await admin.Post(Grants + "/Delete", new { EntityId = grant }), "revoke the assigned grant");
        await DocumentPrintMatrix.Unavailable(actor, "PurchaseReceipt", receipt.Id, "after same-session scope revocation");
        await AssertRows(actor, Order, new { }, []);
        await AssertRows(actor, Receipt, new { }, []);
        await Deny(actor, Order + "/Retrieve", new { order.Id }, "DocumentUnavailable", "in the same session after grant revocation");
        await Deny(actor, Receipt + "/Retrieve", new { receipt.Id }, "DocumentUnavailable", "in the same session after grant revocation");
        await Deny(actor, Receipt + "/Post", post, "WarehouseScopeDenied", "retrying in the same session after grant revocation");
        await Deny(actor, Receipt + "/Reverse", reverse, "WarehouseScopeDenied", "retrying in the same session after grant revocation");

        await using var observer = new SqlConnection(connectionString);
        await observer.OpenAsync(token);
        await using var proof = new SqlCommand("""
            SELECT CASE WHEN
                (SELECT COUNT(*) FROM dbo.InventoryOperation WHERE OperationId IN (@post, @reverse, @finalPost))=3
                AND NOT EXISTS (SELECT 1 FROM dbo.InventoryOperation WHERE OperationId=@wrongOperation)
                AND EXISTS (SELECT 1 FROM dbo.PurchaseOrder WHERE Id=@hiddenOrder AND State=2 AND Revision=2)
                AND EXISTS (SELECT 1 FROM dbo.InventoryDocument WHERE Id=@hiddenReceipt AND State=2 AND Revision=2 AND PostedOperationId IS NULL)
                AND EXISTS (SELECT 1 FROM dbo.InventoryBalance WHERE WarehouseId=@assigned AND ProductId=@product
                    AND OnHandQuantity=1 AND InventoryValue=10.25)
                AND NOT EXISTS (SELECT 1 FROM dbo.InventoryBalance WHERE WarehouseId=@other AND ProductId=@product)
                THEN 1 ELSE 0 END;
            """, observer);
        proof.Parameters.AddWithValue("@post", post.OperationId);
        proof.Parameters.AddWithValue("@reverse", reverse.OperationId);
        proof.Parameters.AddWithValue("@finalPost", finalPost.OperationId);
        proof.Parameters.AddWithValue("@wrongOperation", wrongOperation);
        proof.Parameters.AddWithValue("@hiddenOrder", hiddenOrder.Id);
        proof.Parameters.AddWithValue("@hiddenReceipt", hiddenReceipt.Id);
        proof.Parameters.AddWithValue("@assigned", assigned);
        proof.Parameters.AddWithValue("@other", other);
        proof.Parameters.AddWithValue("@product", product);
        Check("independent SQL observes exactly the authorized operations, stock, and unchanged hidden documents",
            await proof.ExecuteScalarAsync(token) is 1);

        async Task PermissionsExcept(string? omitted)
        {
            Require(await admin.Post(PermissionEndpoint, new
            {
                UserID = actorId,
                Permissions = Actions.Where(action => action != omitted)
                    .Select(action => new { PermissionKey = "Warehouse:" + action, Granted = true }).ToArray()
            }), "replace the scope fixture's functional permissions");
        }

        async Task<Reply> Act(string route, string action, object body, int expectedState)
        {
            var path = route + "/" + action;
            await PermissionsExcept(action);
            await Deny(actor, path, body, "AccessDenied", "while holding all purchase permissions except " + action);
            await PermissionsExcept(null);
            var result = await actor.Post(path, body);
            Check(path + " succeeds with the required permission and warehouse grant", result.Success &&
                result.Value.GetProperty("State").GetInt32() == expectedState, result);
            return result;
        }

        object OrderDraft(int warehouse, DocumentIdentity? id = null, string quantity = "3") => new
        {
            Id = id?.Id, Revision = id?.Revision, WarehouseId = warehouse, VendorId = vendor, OrderDate = "2026-12-07",
            Lines = new[] { new { LineId = "1", ProductId = product, UnitMeasureId = unit, Quantity = quantity, UnitPrice = "10.25" } }
        };

        object ReceiptDraft(string orderId, DocumentIdentity? id = null, string quantity = "1") => new
        {
            Id = id?.Id, Revision = id?.Revision, PurchaseOrderId = orderId, DocumentDate = "2026-12-07",
            Lines = new[] { new { LineId = "1", PurchaseOrderLineId = "1", UnitMeasureId = unit, Quantity = quantity } }
        };
    }

    private static bool AmountIs(Reply result, string expected) => result.Success &&
        result.Value.GetProperty("Amounts")[0].GetProperty("Amount").GetString() == expected;

    private static bool Replayed(Reply replay, Reply original, string amount) => AmountIs(replay, amount) &&
        replay.Value.GetProperty("Replayed").GetBoolean() && Identity(replay) == Identity(original) &&
        replay.Value.GetProperty("OperationId").GetGuid() == original.Value.GetProperty("OperationId").GetGuid();

    private static DocumentIdentity Identity(Reply result) => new(result.Value.GetProperty("Id").GetString()!,
        result.Value.GetProperty("Revision").GetString()!);

    private static async Task AssertRows(Session actor, string path, object request, string[] ids)
    {
        var result = await actor.Post(path + "/List", request);
        Check(path + " List returns only the authorized requested identities", result.Success && result.Value.GetProperty("Entities")
            .EnumerateArray().Select(row => row.GetProperty("Id").GetString()).Order().SequenceEqual(ids.Order()), result);
    }

    private static async Task Deny(Session actor, string path, object request, string code, string context)
    {
        var result = await actor.Post(path, request);
        Check(path + " is denied " + context, result.ErrorCode == code, result);
    }

    private static async Task<int> CreateRow(Session admin, string path, object entity) =>
        Require(await admin.Post(path + "/Create", new { Entity = entity }), "create the " + path + " setup row")
            .Value.GetProperty("EntityId").GetInt32();

    private static Reply Require(Reply result, string action) => result.Success ? result : throw Failure(action, result);

    private static void Check(string label, bool condition, Reply? result = null)
    {
        if (!condition)
            throw Failure(label, result);
        Console.WriteLine("PASS 03A-SEC-01 " + label);
    }

    private static FixtureFailure Failure(string label, Reply? result) => new(
        $"FAIL 03A-SEC-01 {label}{(result is null ? "" : $" (HTTP {(int)result.Status}, code {result.SafeErrorCode})")}");

    private sealed record DocumentIdentity(string Id, string Revision);
}
