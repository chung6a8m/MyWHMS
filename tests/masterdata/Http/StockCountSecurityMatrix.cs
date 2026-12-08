internal static class StockCountSecurityMatrix
{
    private const string Path = "StockCounts/StockCount";
    private const string Grant = "WarehouseSecurity/UserWarehouseGrant";
    private static readonly string[] Permissions = ["View", "Create", "Update", "Confirm", "Cancel", "Post", "Reverse", "Export"];

    internal static async Task Run(Session admin, Session actor, int adminId, int actorId)
    {
        var grants = Require(await admin.Post(Grant + "/List", new { }), "list administrator scope");
        if (!grants.Value.GetProperty("Entities").EnumerateArray().Any(row => row.GetProperty("UserId").GetInt32() == adminId &&
                row.GetProperty("AllWarehouses").GetBoolean()))
            await Create(Grant, new { UserId = adminId, AllWarehouses = true });

        int warehouse = await Create("MasterData/Warehouse", new { Name = "04C HTTP visible location" });
        int hiddenWarehouse = await Create("MasterData/Warehouse", new { Name = "04C HTTP hidden location" });
        int grant = await Create(Grant, new { UserId = actorId, WarehouseId = warehouse, AllWarehouses = false });
        int unit = await Create("MasterData/UnitMeasure", new { Name = "04C HTTP base measure" });
        int replacementUnit = await Create("MasterData/UnitMeasure", new { Name = "04C HTTP replacement measure" });
        int group = await Create("MasterData/ProductGroup", new { Name = "04C HTTP physical items" });
        int item = await Create("MasterData/Product", new
        {
            Name = "04C HTTP physical product", BaseUnitMeasureId = unit, ProductGroupId = group, UnitPriceText = "0", Physical = true
        });

        await SetPermissions();
        var hidden = Identity(Require(await admin.Post(Path + "/Create", Draft(hiddenWarehouse)), "create hidden count"));
        await Deny("Create", Draft(hiddenWarehouse), "WarehouseScopeDenied");
        await Deny("Retrieve", new { hidden.Id }, "WarehouseScopeDenied");
        Check("list filters a count outside the caller's warehouse", (await List()).Length == 0);
        await SetPermissions("Create");
        await Deny("Create", Draft(warehouse), "AccessDenied");
        await SetPermissions();

        var draft = Identity(Require(await actor.Post(Path + "/Create", Draft(warehouse)), "create visible explicit-zero count"));
        Check("list returns only the visible count", (await List()).SequenceEqual([draft.Id]));
        await Deny("Update", Draft(hiddenWarehouse, draft), "WarehouseScopeDenied");
        await Deny("Update", Draft(warehouse, hidden), "WarehouseScopeDenied");
        draft = Identity(Require(await actor.Post(Path + "/Update", Draft(warehouse, draft)), "update an authorized draft"));
        await SetPermissions("Confirm");
        await Deny("Confirm", draft, "AccessDenied");
        await SetPermissions();
        var confirmed = Identity(Require(await actor.Post(Path + "/Confirm", draft), "capture explicit zero"));
        var changedUnit = await admin.Post("MasterData/Product/Update", new
        {
            EntityId = item, Entity = new { BaseUnitMeasureId = replacementUnit }
        });
        Check("active count snapshot protects the product base unit even before inventory history",
            changedUnit.ErrorCode == "InventoryBaseUnitLocked");
        var stock = Require(await actor.Post(Path + "/Retrieve", new { confirmed.Id }), "retrieve frozen zero count");
        var line = stock.Value.GetProperty("Lines")[0];
        Check("zero count, zero book quantity and zero variance remain exact strings", new[] { "CountedBaseQuantity", "SystemQuantity", "VarianceQuantity" }
            .All(field => line.GetProperty(field).GetString() == "0.000000"));

        var request = new { confirmed.Id, confirmed.Revision, OperationId = Guid.NewGuid() };
        await SetPermissions("Post");
        await Deny("Post", request, "AccessDenied");
        await Deny("InspectPost", request, "AccessDenied");
        await SetPermissions();
        var posted = Identity(Require(await actor.Post(Path + "/Post", request), "post matched count"));
        await DocumentPrintMatrix.Printed(actor, "StockCount", posted.Id,
            "Stock Count", "04C HTTP physical product", "0.000000", "This count posted with no stock movement.");
        await DocumentPrintMatrix.Unavailable(actor, "StockCount", hidden.Id, "outside warehouse scope");
        Require(await admin.Post(Grant + "/Delete", new { EntityId = grant }), "revoke warehouse in same session");
        await Deny("Post", request, "WarehouseScopeDenied");
        await Deny("InspectPost", request, "WarehouseScopeDenied");
        await Deny("Retrieve", new { posted.Id }, "WarehouseScopeDenied");
        Check("revocation removes the entire count from List", (await List()).Length == 0);
        var reverse = new { posted.Id, posted.Revision, OperationId = Guid.NewGuid(), Reason = "Correct the physical count" };
        await Deny("Reverse", reverse, "WarehouseScopeDenied");
        await Create(Grant, new { UserId = actorId, WarehouseId = warehouse, AllWarehouses = false });
        await Deny("Reverse", reverse, "StockCountNoVariance");
        var replay = Require(await actor.Post(Path + "/Post", request), "replay audit-only post");
        Check("exact post retry returns the same audited revision and observable receipt", replay.Value.GetProperty("Replayed").GetBoolean() &&
            Identity(replay) == posted && replay.Value.GetProperty("OperationId").GetGuid() == request.OperationId);
        Check("inspection recognizes durable audit-only command", Require(await actor.Post(Path + "/InspectPost", request), "inspect matched count")
            .Value.GetProperty("Outcome").GetString() == "Committed");

        object Draft(int location, IdentityResult? identity = null) => new
        {
            Id = identity?.Id, Revision = identity?.Revision, WarehouseId = location, DocumentDate = "2026-12-07",
            Lines = new[] { new { ProductId = item, UnitMeasureId = unit, CountedQuantity = "0" } }
        };

        async Task<int> Create(string route, object entity) => Require(await admin.Post(route + "/Create", new { Entity = entity }),
            "create " + route).Value.GetProperty("EntityId").GetInt32();

        async Task SetPermissions(string? except = null) => Require(await admin.Post("Administration/UserPermission/Update", new
        {
            UserId = actorId, Permissions = Permissions.Where(permission => permission != except)
                .Select(permission => new { PermissionKey = "Warehouse:" + permission, Granted = true }).ToArray()
        }), "set count permissions");

        async Task<string[]> List() => Require(await actor.Post(Path + "/List", new { }), "list scoped counts")
            .Value.GetProperty("Entities").EnumerateArray().Select(row => row.GetProperty("Id").GetString()!).ToArray();

        async Task Deny(string action, object body, string expected)
        {
            var reply = await actor.Post(Path + "/" + action, body);
            Check($"{action} denied with {expected} (actual {reply.ErrorCode})", reply.ErrorCode == expected);
        }
    }

    private static IdentityResult Identity(Reply reply) => new(reply.Value.GetProperty("Id").GetString()!,
        reply.Value.GetProperty("Revision").GetString()!);

    private static Reply Require(Reply reply, string action) => reply.Success ? reply :
        throw new InvalidOperationException($"FAIL 04C-SEC-01 {action}: {reply.ErrorCode} {reply.Value}");

    private static void Check(string assertion, bool passed)
    {
        if (!passed)
            throw new InvalidOperationException("FAIL 04C-SEC-01 " + assertion);
        Console.WriteLine("PASS 04C-SEC-01 " + assertion);
    }

    private sealed record IdentityResult(string Id, string Revision);
}
