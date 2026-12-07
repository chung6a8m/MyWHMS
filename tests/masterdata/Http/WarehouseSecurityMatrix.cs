using System.IO.Compression;
using System.Net;
using System.Text.Json;

internal static class WarehouseSecurityMatrix
{
    const string Warehouse = "MasterData/Warehouse";
    const string Grants = "WarehouseSecurity/UserWarehouseGrant";
    const string Excel = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    const string AssignedName = "Acceptance assigned warehouse";
    const string OtherName = "Acceptance unassigned warehouse";
    const int LookupColumnSelection = 5;

    static readonly string[] OperatorPermissions = ["Warehouse:View", "Warehouse:Create", "Warehouse:Update", "Warehouse:Delete", "MasterData:Read"];

    public static async Task Run(Session admin, Session user, int adminId, int userId)
    {
        await AssertRows(admin, "initial administrator list denies by default", new { }, []);
        var adminCreate = await admin.Post(Warehouse + "/Create", new { Entity = new { Name = "Unscoped administrator create" } });
        Check("administrator Create requires explicit all-warehouses scope", adminCreate.ErrorCode == "WarehouseScopeDenied", adminCreate);

        await CreateGrant(admin, adminId, null, allWarehouses: true);
        int assigned = await CreateWarehouse(admin, AssignedName);
        int other = await CreateWarehouse(admin, OtherName);
        var invalid = await admin.Post(Grants + "/Create", new { Entity = new { UserId = userId, WarehouseId = assigned, AllWarehouses = true } });
        Check("grant API rejects simultaneous all-warehouses and concrete warehouse scope", invalid.ErrorCode == "InvalidWarehouseGrantScope", invalid);
        using (var catalog = await admin.Get("/DynJS.axd/Lookup.WarehouseSecurity.ScopeWarehouse.js"))
            Check("scope manager can load the administration warehouse catalog", catalog.IsSuccessStatusCode);
        var adminList = await admin.Post(Warehouse + "/List", new { });
        Check("an authorized all-warehouses request sees both test warehouses", adminList.Success &&
            Rows(adminList).Any(row => row.GetProperty("Id").GetInt32() == assigned) &&
            Rows(adminList).Any(row => row.GetProperty("Id").GetInt32() == other), adminList);

        int allGrant = await CreateGrant(admin, userId, null, allWarehouses: true);
        var denied = await user.Post(Warehouse + "/List", new { });
        Check("all-warehouses scope cannot substitute for View permission", denied.ErrorCode == "AccessDenied", denied);
        await AssertActionDenied(user, "all-warehouses scope cannot substitute for Create permission", "Create",
            new { Entity = new { Name = "Unprivileged create" } }, "AccessDenied");
        var grantDenied = await user.Post(Grants + "/Create", new { Entity = new { UserId = userId, WarehouseId = assigned, AllWarehouses = false } });
        Check("only ManageScope can administer scope grants", grantDenied.ErrorCode == "AccessDenied", grantDenied);

        await ReplaceFunctionalPermissions(admin, userId, OperatorPermissions);
        var allAccess = await user.Post(Warehouse + "/Retrieve", new { EntityId = other });
        Check("positive View and explicit all-warehouses scope allow retrieval", allAccess.Success, allAccess);
        int created = await CreateWarehouse(user, "Acceptance operator-created warehouse");
        await DeleteRow(user, Warehouse, created, "Create and Delete both succeed with action permission and all-warehouses scope");

        await DeleteRow(admin, Grants, allGrant, "administrator revokes the operator's all-warehouses grant");
        int scopedGrant = await CreateGrant(admin, userId, assigned, allWarehouses: false);
        await AssertRows(user, "same session sees only the assigned warehouse in List", new { }, [assigned]);
        await AssertRows(user, "lookup projection sees only the assigned warehouse", new { ColumnSelection = LookupColumnSelection }, [assigned]);
        await AssertRows(user, "an equality filter cannot expand the warehouse scope", new { EqualityFilter = new { Id = other } }, []);
        await AssertSummary(user, "aggregate counts only the assigned warehouse", 1);

        var right = await user.Post(Warehouse + "/Retrieve", new { EntityId = assigned });
        Check("scoped user retrieves the assigned row", right.Success, right);
        await AssertActionDenied(user, "scoped user cannot directly retrieve an unassigned row", "Retrieve", new { EntityId = other }, "EntityNotFound");
        await AssertActionDenied(user, "an unassigned and nonexistent warehouse produce the same direct response", "Retrieve", new { EntityId = -1 }, "EntityNotFound");
        var update = await user.Post(Warehouse + "/Update", new { EntityId = assigned, Entity = new { Description = "Scope-checked update" } });
        Check("scoped user can update the assigned row", update.Success, update);
        await AssertActionDenied(user, "scoped user cannot directly update an unassigned row", "Update",
            new { EntityId = other, Entity = new { Name = "Unexpected write" } }, "EntityNotFound");
        await AssertActionDenied(user, "scoped user cannot directly delete an unassigned row", "Delete", new { EntityId = other }, "EntityNotFound");
        await AssertActionDenied(user, "Create permission and a single warehouse grant do not permit creating a warehouse", "Create",
            new { Entity = new { Name = "Unexpected warehouse" } }, "WarehouseScopeDenied");

        using (var cached = await user.Get("/DynJS.axd/Lookup.MasterData.Warehouse.js"))
            Check("the old unscoped cached lookup is unavailable", !cached.IsSuccessStatusCode);
        using (var catalog = await user.Get("/DynJS.axd/Lookup.WarehouseSecurity.ScopeWarehouse.js"))
            Check("ordinary operator cannot read the scope administration catalog", !catalog.IsSuccessStatusCode);
        using (var userCatalog = await user.Get("/DynJS.axd/Lookup.WarehouseSecurity.ScopeUser.js"))
            Check("ordinary operator cannot read the scope administration user catalog", !userCatalog.IsSuccessStatusCode);

        await AssertActionDenied(user, "View without Export cannot download an XLSX", "ListExcel", new { ExportColumns = new[] { "Name" } }, "AccessDenied");
        await ReplaceFunctionalPermissions(admin, userId, [.. OperatorPermissions, "Warehouse:Export"]);
        await AssertExport(user, expectedAssigned: true);
        await AssertExport(user, expectedAssigned: false, onlyRequestedId: other);

        await ReplaceFunctionalPermissions(admin, userId, ["Warehouse:View", "Warehouse:Export", "MasterData:Read"]);
        await AssertActionDenied(user, "scope and View cannot substitute for Update permission on an assigned row", "Update",
            new { EntityId = assigned, Entity = new { Description = "Unexpected update" } }, "AccessDenied");
        await AssertActionDenied(user, "scope and View cannot substitute for Delete permission on an assigned row", "Delete",
            new { EntityId = assigned }, "AccessDenied");
        var unchanged = await admin.Post(Warehouse + "/Retrieve", new { EntityId = assigned });
        Check("denied updates leave the assigned warehouse unchanged", unchanged.Success &&
            unchanged.Value.GetProperty("Entity").GetProperty("Description").GetString() == "Scope-checked update", unchanged);

        await DeleteRow(admin, Grants, scopedGrant, "administrator revokes the specific warehouse grant");
        await AssertRows(user, "same authenticated session cannot list a just-revoked warehouse", new { }, []);
        await AssertRows(user, "same authenticated session lookup drops revoked access", new { ColumnSelection = LookupColumnSelection }, []);
        await AssertSummary(user, "same authenticated session aggregate drops revoked access", 0);
        await AssertExport(user, expectedAssigned: false);
        await AssertActionDenied(user, "same authenticated session cannot retrieve the revoked warehouse", "Retrieve", new { EntityId = assigned }, "EntityNotFound");

        int restored = await CreateGrant(admin, userId, assigned, allWarehouses: false);
        await AssertRows(user, "grant restoration is visible on the next request", new { }, [assigned]);
        await ReplaceFunctionalPermissions(admin, userId, ["Warehouse:Export", "MasterData:Read"]);
        await AssertActionDenied(user, "function permission revocation takes effect in the same cookie session", "List", new { }, "AccessDenied");
        await AssertActionDenied(user, "custom aggregate requires the revoked View permission", "Summary", new { }, "AccessDenied");
        await AssertActionDenied(user, "Export without View cannot download an XLSX", "ListExcel", new { ExportColumns = new[] { "Name" } }, "AccessDenied");

        await DeleteRow(admin, Grants, restored, "administrator removes the restored test grant");
        await DeleteRow(admin, Warehouse, assigned, "scoped cleanup removes the assigned test warehouse");
        await DeleteRow(admin, Warehouse, other, "scoped cleanup removes the unassigned test warehouse");
    }

