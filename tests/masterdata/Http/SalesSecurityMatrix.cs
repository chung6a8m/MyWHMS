using Microsoft.Data.SqlClient;

internal static class SalesSecurityMatrix
{
    private const string Order = "Sales/SalesOrder";
    private const string Delivery = "Sales/SalesDelivery";
    private const string PurchaseOrder = "Purchasing/PurchaseOrder";
    private const string PurchaseReceipt = "Purchasing/PurchaseReceipt";
    private const string Grants = "WarehouseSecurity/UserWarehouseGrant";
    private const string PermissionEndpoint = "Administration/UserPermission/Update";
    private const string Reason = "Correct the authorized delivery";
    private static readonly string[] Actions = ["View", "Create", "Update", "Confirm", "Cancel", "Close", "Post", "Reverse", "Export"];

    internal static async Task Run(Session admin, Session actor, int adminId, int actorId, string connectionString, CancellationToken token)
    {
        var grants = await admin.Post(Grants + "/List", new { });
        Require(grants, "read the administrator grant fixture");
        if (!grants.Value.GetProperty("Entities").EnumerateArray().Any(row => row.GetProperty("UserId").GetInt32() == adminId &&
            row.GetProperty("AllWarehouses").GetBoolean()))
            await CreateRow(admin, Grants, new { UserId = adminId, AllWarehouses = true });

        int assigned = await CreateRow(admin, "MasterData/Warehouse", new { Name = "Sales assigned warehouse" });
        int other = await CreateRow(admin, "MasterData/Warehouse", new { Name = "Sales unassigned warehouse" });
        int grant = await CreateRow(admin, Grants, new { UserId = actorId, WarehouseId = assigned, AllWarehouses = false });
        int unit = await CreateRow(admin, "MasterData/UnitMeasure", new { Name = "Sales security each" });
        int group = await CreateRow(admin, "MasterData/ProductGroup", new { Name = "Sales security products" });
        int product = await CreateRow(admin, "MasterData/Product", new
        {
            Name = "Sales security item", BaseUnitMeasureId = unit, ProductGroupId = group, UnitPriceText = "37.25", Physical = true
        });
        int customerGroup = await CreateRow(admin, "MasterData/CustomerGroup", new { Name = "Sales security customer group" });
        int customerCategory = await CreateRow(admin, "MasterData/CustomerCategory", new { Name = "Sales security customer category" });
        int customer = await CreateRow(admin, "MasterData/Customer", new
        {
            Name = "Sales security customer", CustomerGroupId = customerGroup, CustomerCategoryId = customerCategory,
            Street = "Fixture Street", City = "Fixture City", State = "Fixture State", ZipCode = "01234",
            PhoneNumber = "0123456789", EmailAddress = "sales-customer@example.test"
        });
        int tax = await CreateRow(admin, "Settings/Tax", new { Name = "Sales security tax", PercentageText = "10" });
        int vendorGroup = await CreateRow(admin, "MasterData/VendorGroup", new { Name = "Sales stock fixture vendor group" });
        int vendorCategory = await CreateRow(admin, "MasterData/VendorCategory", new { Name = "Sales stock fixture vendor category" });
        int vendor = await CreateRow(admin, "MasterData/Vendor", new
        {
            Name = "Sales stock fixture vendor", VendorGroupId = vendorGroup, VendorCategoryId = vendorCategory,
            Street = "Fixture Street", City = "Fixture City", State = "Fixture State", ZipCode = "01234",
            PhoneNumber = "0123456789", EmailAddress = "sales-vendor@example.test"
        });
        await SeedStock(assigned, "8");
        await SeedStock(other, "5");

        var hiddenOrder = Identity(Require(await admin.Post(Order + "/Create", OrderDraft(other)), "create the hidden order fixture"));
        hiddenOrder = Identity(Require(await admin.Post(Order + "/Confirm", hiddenOrder), "confirm the hidden order fixture"));
        var hiddenDelivery = Identity(Require(await admin.Post(Delivery + "/Create", DeliveryDraft(hiddenOrder.Id)), "create the hidden delivery fixture"));
        hiddenDelivery = Identity(Require(await admin.Post(Delivery + "/Confirm", hiddenDelivery), "confirm the hidden delivery fixture"));

        await PermissionsExcept("View");
        foreach (var (route, hidden) in new[] { (Order, hiddenOrder), (Delivery, hiddenDelivery) })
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
            (Delivery + "/Create", DeliveryDraft(hiddenOrder.Id)),
            (Delivery + "/Update", DeliveryDraft(hiddenOrder.Id, hiddenDelivery)),
            (Delivery + "/Confirm", hiddenDelivery),
            (Delivery + "/Cancel", hiddenDelivery),
            (Delivery + "/Post", new { hiddenDelivery.Id, hiddenDelivery.Revision, OperationId = wrongOperation }),
            (Delivery + "/Reverse", new { hiddenDelivery.Id, hiddenDelivery.Revision, OperationId = wrongOperation, Reason })
        ];
        foreach (var (path, body) in wrongScope)
            await Deny(actor, path, body, "WarehouseScopeDenied", "against an unassigned warehouse");

