internal static class AdjustmentSecurityMatrix
{
    private const string Path = "Adjustments/StockAdjustment";
    private const string Grant = "WarehouseSecurity/UserWarehouseGrant";
    private const string Date = "2026-12-07";
    private static readonly string[] Permissions = ["View", "Create", "Update", "Confirm", "Cancel", "Post", "Reverse", "Export"];

    internal static async Task Run(Session admin, Session actor, int adminId, int actorId)
    {
        var grants = Require(await admin.Post(Grant + "/List", new { }), "list administrator warehouse grants");
        if (!grants.Value.GetProperty("Entities").EnumerateArray().Any(row => row.GetProperty("UserId").GetInt32() == adminId &&
                row.GetProperty("AllWarehouses").GetBoolean()))
            await Create(Grant, new { UserId = adminId, AllWarehouses = true });
        int first = await Create("MasterData/Warehouse", new { Name = "04B HTTP first warehouse" });
        int second = await Create("MasterData/Warehouse", new { Name = "04B HTTP second warehouse" });
        int other = await Create("MasterData/Warehouse", new { Name = "04B HTTP hidden warehouse" });
        await Create(Grant, new { UserId = actorId, WarehouseId = first, AllWarehouses = false });
        int unit = await Create("MasterData/UnitMeasure", new { Name = "04B HTTP base unit" });
        int group = await Create("MasterData/ProductGroup", new { Name = "04B HTTP products" });
        int product = await Create("MasterData/Product", new
        {
            Name = "04B HTTP part", BaseUnitMeasureId = unit, ProductGroupId = group, UnitPriceText = "0", Physical = true
        });

        await SetPermissions();
        var hidden = Identity(Require(await admin.Post(Path + "/Create", Draft(first, other)), "create mixed-scope draft"));
        await Deny("Create", Draft(first, second), "WarehouseScopeDenied");
        await Deny("Retrieve", new { hidden.Id }, "WarehouseScopeDenied");
        Check("list hides the entire draft with one unauthorized warehouse", (await List()).Length == 0);
        var grantId = await Create(Grant, new { UserId = actorId, WarehouseId = second, AllWarehouses = false });

        await SetPermissions("Create");
        await Deny("Create", Draft(first, second), "AccessDenied");
        await SetPermissions();
        var draft = Identity(Require(await actor.Post(Path + "/Create", Draft(first, second)), "create permitted two-warehouse adjustment"));
        Check("authorized List returns exactly the two-warehouse adjustment", (await List()).SequenceEqual([draft.Id]));
        await Deny("Update", Draft(first, other, draft), "WarehouseScopeDenied");
        await Deny("Update", Draft(first, second, hidden), "WarehouseScopeDenied");
        draft = Identity(Require(await actor.Post(Path + "/Update", Draft(first, second, draft)), "update permitted mixed warehouse draft"));
        await SetPermissions("Confirm");
        await Deny("Confirm", draft, "AccessDenied");
        await SetPermissions();
        var confirmed = Identity(Require(await actor.Post(Path + "/Confirm", draft), "confirm permitted adjustment"));
        var post = new { confirmed.Id, confirmed.Revision, OperationId = Guid.NewGuid() };
        await SetPermissions("Post");
        await Deny("Post", post, "AccessDenied");
        await Deny("InspectPost", post, "AccessDenied");
        await SetPermissions();
        var posted = Identity(Require(await actor.Post(Path + "/Post", post), "post permitted adjustment"));
        var detail = Require(await actor.Post(Path + "/Retrieve", new { posted.Id }), "retrieve exact stock costs and audit");
        Check("retrieve returns exact receipt ledger values and persisted audit", detail.Value.GetProperty("Audit").GetArrayLength() == 4 &&
            detail.Value.GetProperty("Lines").EnumerateArray().Select(line => line.GetProperty("PostedValue").GetString())
                .Order().SequenceEqual(new[] { "0.000000", "3.750000" }));
        await DocumentPrintMatrix.Printed(actor, "StockAdjustment", posted.Id,
            "Positive adjustment", "04B HTTP first warehouse", "04B HTTP second warehouse", "Count verified", "3.750000");
        await DocumentPrintMatrix.Unavailable(actor, "StockAdjustment", hidden.Id, "with a mixed-scope document");

        Require(await admin.Post(Grant + "/Delete", new { EntityId = grantId }), "revoke second warehouse during existing session");
        await DocumentPrintMatrix.Unavailable(actor, "StockAdjustment", posted.Id, "after same-session partial scope revocation");
        await Deny("Post", post, "WarehouseScopeDenied");
        await Deny("InspectPost", post, "WarehouseScopeDenied");
        await Deny("Retrieve", new { posted.Id }, "WarehouseScopeDenied");
        var reverse = new { posted.Id, posted.Revision, OperationId = Guid.NewGuid(), Reason = "Correct authorized adjustment" };
        await Deny("Reverse", reverse, "WarehouseScopeDenied");
        await Deny("InspectReverse", reverse, "WarehouseScopeDenied");
        Check("same-session revocation removes the entire adjustment from the list", (await List()).Length == 0);
        await Create(Grant, new { UserId = actorId, WarehouseId = second, AllWarehouses = false });
        await SetPermissions("Reverse");
        await Deny("Reverse", reverse, "AccessDenied");
        await Deny("InspectReverse", reverse, "AccessDenied");
        await SetPermissions();
        Check("authorized Reverse compensates the complete adjustment", Require(await actor.Post(Path + "/Reverse", reverse),
            "reverse permitted adjustment").Value.GetProperty("State").GetInt32() == 5);
        var replay = Require(await actor.Post(Path + "/Post", post), "retry original adjustment post after reversal");
        Check("exact post replay returns the historic revision", replay.Value.GetProperty("Replayed").GetBoolean() && Identity(replay) == posted);

        var scrap = Identity(Require(await actor.Post(Path + "/Create", Scrap(first)), "create permitted scrap draft"));
        scrap = Identity(Require(await actor.Post(Path + "/Update", Scrap(second, scrap)), "replace scrap header warehouse"));
        var moved = Require(await actor.Post(Path + "/Retrieve", new { scrap.Id }), "retrieve updated scrap warehouse");
        await DocumentPrintMatrix.Printed(actor, "StockAdjustment", scrap.Id, "Scrap", "04B HTTP second warehouse", "1.000000");
        Check("new scrap header propagates to all lines", moved.Value.GetProperty("Entity").GetProperty("ScrapWarehouseId").GetInt32() == second &&
            moved.Value.GetProperty("Lines")[0].GetProperty("WarehouseId").GetInt32() == second);
        await SetPermissions("Cancel");
        await Deny("Cancel", scrap, "AccessDenied");
        await SetPermissions();
        Check("authorized Cancel ends the scrap draft", Require(await actor.Post(Path + "/Cancel", scrap),
            "cancel permitted scrap draft").Value.GetProperty("State").GetInt32() == 4);
        var negative = Identity(Require(await actor.Post(Path + "/Create", new
        {
            Kind = 2, DocumentDate = Date,
            Lines = new[] { new { WarehouseId = first, ProductId = product, UnitMeasureId = unit, Quantity = "0.5" } }
        }), "create negative adjustment print fixture"));
        await DocumentPrintMatrix.Printed(actor, "StockAdjustment", negative.Id,
            "Negative adjustment", "04B HTTP first warehouse", "0.500000");

        object Draft(int left, int right, DocumentIdentity? document = null) => new
        {
            Id = document?.Id, Revision = document?.Revision, Kind = 1, DocumentDate = Date, Reason = "  Count verified  ",
            Lines = new[]
            {
                new { WarehouseId = left, ProductId = product, UnitMeasureId = unit, Quantity = "1.5", BaseUnitCost = "2.5" },
                new { WarehouseId = right, ProductId = product, UnitMeasureId = unit, Quantity = "1", BaseUnitCost = "0" }
            }
        };

        object Scrap(int location, DocumentIdentity? document = null) => new
        {
            Id = document?.Id, Revision = document?.Revision, Kind = 3, DocumentDate = Date, ScrapWarehouseId = location,
            Lines = new[] { new { ProductId = product, UnitMeasureId = unit, Quantity = "1" } }
        };

        async Task<int> Create(string path, object entity) => Require(await admin.Post(path + "/Create", new { Entity = entity }),
            "create " + path).Value.GetProperty("EntityId").GetInt32();

        async Task SetPermissions(string? except = null) => Require(await admin.Post("Administration/UserPermission/Update", new
        {
            UserId = actorId, Permissions = Permissions.Where(permission => permission != except)
                .Select(permission => new { PermissionKey = "Warehouse:" + permission, Granted = true }).ToArray()
        }), "set adjustment permissions");

        async Task<string[]> List() => Require(await actor.Post(Path + "/List", new { }), "list scoped adjustments")
            .Value.GetProperty("Entities").EnumerateArray().Select(row => row.GetProperty("Id").GetString()!).ToArray();

        async Task Deny(string operation, object request, string expected)
        {
            var reply = await actor.Post(Path + "/" + operation, request);
            Check($"{operation} denied with {expected} (actual {reply.ErrorCode})", reply.ErrorCode == expected);
        }
    }

    private static DocumentIdentity Identity(Reply reply) => new(reply.Value.GetProperty("Id").GetString()!,
        reply.Value.GetProperty("Revision").GetString()!);

    private static Reply Require(Reply reply, string action) => reply.Success ? reply :
        throw new InvalidOperationException($"FAIL 04B-SEC-01 {action}: {reply.ErrorCode} {reply.Value}");

    private static void Check(string assertion, bool passed)
    {
        if (!passed)
            throw new InvalidOperationException("FAIL 04B-SEC-01 " + assertion);
        Console.WriteLine("PASS 04B-SEC-01 " + assertion);
    }

    private sealed record DocumentIdentity(string Id, string Revision);
}