    public static async Task VerifySharedMaster(Session user, int expectedProduct)
    {
        var result = await user.Post("MasterData/Product/List", new { });
        Check("shared product master list uses its own permission without warehouse scope", result.Success &&
            Rows(result).Any(row => row.GetProperty("Id").GetInt32() == expectedProduct), result);
    }

    static async Task<int> CreateWarehouse(Session actor, string name)
    {
        var created = await actor.Post(Warehouse + "/Create", new { Entity = new { Name = name } });
        Check("an actor with Create and all-warehouses scope can register a warehouse", created.Success, created);
        return created.Value.GetProperty("EntityId").GetInt32();
    }

    static async Task<int> CreateGrant(Session admin, int userId, int? warehouseId, bool allWarehouses)
    {
        var created = await admin.Post(Grants + "/Create", new { Entity = new { UserId = userId, WarehouseId = warehouseId, AllWarehouses = allWarehouses } });
        Check(allWarehouses ? "administrator creates an explicit all-warehouses grant" : "administrator creates a specific warehouse grant", created.Success, created);
        return created.Value.GetProperty("EntityId").GetInt32();
    }

    static async Task ReplaceFunctionalPermissions(Session admin, int userId, string[] keys)
    {
        var updated = await admin.Post("Administration/UserPermission/Update", new
        {
            UserID = userId,
            Permissions = keys.Select(key => new { PermissionKey = key, Granted = true }).ToArray()
        });
        Check("native permission update is successful", updated.Success, updated);
    }