        var order = Identity(await Act(Order, "Create", OrderDraft(assigned), expectedState: 1));
        await Deny(actor, Order + "/Update", OrderDraft(other, order), "WarehouseScopeDenied", "moving an authorized draft to an unassigned warehouse");
        order = Identity(await Act(Order, "Update", OrderDraft(assigned, order, "4"), expectedState: 1));
        order = Identity(await Act(Order, "Confirm", order, expectedState: 2));
        var sold = await actor.Post(Order + "/Retrieve", new { order.Id });
        Check("confirmed sales order freezes the tax-exclusive subtotal and one tax amount at full scale", sold.Success &&
            sold.Value.GetProperty("Entity").GetProperty("Subtotal").GetString() == "149.000000" &&
            sold.Value.GetProperty("Entity").GetProperty("TaxAmount").GetString() == "14.900000" &&
            sold.Value.GetProperty("Entity").GetProperty("Total").GetString() == "163.900000", sold);
        await OrderProgress(order, "0.000000", "4.000000", "0.000000", "4.000000", "confirmation reserves the complete order");
        var delivery = Identity(await Act(Delivery, "Create", DeliveryDraft(order.Id), expectedState: 1));
        delivery = Identity(await Act(Delivery, "Update", DeliveryDraft(order.Id, delivery, "2"), expectedState: 1));
        delivery = Identity(await Act(Delivery, "Confirm", delivery, expectedState: 2));

        foreach (var (route, visible, hidden) in new[] { (Order, order, hiddenOrder), (Delivery, delivery, hiddenDelivery) })
        {
            await AssertRows(actor, route, new { }, [visible.Id]);
            await AssertRows(actor, route, new { ColumnSelection = 5, EqualityFilter = new { hidden.Id } }, []);
            await Deny(actor, route + "/Retrieve", new { hidden.Id }, "DocumentUnavailable", "without disclosing an out-of-scope document");
            var details = await actor.Post(route + "/Retrieve", new { visible.Id });
            Check(route + " Retrieve returns the authorized identity and its exact line quantity", details.Success &&
                details.Value.GetProperty("Entity").GetProperty("Id").GetString() == visible.Id &&
                details.Value.GetProperty("Lines")[0].GetProperty("Quantity").GetString() == (route == Order ? "4.000000" : "2.000000"), details);
        }

        var post = new { delivery.Id, delivery.Revision, OperationId = Guid.NewGuid() };
        var posted = await Act(Delivery, "Post", post, expectedState: 3);
        await DocumentPrintMatrix.Printed(actor, "SalesOrder", order.Id, "Sales Order", "163.900000", "149.000000", "14.900000");
        await DocumentPrintMatrix.Printed(actor, "SalesDelivery", delivery.Id, "Delivery", "-15.000000");
        await DocumentPrintMatrix.Unavailable(actor, "SalesDelivery", hiddenDelivery.Id, "outside warehouse scope");
        var deliveryDetail = await actor.Post(Delivery + "/Retrieve", new { delivery.Id });
        Check("authorized Post stores outbound stock value at moving cost, separate from the selling price", deliveryDetail.Success &&
            deliveryDetail.Value.GetProperty("Lines")[0].GetProperty("StockValue").GetString() == "-15.000000" &&
            deliveryDetail.Value.GetProperty("Lines")[0].GetProperty("UnitCost").GetString() == "7.500000" &&
            deliveryDetail.Value.GetProperty("Lines")[0].GetProperty("SalesOrderLineId").GetString() == "1", deliveryDetail);
        await OrderProgress(order, "2.000000", "2.000000", "0.000000", "2.000000", "delivery consumes only the posted quantity");
        var postedId = Identity(posted);
        var reverse = new { postedId.Id, postedId.Revision, OperationId = Guid.NewGuid(), Reason };
        var reversed = await Act(Delivery, "Reverse", reverse, expectedState: 5);
        await OrderProgress(order, "0.000000", "4.000000", "0.000000", "4.000000", "reverse restores the original allocation");

