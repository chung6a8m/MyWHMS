internal static class TransferSecurityMatrix
{
    private const string Transfer = "Transfers/WarehouseTransfer";
    private const string Grant = "WarehouseSecurity/UserWarehouseGrant";
    private const string Purchase = "Purchasing/PurchaseOrder";
    private const string Receipt = "Purchasing/PurchaseReceipt";
    private const string Reason = "Correct the transfer receipt";
    private const string Date = "2026-12-07";
    private static readonly string[] Permissions = ["View", "Create", "Update", "Confirm", "Cancel", "Post", "Reverse", "Export"];

    internal static async Task Run(Session admin, Session actor, int adminId, int actorId)
    {
        var grants = Require(await admin.Post(Grant + "/List", new { }), "list administrator scope");
        if (!grants.Value.GetProperty("Entities").EnumerateArray().Any(row =>
            row.GetProperty("UserId").GetInt32() == adminId && row.GetProperty("AllWarehouses").GetBoolean()))
            await Create(admin, Grant, new { UserId = adminId, AllWarehouses = true });

        int source = await Create(admin, "MasterData/Warehouse", new { Name = "04A HTTP source" });
        int destination = await Create(admin, "MasterData/Warehouse", new { Name = "04A HTTP destination" });
        int other = await Create(admin, "MasterData/Warehouse", new { Name = "04A HTTP hidden" });
        await Create(admin, Grant, new { UserId = actorId, WarehouseId = source, AllWarehouses = false });
        int unit = await Create(admin, "MasterData/UnitMeasure", new { Name = "04A HTTP each" });
        int group = await Create(admin, "MasterData/ProductGroup", new { Name = "04A HTTP group" });
        int product = await Create(admin, "MasterData/Product", new
        {
            Name = "04A HTTP product", BaseUnitMeasureId = unit, ProductGroupId = group, UnitPriceText = "7.75", Physical = true
        });
        int vendorGroup = await Create(admin, "MasterData/VendorGroup", new { Name = "04A HTTP vendors" });
        int vendorCategory = await Create(admin, "MasterData/VendorCategory", new { Name = "04A HTTP vendor category" });
        int vendor = await Create(admin, "MasterData/Vendor", new
        {
            Name = "04A HTTP vendor", VendorGroupId = vendorGroup, VendorCategoryId = vendorCategory,
            Street = "Acceptance street", City = "City", State = "Province", ZipCode = "00000", Country = "VN",
            PhoneNumber = "0123456789", EmailAddress = "transfer-vendor@example.test"
        });
        var purchase = Identity(Require(await admin.Post(Purchase + "/Create", new
        {
            WarehouseId = source, VendorId = vendor, OrderDate = Date,
            Lines = new[] { new { LineId = "1", ProductId = product, UnitMeasureId = unit, Quantity = "2", UnitPrice = "7.75" } }
        }), "create stock setup purchase"));
        Require(await admin.Post(Purchase + "/Confirm", purchase), "confirm stock setup purchase");
        var purchaseReceipt = Identity(Require(await admin.Post(Receipt + "/Create", new
        {
            PurchaseOrderId = purchase.Id, DocumentDate = Date,
            Lines = new[] { new { LineId = "1", PurchaseOrderLineId = "1", UnitMeasureId = unit, Quantity = "2" } }
        }), "create stock setup receipt"));
        purchaseReceipt = Identity(Require(await admin.Post(Receipt + "/Confirm", purchaseReceipt), "confirm stock setup receipt"));
        Require(await admin.Post(Receipt + "/Post", new { purchaseReceipt.Id, purchaseReceipt.Revision, OperationId = Guid.NewGuid() }),
            "post stock setup receipt");

        await GrantActions();
        var hidden = Identity(Require(await admin.Post(Transfer + "/Create", Draft(source, other)), "create hidden transfer"));
        var opposite = Identity(Require(await admin.Post(Transfer + "/Create", Draft(other, source)), "create other-source transfer"));
        await Deny("Create", Draft(source, destination), "WarehouseScopeDenied", "source-only scope");
        await Deny("Create", Draft(destination, source), "WarehouseScopeDenied", "destination-only scope");
        await Deny("Retrieve", new { hidden.Id }, "WarehouseScopeDenied", "source-only scope");
        await Deny("Retrieve", new { opposite.Id }, "WarehouseScopeDenied", "destination-only scope");
        await DocumentPrintMatrix.Unavailable(actor, "TransferDispatch", hidden.Id, "with source-only scope");
        await DocumentPrintMatrix.Unavailable(actor, "TransferDispatch", opposite.Id, "with destination-only scope");
        Check("both one-sided routes are filtered from List", (await ListIds()).Length == 0);

        var destinationGrant = await Create(admin, Grant, new { UserId = actorId, WarehouseId = destination, AllWarehouses = false });
        await GrantActions("View");
        await Deny("List", new { }, "AccessDenied", "both scopes without View");
        await GrantActions("Create");
        await Deny("Create", Draft(source, destination), "AccessDenied", "both scopes without Create");
        await GrantActions();
        var draft = Identity(Require(await actor.Post(Transfer + "/Create", Draft(source, destination)), "create with both scopes"));
        Check("List shows the visible identity only", (await ListIds()).SequenceEqual([draft.Id]));
        await Deny("Update", Draft(source, other, draft), "WarehouseScopeDenied", "moving a visible draft to a hidden destination");
        await Deny("Update", Draft(source, destination, opposite), "WarehouseScopeDenied", "moving a hidden draft to a visible route");
        await GrantActions("Confirm");
        await Deny("Confirm", draft, "AccessDenied", "both scopes without Confirm");
        await GrantActions();
        var confirmed = Identity(Require(await actor.Post(Transfer + "/Confirm", draft), "confirm with both scopes"));
        var dispatch = new { confirmed.Id, confirmed.Revision, OperationId = Guid.NewGuid() };
        await GrantActions("Post");
        await Deny("Dispatch", dispatch, "AccessDenied", "both scopes without Post");
        await Deny("InspectDispatch", dispatch, "AccessDenied", "both scopes without Post");
        await GrantActions();
        var dispatched = Identity(Require(await actor.Post(Transfer + "/Dispatch", dispatch), "dispatch with both scopes"));
        var details = Require(await actor.Post(Transfer + "/Retrieve", new { dispatched.Id }), "retrieve dispatched transfer");
        var line = details.Value.GetProperty("Lines")[0];
        Check("authenticated detail carries exact transit quantity and value", line.GetProperty("TransitQuantity").GetString() == "1.000000"
            && line.GetProperty("TransitValue").GetString() == "7.750000");
        await DocumentPrintMatrix.Printed(actor, "TransferDispatch", dispatched.Id,
            "Transfer dispatch", "04A HTTP source", "04A HTTP destination", "7.750000");
        await DocumentPrintMatrix.Unavailable(actor, "TransferReceipt", dispatched.Id, "before receipt");

        Require(await admin.Post(Grant + "/Delete", new { EntityId = destinationGrant }), "revoke destination grant on existing session");
        await DocumentPrintMatrix.Unavailable(actor, "TransferDispatch", dispatched.Id, "after same-session destination revocation");
        await Deny("Dispatch", dispatch, "WarehouseScopeDenied", "same-session revocation of destination scope on replay");
        await Deny("InspectDispatch", dispatch, "WarehouseScopeDenied", "same-session revocation on operation inspection");
        await Deny("Retrieve", new { dispatched.Id }, "WarehouseScopeDenied", "same-session revocation on details");
        Check("same-session revocation removes the transfer from List", (await ListIds()).Length == 0);
        var receive = new { dispatched.Id, dispatched.Revision, OperationId = Guid.NewGuid(), ReceiptDate = Date };
        await Deny("Receive", receive, "WarehouseScopeDenied", "same-session revocation before receiving");
        destinationGrant = await Create(admin, Grant, new { UserId = actorId, WarehouseId = destination, AllWarehouses = false });
        var received = Identity(Require(await actor.Post(Transfer + "/Receive", receive), "receive with both scopes restored"));
        await DocumentPrintMatrix.Printable(actor, "TransferReceipt", received.Id, received.Revision,
            "Transfer receipt", "04A HTTP source", "04A HTTP destination", "7.750000");
        await DocumentPrintMatrix.Unavailable(actor, "TransferReceipt", received.Id, "with an earlier revision", dispatched.Revision);
        var reverse = new { received.Id, received.Revision, OperationId = Guid.NewGuid(), Reason };
        await GrantActions("Reverse");
        await Deny("ReverseReceipt", reverse, "AccessDenied", "both scopes without Reverse");
        await Deny("InspectReverseReceipt", reverse, "AccessDenied", "both scopes without Reverse");
        await GrantActions();
        var reversed = Identity(Require(await actor.Post(Transfer + "/ReverseReceipt", reverse), "reverse receipt with both scopes"));
        await CheckReceiptHistory((received.Revision, true));
        await DocumentPrintMatrix.Printable(actor, "TransferReceipt", received.Id, received.Revision, "Reversed",
            "12/7/2026", "7.750000", "Original posting shown for reference. Its stock effects have been reversed.");
        var replacement = Identity(Require(await actor.Post(Transfer + "/Receive", new
        {
            reversed.Id, reversed.Revision, OperationId = Guid.NewGuid(), ReceiptDate = Date
        }), "receive again on the same document date"));
        await CheckReceiptHistory((replacement.Revision, false), (received.Revision, true));
        await DocumentPrintMatrix.Printable(actor, "TransferReceipt", replacement.Id, replacement.Revision,
            "Posted", "12/7/2026", "7.750000", "Receipt revision");
        await DocumentPrintMatrix.Printable(actor, "TransferReceipt", received.Id, received.Revision,
            "Reversed", "12/7/2026", "7.750000", "Receipt revision");
        await GrantActions("Export");
        var viewOnly = Require(await actor.Post(Transfer + "/Retrieve", new { draft.Id }), "retrieve as an operator without Export");
        Check("F25-01 View alone keeps transfer detail available without exposing printable receipt history",
            !viewOnly.Value.TryGetProperty("ReceiptHistory", out var history) || history.GetArrayLength() == 0);
        await DocumentPrintMatrix.PermissionDenied(actor, "TransferReceipt", received.Id, "Export", received.Revision);
        await GrantActions("View");
        await Deny("Retrieve", new { draft.Id }, "AccessDenied", "Export and both warehouse grants without View");
        await DocumentPrintMatrix.PermissionDenied(actor, "TransferReceipt", received.Id, "View", received.Revision);
        await GrantActions();
        reversed = Identity(Require(await actor.Post(Transfer + "/ReverseReceipt", new
        {
            replacement.Id, replacement.Revision, OperationId = Guid.NewGuid(), Reason
        }), "reverse the replacement receipt"));
        await CheckReceiptHistory((replacement.Revision, true), (received.Revision, true));
        var terminal = Require(await actor.Post(Transfer + "/ReverseDispatch", new
        {
            reversed.Id, reversed.Revision, OperationId = Guid.NewGuid(), Reason
        }), "reverse dispatch after receipt reversal");
        Check("both reversals return the transfer to the terminal reversed state", terminal.Value.GetProperty("State").GetInt32() == 6);
        var retry = Require(await actor.Post(Transfer + "/Receive", receive), "authorized exact retry after reversal");
        Check("exact historical retry preserves original receipt revision", Identity(retry) == received && retry.Value.GetProperty("Replayed").GetBoolean());
        Require(await admin.Post(Grant + "/Delete", new { EntityId = destinationGrant }), "revoke scope before reading historical receipts");
        await Deny("Retrieve", new { draft.Id }, "WarehouseScopeDenied", "historical receipt discovery after destination grant revocation");
        await DocumentPrintMatrix.Unavailable(actor, "TransferReceipt", received.Id,
            "for a historical receipt after same-session destination revocation", received.Revision);

        async Task CheckReceiptHistory(params (string Revision, bool Reversed)[] expected)
        {
            var detail = Require(await actor.Post(Transfer + "/Retrieve", new { draft.Id }), "retrieve printable receipt history");
            const string assertion = "F25-01 transfer detail lists recorded receipt date, status and committed revision in newest-first order";
            var actual = detail.Value.TryGetProperty("ReceiptHistory", out var rows)
                ? rows.EnumerateArray().Select(row => (row.GetProperty("Revision").GetString(),
                    row.GetProperty("Reversed").GetBoolean(), row.GetProperty("DocumentDate").GetString())).ToArray()
                : [];
            if (!actual.SequenceEqual(expected.Select(row => ((string?)row.Revision, row.Reversed, (string?)Date))))
                throw new FixtureFailure("FAIL " + assertion);
            Console.WriteLine("PASS " + assertion);
        }

        async Task GrantActions(string? except = null) => Require(await admin.Post("Administration/UserPermission/Update", new
        {
            UserId = actorId,
            Permissions = Permissions.Where(permission => permission != except)
                .Select(permission => new { PermissionKey = "Warehouse:" + permission, Granted = true }).ToArray()
        }), "set transfer fixture permissions");

        async Task<string[]> ListIds() => Require(await actor.Post(Transfer + "/List", new { }), "list scoped routes")
            .Value.GetProperty("Entities").EnumerateArray().Select(row => row.GetProperty("Id").GetString()!).ToArray();

        async Task Deny(string action, object body, string code, string scenario)
        {
            var reply = await actor.Post(Transfer + "/" + action, body);
            Check($"{action} denies {scenario} with {code} (actual {reply.ErrorCode})", reply.ErrorCode == code);
        }

        object Draft(int from, int to, DocumentIdentity? identity = null) => new
        {
            Id = identity?.Id, Revision = identity?.Revision, SourceWarehouseId = from, DestinationWarehouseId = to, DocumentDate = Date,
            Lines = new[] { new { ProductId = product, UnitMeasureId = unit, Quantity = "1" } }
        };
    }

    private static DocumentIdentity Identity(Reply reply) => new(reply.Value.GetProperty("Id").GetString()!,
        reply.Value.GetProperty("Revision").GetString()!);

    private static async Task<int> Create(Session admin, string path, object entity) =>
        Require(await admin.Post(path + "/Create", new { Entity = entity }), "create " + path).Value.GetProperty("EntityId").GetInt32();

    private static Reply Require(Reply reply, string message) => reply.Success ? reply :
        throw new InvalidOperationException($"FAIL 04A-SEC-01 {message}: {reply.ErrorCode} {reply.Value}");

    private static void Check(string message, bool passed)
    {
        if (!passed)
            throw new InvalidOperationException("FAIL 04A-SEC-01 " + message);
        Console.WriteLine("PASS 04A-SEC-01 " + message);
    }

    private sealed record DocumentIdentity(string Id, string Revision);
}