    static async Task DeleteRow(Session actor, string path, int id, string label)
    {
        var result = await actor.Post(path + "/Delete", new { EntityId = id });
        Check(label, result.Success, result);
    }

    static async Task AssertRows(Session actor, string label, object request, int[] expected)
    {
        var result = await actor.Post(Warehouse + "/List", request);
        Check(label, result.Success && Rows(result).Select(row => row.GetProperty("Id").GetInt32()).Order().SequenceEqual(expected.Order()), result);
    }

    static async Task AssertSummary(Session actor, string label, int expected)
    {
        var result = await actor.Post(Warehouse + "/Summary", new { });
        Check(label, result.Success && result.Value.GetProperty("TotalCount").GetInt32() == expected, result);
    }

    static async Task AssertActionDenied(Session actor, string label, string operation, object body, string error)
    {
        var result = await actor.Post(Warehouse + "/" + operation, body);
        Check(label, result.ErrorCode == error, result);
    }

    static async Task AssertExport(Session actor, bool expectedAssigned, int? onlyRequestedId = null)
    {
        var request = new
        {
            ExportColumns = new[] { "Name" },
            EqualityFilter = onlyRequestedId is int id ? new Dictionary<string, int> { ["Id"] = id } : null
        };
        using var result = await actor.PostResponse(Warehouse + "/ListExcel", request);
        Check("authorized export delivers an XLSX", result.StatusCode == HttpStatusCode.OK && result.Content.Headers.ContentType?.MediaType == Excel);
        using var book = new ZipArchive(await result.Content.ReadAsStreamAsync(), ZipArchiveMode.Read);
        var cellSources = book.Entries.Where(entry => entry.FullName == "xl/sharedStrings.xml" ||
            entry.FullName.StartsWith("xl/worksheets/sheet", StringComparison.Ordinal));
        var cells = new List<string>();
        foreach (var entry in cellSources)
        {
            using var xml = new StreamReader(entry.Open());
            cells.Add(await xml.ReadToEndAsync());
        }
        Check(expectedAssigned ? "scoped XLSX contains the assigned warehouse only" : "revoked or out-of-scope XLSX contains no fixture warehouses",
            cells.Any(xml => xml.Contains(AssignedName, StringComparison.Ordinal)) == expectedAssigned &&
            cells.All(xml => !xml.Contains(OtherName, StringComparison.Ordinal) && !xml.Contains("WHMS-01B repeat sentinel", StringComparison.Ordinal)));
    }

    static JsonElement.ArrayEnumerator Rows(Reply result) => result.Value.GetProperty("Entities").EnumerateArray();

    static void Check(string label, bool condition, Reply? result = null)
    {
        if (!condition)
            throw new FixtureFailure($"FAIL 01C-SEC-01 {label}{(result is null ? "" : $" (HTTP {(int)result.Status}, code {result.SafeErrorCode})")}");
        Console.WriteLine($"PASS 01C-SEC-01 {label}");
    }
}
