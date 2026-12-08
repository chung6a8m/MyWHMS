using System.Net;
using System.Text.Json;

internal static class ReturnSecurityMatrix
{
    private const string Path = "Returns/CommercialReturn";
    private const string Grant = "WarehouseSecurity/UserWarehouseGrant";
    private const string PurchaseOrder = "Purchasing/PurchaseOrder";
    private const string Receipt = "Purchasing/PurchaseReceipt";
    private const string SalesOrder = "Sales/SalesOrder";
    private const string Delivery = "Sales/SalesDelivery";
    private const string PurchaseReturn = "PurchaseReturn";
    private const string SalesReturn = "SalesReturn";
    private const string MissingId = "9223372036854775807";
    private const string Date = "2026-12-07";
    private const string Reason = "Correct the linked return";
    private const string PrintProduct = "05R <i data-return-fixture>print product</i> & test";
    private static readonly string[] Permissions = ["View", "Create", "Update", "Confirm", "Cancel", "Post", "Reverse", "Export"];

    internal static async Task<BrowserFixture> Run(Session admin, Session actor, int adminId, int actorId)
    {
        var grants = Require(await admin.Post(Grant + "/List", new { }), "read administrator grants");
        if (!grants.GetProperty("Entities").EnumerateArray().Any(row => row.GetProperty("UserId").GetInt32() == adminId &&
            row.GetProperty("AllWarehouses").GetBoolean()))
            await Create(Grant, new { UserId = adminId, AllWarehouses = true });

        int warehouse = await Create("MasterData/Warehouse", new { Name = "05A visible warehouse" });
        int hiddenWarehouse = await Create("MasterData/Warehouse", new { Name = "05A hidden warehouse" });
        int grant = await Create(Grant, new { UserId = actorId, WarehouseId = warehouse, AllWarehouses = false });
        int unit = await Create("MasterData/UnitMeasure", new { Name = "05A each" });
        int alternate = await Create("MasterData/UnitMeasure", new { Name = "05A case" });
        int group = await Create("MasterData/ProductGroup", new { Name = "05A products" });
        int product = await Create("MasterData/Product", new
        {
            Name = "05A physical product", BaseUnitMeasureId = unit, ProductGroupId = group, UnitPriceText = "10", Physical = true
        });
        int conversion = await Create("MasterData/ProductUnitConversion", new { ProductId = product, UnitMeasureId = alternate, FactorText = "3" });
        int printProduct = await Create("MasterData/Product", new
        {
            Name = PrintProduct, BaseUnitMeasureId = unit, ProductGroupId = group, UnitPriceText = "7", Physical = true
        });
        await Create("MasterData/ProductUnitConversion", new { ProductId = printProduct, UnitMeasureId = alternate, FactorText = "2" });
        int vendorGroup = await Create("MasterData/VendorGroup", new { Name = "05A vendors" });
        int vendorCategory = await Create("MasterData/VendorCategory", new { Name = "05A vendor category" });
        int vendor = await Create("MasterData/Vendor", new
        {
            Name = "05A vendor", VendorGroupId = vendorGroup, VendorCategoryId = vendorCategory, Street = "Fixture Street",
            City = "Fixture City", State = "Fixture State", ZipCode = "01234", PhoneNumber = "0123456789", EmailAddress = "returns-vendor@example.test"
        });
        int customerGroup = await Create("MasterData/CustomerGroup", new { Name = "05A customers" });
        int customerCategory = await Create("MasterData/CustomerCategory", new { Name = "05A customer category" });
        int customer = await Create("MasterData/Customer", new
        {
            Name = "05A customer", CustomerGroupId = customerGroup, CustomerCategoryId = customerCategory, Street = "Fixture Street",
            City = "Fixture City", State = "Fixture State", ZipCode = "01234", PhoneNumber = "0123456789", EmailAddress = "returns-customer@example.test"
        });

        var purchase = await SeedReceipt(warehouse, "11");
        var hidden = await SeedReceipt(hiddenWarehouse, "22");
        var sale = await SeedDelivery();
        Require(await admin.Post("MasterData/ProductUnitConversion/Update", new
        {
            EntityId = conversion, Entity = new { FactorText = "4" }
        }), "change conversion after original purchase receipt posting");

        await SetPermissions();
        var hiddenDraft = Identity(Require(await admin.Post(Path + "/Create", Draft(hidden, alternate)), "create a hidden return"));
        await SetPermissions("View");
        await Deny("List", new { }, "AccessDenied");
        await Deny("Retrieve", new { hiddenDraft.Id }, "AccessDenied");
        await Deny("SourceList", new { Kind = PurchaseReturn }, "AccessDenied");
        await Deny("SourceLines", new { Kind = PurchaseReturn, SourceId = purchase.Id }, "AccessDenied");
        await SetPermissions();
        Check("list filters a return outside the caller's warehouse", (await List(Path + "/List", new { })).Length == 0);
        Check("source list is scoped before paging and supports searching", (await List(Path + "/SourceList",
            new { Kind = PurchaseReturn, ContainsText = purchase.Number, Take = 1 })).SequenceEqual([purchase.Id]));
        Check("search cannot disclose a hidden source", (await List(Path + "/SourceList",
            new { Kind = PurchaseReturn, ContainsText = hidden.Number })).Length == 0);
        await Deny("SourceLines", new { Kind = PurchaseReturn, SourceId = hidden.Id }, "InvalidSource");
        await Deny("SourceLines", new { Kind = SalesReturn, SourceId = purchase.Id }, "InvalidSource");
        await DenyUnavailable("Retrieve", hiddenDraft.Id, id => new { Id = id });
        await Deny("Create", Draft(hidden, alternate), "InvalidSource");
        await DenyUnavailable("Update", hiddenDraft.Id, id => Draft(hidden, alternate, hiddenDraft with { Id = id }));
        await DenyUnavailable("Confirm", hiddenDraft.Id, id => hiddenDraft with { Id = id });
        await DenyUnavailable("Cancel", hiddenDraft.Id, id => hiddenDraft with { Id = id });
        var hiddenOperationId = Guid.NewGuid();
        foreach (var action in new[] { "Post", "Reverse", "InspectPost", "InspectReverse" })
            await DenyUnavailable(action, hiddenDraft.Id,
                id => new { Id = id, hiddenDraft.Revision, OperationId = hiddenOperationId, Reason });

        await SetPermissions("Create");
        await Deny("Create", Draft(purchase, alternate), "AccessDenied");
        await SetPermissions();
        await Deny("Create", Draft(purchase with { Line = hidden.Line }, alternate), "InvalidLine");
        var draft = Identity(Require(await actor.Post(Path + "/Create", Draft(purchase, alternate)), "create scoped return against closed PO"));
        Check("list returns only the visible return", (await List(Path + "/List", new { })).SequenceEqual([draft.Id]));
        actor.SetCulture("vi-VN");
        var draftPrint = await Print(draft.Id);
        PrintCheck("saved draft shows its source and localized status without a posted-value column",
            draftPrint.Contains(purchase.Number) && draftPrint.Contains("Bản nháp") && !draftPrint.Contains("data-return-posted-value"));
        await PrintUnavailable("an out-of-scope return", hiddenDraft.Id, hidden.Number);
        await PrintUnavailable("a forged source ID", hidden.Id, hidden.Number);
        await PrintUnavailable("a malformed ID", "invalid", hidden.Number);
        await SetPermissions("Export");
        await PrintPermissionDenied(draft.Id, purchase.Number, "Export");
        await SetPermissions("View");
        await PrintPermissionDenied(draft.Id, purchase.Number, "View");
        await SetPermissions();
        await SetPermissions("Update");
        await Deny("Update", Draft(purchase, alternate, draft), "AccessDenied");
        await SetPermissions();
        draft = Identity(Require(await actor.Post(Path + "/Update", Draft(purchase, alternate, draft)), "edit scoped return"));
        var source = Require(await actor.Post(Path + "/SourceLines", new { Kind = PurchaseReturn, SourceId = purchase.Id, ReturnId = draft.Id }),
            "read exact source facts for scoped draft").GetProperty("Entities")[0];
        Check("source line retains the original conversion after the master conversion changes",
            source.GetProperty("Id").GetString() == purchase.Line && source.GetProperty("Factor").GetString() == "3.000000000");
        await SetPermissions("Confirm");
        await Deny("Confirm", draft, "AccessDenied");
        await SetPermissions();
        var confirmed = Identity(Require(await actor.Post(Path + "/Confirm", draft), "confirm the scoped return"));
        await SetPermissions("Cancel");
        await Deny("Cancel", confirmed, "AccessDenied");
        await SetPermissions("Post");
        var post = new { confirmed.Id, confirmed.Revision, OperationId = Guid.NewGuid() };
        await Deny("Post", post, "AccessDenied");
        await Deny("InspectPost", post, "AccessDenied");
        await SetPermissions();
        var posted = Identity(Require(await actor.Post(Path + "/Post", post), "post scoped purchase return"));
        var detail = Require(await actor.Post(Path + "/Retrieve", new { posted.Id }), "read authorized return");
        Check("return quantity and signed value from the linked receipt use exact decimal transport",
            detail.GetProperty("Lines")[0].GetProperty("BaseQuantity").GetString() == "1.500000" &&
            detail.GetProperty("Lines")[0].GetProperty("ValueDelta").GetString() == "-15.000000");
        var viPrint = await Print(posted.Id);
        PrintCheck("Vietnamese print preserves the original signed value, frozen alternate quantity and base quantity",
            viPrint.Contains("Đã ghi sổ") && viPrint.Contains("-15,000000") && viPrint.Contains("0,500000") &&
            viPrint.Contains("1,500000") && viPrint.Contains("05A case") && viPrint.Contains("05A each") && viPrint.Contains(purchase.Number));
        actor.SetCulture("en-US");
        var enPrint = await Print(posted.Id);
        PrintCheck("English direct print preserves the same exact quantity and amount with localized labels",
            enPrint.Contains("Posted value change") && enPrint.Contains("-15.000000") && enPrint.Contains("0.500000") &&
            enPrint.Contains("1.500000") && enPrint.Contains(purchase.Number));
        Check("posting inspection recognizes the committed command", Require(await actor.Post(Path + "/InspectPost", post),
            "inspect authorized post").GetProperty("Outcome").GetString() == "Committed");

        var reverse = new { posted.Id, posted.Revision, OperationId = Guid.NewGuid(), Reason };
        await SetPermissions("Reverse");
        await Deny("Reverse", reverse, "AccessDenied");
        await Deny("InspectReverse", reverse, "AccessDenied");
        await SetPermissions();
        Require(await admin.Post(Grant + "/Delete", new { EntityId = grant }), "revoke the warehouse in the same session");
        await PrintUnavailable("a previously authorized return after scope revocation", posted.Id, purchase.Number);
        await DenyUnavailable("Retrieve", posted.Id, id => new { Id = id });
        foreach (var action in new[] { "Post", "InspectPost" })
            await DenyUnavailable(action, posted.Id, id => new { Id = id, post.Revision, post.OperationId });
        foreach (var action in new[] { "Reverse", "InspectReverse" })
            await DenyUnavailable(action, posted.Id, id => new { Id = id, reverse.Revision, reverse.OperationId, Reason });
        Check("revocation filters the affected return and purchase receipt", (await List(Path + "/List", new { })).Length == 0 &&
            (await List(Path + "/SourceList", new { Kind = PurchaseReturn, ContainsText = purchase.Number })).Length == 0);
        await Deny("SourceLines", new { Kind = PurchaseReturn, SourceId = purchase.Id }, "InvalidSource");
        await Create(Grant, new { UserId = actorId, WarehouseId = warehouse, AllWarehouses = false });
        var reversed = Require(await actor.Post(Path + "/Reverse", reverse), "reverse authorized return");
        var replay = Require(await actor.Post(Path + "/Post", post), "retry the original post after reversal");
        Check("replay after reversal returns the historical posted revision",
            reversed.GetProperty("State").GetInt32() == 5 && replay.GetProperty("State").GetInt32() == 3 &&
            Identity(replay) == posted && replay.GetProperty("Replayed").GetBoolean());
        Check("reverse inspection recognizes the committed command", Require(await actor.Post(Path + "/InspectReverse", reverse),
            "inspect authorized reversal").GetProperty("Outcome").GetString() == "Committed");
        var historicalPrint = await Print(posted.Id);
        PrintCheck("reversed print displays the original signed amount and explains that its stock effects were reversed",
            historicalPrint.Contains("Reversed") && historicalPrint.Contains("-15.000000") &&
            historicalPrint.Contains("Original posting shown for reference. Its stock effects have been reversed."));
        actor.SetCulture("vi-VN");

        return new(purchase, sale, unit, alternate, PrintProduct);

        async Task<int> Create(string route, object entity) => Require(await admin.Post(route + "/Create", new { Entity = entity }),
            "create " + route).GetProperty("EntityId").GetInt32();

        async Task SetPermissions(string? except = null) => Require(await admin.Post("Administration/UserPermission/Update", new
        {
            UserId = actorId, Permissions = Permissions.Where(permission => permission != except)
                .Select(permission => new { PermissionKey = "Warehouse:" + permission, Granted = true }).ToArray()
        }), "set return permissions");

        async Task<string[]> List(string route, object request) => Require(await actor.Post(route, request), "read scoped list")
            .GetProperty("Entities").EnumerateArray().Select(row => row.GetProperty("Id").GetString()!).ToArray();

        async Task Deny(string action, object request, string code)
        {
            var response = await actor.Post(Path + "/" + action, request);
            Check($"{action} denied with {code} (actual {response.ErrorCode})", response.ErrorCode == code);
        }

        async Task DenyUnavailable(string action, string hiddenId, Func<string, object> request)
        {
            var unavailable = await actor.Post(Path + "/" + action, request(hiddenId));
            var missing = await actor.Post(Path + "/" + action, request(MissingId));
            Check($"{action} does not distinguish out-of-scope and unknown IDs ({unavailable.ErrorCode}, {missing.ErrorCode})",
                unavailable.ErrorCode == "DocumentUnavailable" && missing.ErrorCode == unavailable.ErrorCode &&
                missing.Status == unavailable.Status &&
                missing.Value.GetProperty("Error").GetRawText() == unavailable.Value.GetProperty("Error").GetRawText());
        }

        async Task<string> Print(string id)
        {
            using var response = await actor.Get(PrintPath(id));
            PrintCheck($"authorized direct return print serves HTML with no-store (HTTP {(int)response.StatusCode})",
                response.StatusCode == HttpStatusCode.OK && response.Content.Headers.ContentType?.MediaType == "text/html" &&
                response.Headers.CacheControl?.NoStore == true);
            return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        }

        async Task PrintUnavailable(string scenario, string id, string privateSource)
        {
            using var unavailable = await actor.Get(PrintPath(id));
            using var missing = await actor.Get(PrintPath(MissingId));
            var body = await unavailable.Content.ReadAsStringAsync();
            PrintCheck($"direct print gives the same uncached 404 for {scenario} as an unknown ID",
                unavailable.StatusCode == HttpStatusCode.NotFound && missing.StatusCode == HttpStatusCode.NotFound &&
                unavailable.Headers.CacheControl?.NoStore == true && missing.Headers.CacheControl?.NoStore == true &&
                body == await missing.Content.ReadAsStringAsync() && !body.Contains(privateSource));
        }

        async Task PrintPermissionDenied(string id, string privateSource, string permission)
        {
            using var denied = await actor.Get(PrintPath(id));
            PrintCheck($"same signed-in session loses direct print after {permission} revocation (HTTP {(int)denied.StatusCode})",
                denied.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Redirect &&
                denied.Headers.CacheControl?.NoStore == true && !(await denied.Content.ReadAsStringAsync()).Contains(privateSource));
        }

        async Task<Source> SeedReceipt(int location, string line)
        {
            var order = Identity(Require(await admin.Post(PurchaseOrder + "/Create", new
            {
                WarehouseId = location, VendorId = vendor, OrderDate = Date,
                Lines = new[]
                {
                    new { LineId = "1", ProductId = product, UnitMeasureId = unit, Quantity = "12", UnitPrice = "10" },
                    new { LineId = "2", ProductId = printProduct, UnitMeasureId = unit, Quantity = "4", UnitPrice = "7" }
                }
            }), "create purchase order for return source"));
            order = Identity(Require(await admin.Post(PurchaseOrder + "/Confirm", order), "confirm purchase order"));
            var receipt = Identity(Require(await admin.Post(Receipt + "/Create", new
            {
                PurchaseOrderId = order.Id, DocumentDate = Date,
                Lines = new[]
                {
                    new { LineId = line, PurchaseOrderLineId = "1", UnitMeasureId = alternate, Quantity = "4" },
                    new { LineId = "44", PurchaseOrderLineId = "2", UnitMeasureId = alternate, Quantity = "2" }
                }
            }), "create receipt for return source"));
            receipt = Identity(Require(await admin.Post(Receipt + "/Confirm", receipt), "confirm receipt"));
            Require(await admin.Post(Receipt + "/Post", new { receipt.Id, receipt.Revision, OperationId = Guid.NewGuid() }), "post receipt");
            Require(await admin.Post(PurchaseOrder + "/Close", order), "close purchase order before return");
            return await SourceFor(Receipt, PurchaseReturn, receipt.Id, line, "44");
        }

        async Task<Source> SeedDelivery()
        {
            var order = Identity(Require(await admin.Post(SalesOrder + "/Create", new
            {
                WarehouseId = warehouse, CustomerId = customer, OrderDate = Date,
                Lines = new[]
                {
                    new { LineId = "1", ProductId = product, UnitMeasureId = unit, Quantity = "2", UnitPrice = "10" },
                    new { LineId = "2", ProductId = printProduct, UnitMeasureId = unit, Quantity = "2", UnitPrice = "7" }
                }
            }), "create sales order for return source"));
            order = Identity(Require(await admin.Post(SalesOrder + "/Confirm", order), "confirm sales order"));
            var delivery = Identity(Require(await admin.Post(Delivery + "/Create", new
            {
                SalesOrderId = order.Id, DocumentDate = Date,
                Lines = new[]
                {
                    new { LineId = "33", SalesOrderLineId = "1", UnitMeasureId = unit, Quantity = "2" },
                    new { LineId = "55", SalesOrderLineId = "2", UnitMeasureId = alternate, Quantity = "1" }
                }
            }), "create delivery for return source"));
            delivery = Identity(Require(await admin.Post(Delivery + "/Confirm", delivery), "confirm delivery"));
            Require(await admin.Post(Delivery + "/Post", new { delivery.Id, delivery.Revision, OperationId = Guid.NewGuid() }), "post delivery");
            Require(await admin.Post(SalesOrder + "/Close", order), "close sales order before return");
            return await SourceFor(Delivery, SalesReturn, delivery.Id, "33", "55");
        }

        async Task<Source> SourceFor(string route, string kind, string id, string line, string secondLine)
        {
            var entity = Require(await admin.Post(route + "/Retrieve", new { Id = id }), "read posted source number").GetProperty("Entity");
            return new(id, entity.GetProperty("Number").GetString()!, line, kind, secondLine);
        }
    }