        var repeatedPost = await actor.Post(Delivery + "/Post", post);
        Check("exact Post after reversal returns the original operation and revision", Replayed(repeatedPost, posted), repeatedPost);
        var repeatedReverse = await actor.Post(Delivery + "/Reverse", reverse);
        Check("exact Reverse returns the compensation operation and revision", Replayed(repeatedReverse, reversed), repeatedReverse);

        var emptyOrder = Identity(Require(await actor.Post(Order + "/Create", OrderDraft(assigned, quantity: "1")), "create the order cancellation fixture"));
        emptyOrder = Identity(Require(await actor.Post(Order + "/Confirm", emptyOrder), "confirm the order cancellation fixture"));
        await Act(Order, "Cancel", emptyOrder, expectedState: 4);
        await OrderProgress(emptyOrder, "0.000000", "0.000000", "1.000000", "1.000000", "cancel releases the unfulfilled reservation");
        var pendingDelivery = Identity(Require(await actor.Post(Delivery + "/Create", DeliveryDraft(order.Id)), "create the delivery cancellation fixture"));
        await Act(Delivery, "Cancel", pendingDelivery, expectedState: 4);

        var finalDelivery = Identity(Require(await actor.Post(Delivery + "/Create", DeliveryDraft(order.Id)), "create the partial-close delivery fixture"));
        finalDelivery = Identity(Require(await actor.Post(Delivery + "/Confirm", finalDelivery), "confirm the partial-close delivery fixture"));
        var finalPost = new { finalDelivery.Id, finalDelivery.Revision, OperationId = Guid.NewGuid() };
        var finalPosted = Require(await actor.Post(Delivery + "/Post", finalPost), "post the partial-close delivery fixture");
        await Act(Order, "Close", order, expectedState: 3);
        await OrderProgress(order, "1.000000", "0.000000", "3.000000", "3.000000", "close preserves delivered quantity and releases only the remainder");
        var closedReplay = await actor.Post(Delivery + "/Post", finalPost);
        Check("authorized exact Post remains readable after order close", Replayed(closedReplay, finalPosted), closedReplay);

        await PermissionsExcept("Post");
        await Deny(actor, Delivery + "/Post", post, "AccessDenied", "retrying after Post permission revocation in the same session");
        await PermissionsExcept("Reverse");
        await Deny(actor, Delivery + "/Reverse", reverse, "AccessDenied", "retrying after Reverse permission revocation in the same session");
        await PermissionsExcept(null);
        Require(await admin.Post(Grants + "/Delete", new { EntityId = grant }), "revoke the assigned grant");
        await AssertRows(actor, Order, new { }, []);
        await AssertRows(actor, Delivery, new { }, []);
        await Deny(actor, Order + "/Retrieve", new { order.Id }, "DocumentUnavailable", "in the same session after grant revocation");
        await Deny(actor, Delivery + "/Retrieve", new { delivery.Id }, "DocumentUnavailable", "in the same session after grant revocation");
        await Deny(actor, Delivery + "/Post", post, "WarehouseScopeDenied", "retrying in the same session after grant revocation");
        await Deny(actor, Delivery + "/Reverse", reverse, "WarehouseScopeDenied", "retrying in the same session after grant revocation");