    private static object Draft(Source source, int unit, IdentityResult? identity = null) => new
    {
        Id = identity?.Id, Revision = identity?.Revision, source.Kind, SourceId = source.Id, DocumentDate = Date,
        Lines = new[] { new { SourceLineId = source.Line, UnitMeasureId = unit, Quantity = "0.5" } }
    };

    private static IdentityResult Identity(JsonElement result) => new(result.GetProperty("Id").GetString()!,
        result.GetProperty("Revision").GetString()!);

    private static JsonElement Require(Reply reply, string action) => reply.Success ? reply.Value :
        throw new FixtureFailure($"FAIL 05A-SEC-01 {action} ({reply.ErrorCode ?? "unavailable"})");

    private static void Check(string assertion, bool passed)
    {
        if (!passed)
            throw new FixtureFailure("FAIL 05A-SEC-01 " + assertion);
        Console.WriteLine("PASS 05A-SEC-01 " + assertion);
    }

    private static void PrintCheck(string assertion, bool passed)
    {
        if (!passed)
            throw new FixtureFailure("FAIL F05-02 " + assertion);
        Console.WriteLine("PASS F05-02 " + assertion);
    }

    private static string PrintPath(string id) => $"/Returns/CommercialReturn/Print?id={Uri.EscapeDataString(id)}";

    internal sealed record BrowserFixture(Source Purchase, Source Sale, int BaseUnit, int AlternateUnit, string PrintProduct);
    internal sealed record Source(string Id, string Number, string Line, string Kind, string SecondLine);
    private sealed record IdentityResult(string Id, string Revision);
}