        await using var observer = new SqlConnection(connectionString);
        await observer.OpenAsync(token);
        await using var proof = new SqlCommand("""
            SELECT CASE WHEN
                (SELECT COUNT(*) FROM dbo.InventoryOperation WHERE OperationId IN (@post, @reverse, @finalPost))=3
                AND NOT EXISTS (SELECT 1 FROM dbo.InventoryOperation WHERE OperationId=@wrongOperation)
                AND EXISTS (SELECT 1 FROM dbo.SalesOrder WHERE Id=@hiddenOrder AND State=2 AND Revision=2)
                AND EXISTS (SELECT 1 FROM dbo.InventoryDocument WHERE Id=@hiddenDelivery AND State=2 AND Revision=2 AND PostedOperationId IS NULL)
                AND EXISTS (SELECT 1 FROM dbo.InventoryBalance WHERE WarehouseId=@assigned AND ProductId=@product
                    AND OnHandQuantity=7 AND ReservedQuantity=0 AND InventoryValue=52.50)
                AND EXISTS (SELECT 1 FROM dbo.InventoryBalance WHERE WarehouseId=@other AND ProductId=@product
                    AND OnHandQuantity=5 AND ReservedQuantity=3 AND InventoryValue=37.50)
                AND EXISTS (SELECT 1 FROM dbo.InventoryLedger AS original JOIN dbo.InventoryLedger AS compensation ON compensation.ReversesLedgerId=original.Id
                    WHERE original.OperationId=@post AND compensation.OperationId=@reverse AND original.QuantityDelta=-2 AND original.ValueDelta=-15
                        AND compensation.QuantityDelta=2 AND compensation.ValueDelta=15)
                THEN 1 ELSE 0 END;
            """, observer);
        proof.Parameters.AddWithValue("@post", post.OperationId);
        proof.Parameters.AddWithValue("@reverse", reverse.OperationId);
        proof.Parameters.AddWithValue("@finalPost", finalPost.OperationId);
        proof.Parameters.AddWithValue("@wrongOperation", wrongOperation);
        proof.Parameters.AddWithValue("@hiddenOrder", hiddenOrder.Id);
        proof.Parameters.AddWithValue("@hiddenDelivery", hiddenDelivery.Id);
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
            await Deny(actor, path, body, "AccessDenied", "while holding all sales permissions except " + action);
            await PermissionsExcept(null);
            var result = await actor.Post(path, body);
            Check(path + " succeeds with the required permission and warehouse grant", result.Success &&
                result.Value.GetProperty("State").GetInt32() == expectedState, result);
            return result;
        }

        async Task SeedStock(int warehouseId, string quantity)
        {
            var source = Identity(Require(await admin.Post(PurchaseOrder + "/Create", new
            {
                WarehouseId = warehouseId, VendorId = vendor, OrderDate = "2026-12-07",
                Lines = new[] { new { LineId = "1", ProductId = product, UnitMeasureId = unit, Quantity = quantity, UnitPrice = "7.50" } }
            }), "create the inventory setup purchase order"));
            Require(await admin.Post(PurchaseOrder + "/Confirm", source), "confirm the inventory setup purchase order");
            var receipt = Identity(Require(await admin.Post(PurchaseReceipt + "/Create", new
            {
                PurchaseOrderId = source.Id, DocumentDate = "2026-12-07",
                Lines = new[] { new { LineId = "1", PurchaseOrderLineId = "1", UnitMeasureId = unit, Quantity = quantity } }
            }), "create the inventory setup receipt"));
            receipt = Identity(Require(await admin.Post(PurchaseReceipt + "/Confirm", receipt), "confirm the inventory setup receipt"));
            Require(await admin.Post(PurchaseReceipt + "/Post", new { receipt.Id, receipt.Revision, OperationId = Guid.NewGuid() }),
                "post the inventory setup receipt");
        }

        async Task OrderProgress(DocumentIdentity id, string delivered, string reserved, string released, string unfulfilled, string label)
        {
            var result = Require(await actor.Post(Order + "/Retrieve", new { id.Id }), "read the current sales order progress");
            var line = result.Value.GetProperty("Lines")[0];
            Check(label, line.GetProperty("DeliveredQuantity").GetString() == delivered &&
                line.GetProperty("ReservedQuantity").GetString() == reserved && line.GetProperty("ReleasedQuantity").GetString() == released &&
                line.GetProperty("UnfulfilledQuantity").GetString() == unfulfilled, result);
        }

        object OrderDraft(int warehouse, DocumentIdentity? id = null, string quantity = "3") => new
        {
            Id = id?.Id, Revision = id?.Revision, WarehouseId = warehouse, CustomerId = customer, OrderDate = "2026-12-07", TaxId = tax,
            Lines = new[] { new { LineId = "1", ProductId = product, UnitMeasureId = unit, Quantity = quantity, UnitPrice = "37.25" } }
        };

        object DeliveryDraft(string orderId, DocumentIdentity? id = null, string quantity = "1") => new
        {
            Id = id?.Id, Revision = id?.Revision, SalesOrderId = orderId, DocumentDate = "2026-12-07",
            Lines = new[] { new { LineId = "1", SalesOrderLineId = "1", UnitMeasureId = unit, Quantity = quantity } }
        };
    }

    private static bool Replayed(Reply replay, Reply original) => replay.Success &&
        replay.Value.GetProperty("Replayed").GetBoolean() && Identity(replay) == Identity(original) &&
        replay.Value.GetProperty("State").GetInt32() == original.Value.GetProperty("State").GetInt32() &&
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
        Console.WriteLine("PASS 03B-SEC-01 " + label);
    }

    private static FixtureFailure Failure(string label, Reply? result) => new(
        $"FAIL 03B-SEC-01 {label}{(result is null ? "" : $" (HTTP {(int)result.Status}, code {result.SafeErrorCode})")}");

    private sealed record DocumentIdentity(string Id, string Revision);
}
