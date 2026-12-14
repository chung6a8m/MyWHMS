using System.IO.Compression;
using System.Net;
using System.Text.Json;
using Microsoft.Data.SqlClient;

internal static class WarehouseSecurityMatrix
{
    const string Warehouse = "MasterData/Warehouse";
    const string Grants = "WarehouseSecurity/UserWarehouseGrant";
    const string Excel = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    const string AssignedName = "Acceptance assigned warehouse";
    const string OtherName = "Acceptance unassigned warehouse";
    const int LookupColumnSelection = 5;

    static readonly string[] OperatorPermissions = ["Warehouse:View", "Warehouse:Create", "Warehouse:Update", "Warehouse:Delete", "MasterData:Read"];
    sealed record RoleTuple(int RoleId, string RoleName);
    sealed record UserRoleTuple(long UserRoleId, int UserId, int RoleId);
    sealed record RolePermissionTuple(long RolePermissionId, int RoleId, string PermissionKey);
    sealed record RoleSnapshot(RoleTuple[] Roles, UserRoleTuple[] UserRoles, RolePermissionTuple[] RolePermissions);

    public static async Task Run(Session admin, Session user, int adminId, int userId, string connectionString,
        Uri address, CancellationToken token)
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

        await using (var database = new SqlConnection(connectionString))
        {
            await database.OpenAsync(token);
            await RunNativeRoleLifecycle(admin, assigned, other, database, address, token);
        }

        await DeleteRow(admin, Grants, restored, "administrator removes the restored test grant");
        await DeleteRow(admin, Warehouse, assigned, "scoped cleanup removes the assigned test warehouse");
        await DeleteRow(admin, Warehouse, other, "scoped cleanup removes the unassigned test warehouse");
    }

    static async Task RunNativeRoleLifecycle(Session admin, int assigned, int other, SqlConnection database,
        Uri address, CancellationToken token)
    {
        const string roleCheck = "01R-SEC-01";
        const string permissionCheck = "01R-SEC-02";
        const string membershipCheck = "01R-SEC-03";
        const string scopeManagementCheck = "01R-SEC-04";
        const string accountCheck = "01R-SEC-05";
        const string originalDescription = "Updated through role-derived permission";
        const string renamedDescription = "Updated after native role rename";
        const string renamedRoleName = "Warehouse role fixture renamed";
        const string finalDescription = "Update after restoring role permissions";
        const string deniedValue = "Unexpected role-related write";
        const string username = "warehouseRoleFixture";
        string password = Guid.NewGuid().ToString("N") + "aA1!";
        string[] operationalPermissions = ["Warehouse:View", "Warehouse:Update"];
        string[] allPermissions = [.. operationalPermissions, "Warehouse:ManageScope"];
        var role = await admin.Post("Administration/Role/Create", new { Entity = new { RoleName = "Warehouse role fixture" } });
        Check("native role endpoint creates the warehouse role", role.Success, role, roleCheck);
        int roleId = role.Value.GetProperty("EntityId").GetInt32();
        var account = await admin.Post("Administration/User/Create", new
        {
            Entity = new { Username = username, DisplayName = "Warehouse role fixture", Password = password, PasswordConfirm = password }
        });
        Check("native user endpoint creates the role fixture", account.Success, account, roleCheck);
        int userId = account.Value.GetProperty("EntityId").GetInt32();
        int grantId = await CreateGrant(admin, userId, assigned, allWarehouses: false, roleCheck);
        using var actor = new Session(address, token);
        await actor.SignIn("/Account/Login", username, password);
        await AssertActionDenied(actor, "an existing warehouse grant alone supplies no functional permission", "List", new { }, "AccessDenied", roleCheck);
        await ReplaceRolePermissions(admin, roleId, allPermissions, roleCheck);
        await ReplaceMembership(admin, userId, [roleId], roleCheck);
        await AssertRows(actor, "role-derived View is limited to the assigned warehouse", new { }, [assigned], roleCheck);
        var updated = await actor.Post(Warehouse + "/Update", new { EntityId = assigned, Entity = new { Description = originalDescription } });
        Check("role-derived Update allows writing the assigned warehouse", updated.Success, updated, roleCheck);
        await AssertWarehouseState(database, assigned, originalDescription, token, roleCheck);

        Check("warm role requests retain the original cookie after exactly one sign-in",
            actor.LoginCalls == 1 && actor.SameInitialCookie, test: roleCheck);
        var beforeRename = await ReadRoleSnapshot(database, token);
        var membershipBefore = beforeRename.UserRoles.Where(row => row.UserId == userId).ToArray();
        var permissionsBefore = beforeRename.RolePermissions.Where(row => row.RoleId == roleId).ToArray();
        Check("SQL observes the exact native role assignment before rename",
            membershipBefore.Length == 1 && membershipBefore[0].UserRoleId > 0 && membershipBefore[0].RoleId == roleId &&
            permissionsBefore.All(row => row.RolePermissionId > 0) &&
            permissionsBefore.Select(row => row.PermissionKey).Order(StringComparer.Ordinal).SequenceEqual(allPermissions.Order(StringComparer.Ordinal)) &&
            beforeRename.Roles.Any(row => row.RoleId == roleId && row.RoleName == "Warehouse role fixture"), test: roleCheck);
        var renamed = await admin.Post("Administration/Role/Update", new { EntityId = roleId, Entity = new { RoleName = renamedRoleName } });
        Check("native role Update renames the warmed role", renamed.Success, renamed, roleCheck);
        var retrievedRole = await admin.Post("Administration/Role/Retrieve", new { EntityId = roleId });
        Check("native role Retrieve returns the same identity and renamed label", retrievedRole.Success &&
            retrievedRole.Value.GetProperty("Entity").GetProperty("RoleId").GetInt32() == roleId &&
            retrievedRole.Value.GetProperty("Entity").GetProperty("RoleName").GetString() == renamedRoleName, retrievedRole, roleCheck);
        var afterRename = await ReadRoleSnapshot(database, token);
        Console.WriteLine($"OBSERVE {roleCheck} native-role-rename {JsonSerializer.Serialize(new { beforeRename, afterRename, actor.LoginCalls, actor.SameInitialCookie })}");
        Check("SQL preserves every original role-binding tuple and changes only the intended role name",
            beforeRename.UserRoles.SequenceEqual(afterRename.UserRoles) &&
            beforeRename.RolePermissions.SequenceEqual(afterRename.RolePermissions) &&
            beforeRename.Roles.Select(row => row.RoleId == roleId ? row with { RoleName = renamedRoleName } : row).SequenceEqual(afterRename.Roles), test: roleCheck);
        Check("role rename retains the original actor cookie without sign-in or refresh",
            actor.LoginCalls == 1 && actor.SameInitialCookie, test: roleCheck);

        // The first actor requests after rename must precede any refresh,
        // permission/membership mutation or new sign-in.
        var renamedList = await actor.Post(Warehouse + "/List", new { });
        Check("renamed role immediately lists only the assigned warehouse on the original cookie", renamedList.Success &&
            renamedList.Value.GetProperty("TotalCount").GetInt32() == 1 &&
            Rows(renamedList).Select(row => row.GetProperty("Id").GetInt32()).SequenceEqual([assigned]) &&
            actor.LoginCalls == 1 && actor.SameInitialCookie, renamedList, roleCheck);
        updated = await actor.Post(Warehouse + "/Update", new { EntityId = assigned, Entity = new { Description = renamedDescription } });
        Check("renamed role immediately commits Update on the original cookie",
            updated.Success && actor.LoginCalls == 1 && actor.SameInitialCookie, updated, roleCheck);
        await AssertWarehouseState(database, assigned, renamedDescription, token, roleCheck);
        await AssertGrantState(database, userId, grantId, assigned, token, roleCheck);

        using (var refresh = await actor.Get("/Account/SessionStatus?refreshAuthorization=true&refreshWarehouseScope=true", userId))
        {
            var status = JsonSerializer.Deserialize<JsonElement>(await refresh.Content.ReadAsStringAsync(token));
            Check("separate native refresh keeps the active account and original cookie", refresh.StatusCode == HttpStatusCode.OK &&
                status.GetProperty("UserId").GetString() == userId.ToString(System.Globalization.CultureInfo.InvariantCulture) &&
                !status.GetProperty("AccountInactive").GetBoolean() && actor.LoginCalls == 1 && actor.SameInitialCookie, test: roleCheck);
            var userData = status.GetProperty("UserData");
            var refreshedPermissions = userData.GetProperty("Permissions").EnumerateObject().ToArray();
            Check("separate authorization refresh returns exactly the role-derived permissions",
                userData.GetProperty("UserId").GetInt32() == userId && userData.GetProperty("Username").GetString() == username &&
                !userData.GetProperty("IsAdmin").GetBoolean() && !userData.TryGetProperty("Roles", out _) &&
                refreshedPermissions.All(permission => permission.Value.ValueKind == JsonValueKind.True) &&
                refreshedPermissions.Select(permission => permission.Name).Order(StringComparer.Ordinal).SequenceEqual(allPermissions.Order(StringComparer.Ordinal)), test: roleCheck);
            var refreshedWarehouses = status.GetProperty("Warehouses").EnumerateArray().ToArray();
            Check("separate scope refresh returns exactly the assigned warehouse", refreshedWarehouses.Length == 1 &&
                refreshedWarehouses[0].GetProperty("Id").GetInt32() == assigned &&
                refreshedWarehouses[0].GetProperty("Name").GetString() == AssignedName, test: roleCheck);
        }
        await AssertRows(actor, "same session retains scoped View after the separate refresh", new { }, [assigned], roleCheck);
        updated = await actor.Post(Warehouse + "/Update", new { EntityId = assigned, Entity = new { Description = originalDescription } });
        Check("same session retains Update after refresh and restores the revocation baseline",
            updated.Success && actor.LoginCalls == 1 && actor.SameInitialCookie, updated, roleCheck);
        await AssertWarehouseState(database, assigned, originalDescription, token, roleCheck);

        await AssertAdminLookups(actor, HttpStatusCode.OK, token, scopeManagementCheck);
        var listed = await actor.Post(Grants + "/List", new { });
        Check("role-derived ManageScope allows listing grants", listed.Success &&
            Rows(listed).Any(row => row.GetProperty("Id").GetInt32() == grantId), listed, scopeManagementCheck);
        var retrieved = await actor.Post(Grants + "/Retrieve", new { EntityId = grantId });
        Check("role-derived ManageScope allows retrieving a grant", retrieved.Success, retrieved, scopeManagementCheck);
        await ReplaceRolePermissions(admin, roleId, operationalPermissions, scopeManagementCheck);
        await AssertAdminLookups(actor, HttpStatusCode.Forbidden, token, scopeManagementCheck);
        await AssertGrantEndpointsDenied(actor, userId, grantId, other, "AccessDenied", scopeManagementCheck);
        await AssertGrantState(database, userId, grantId, assigned, token, scopeManagementCheck);
        await AssertRows(actor, "ManageScope revocation leaves the role-derived View usable", new { }, [assigned], scopeManagementCheck);

        var deniedUpdate = new { EntityId = assigned, Entity = new { Description = deniedValue } };
        await ReplaceRolePermissions(admin, roleId, [], permissionCheck);
        await AssertActionDenied(actor, "same session loses role-derived View after native role permission revocation", "List", new { }, "AccessDenied", permissionCheck);
        await AssertActionDenied(actor, "same session loses role-derived Update after native role permission revocation", "Update",
            deniedUpdate, "AccessDenied", permissionCheck);
        await AssertWarehouseState(database, assigned, originalDescription, token, permissionCheck);
        await ReplaceRolePermissions(admin, roleId, operationalPermissions, permissionCheck);
        await AssertRows(actor, "same session regains View after permission restoration", new { }, [assigned], permissionCheck);

        await ReplaceMembership(admin, userId, [], membershipCheck);
        await AssertActionDenied(actor, "same session loses View when native user-role membership is removed", "List", new { }, "AccessDenied", membershipCheck);
        await AssertActionDenied(actor, "same session loses Update when native user-role membership is removed", "Update",
            deniedUpdate, "AccessDenied", membershipCheck);
        await AssertWarehouseState(database, assigned, originalDescription, token, membershipCheck);
        await ReplaceMembership(admin, userId, [roleId], membershipCheck);
        await AssertRows(actor, "same session regains View after membership restoration", new { }, [assigned], membershipCheck);
        updated = await actor.Post(Warehouse + "/Update", new { EntityId = assigned, Entity = new { Description = finalDescription } });
        Check("same session regains Update after permission and membership restoration", updated.Success, updated, membershipCheck);
        await AssertWarehouseState(database, assigned, finalDescription, token, membershipCheck);

        await ReplaceRolePermissions(admin, roleId, allPermissions, accountCheck);
        await AssertAdminLookups(actor, HttpStatusCode.OK, token, accountCheck);
        var deactivated = await admin.Post("Administration/User/Update", new { EntityId = userId, Entity = new { IsActive = 0 } });
        Check("native user update deactivates the signed-in account", deactivated.Success, deactivated, accountCheck);
        var staleRequest = await actor.Post(Warehouse + "/Update", deniedUpdate);
        Check("inactive account's existing session cannot submit a warehouse update",
            staleRequest.Status == HttpStatusCode.Unauthorized && staleRequest.ErrorCode == "NotLoggedIn", staleRequest, accountCheck);
        // Refresh the request token after the server signs out the inactive principal.
        using (var login = await actor.Get("/Account/Login"))
            Check("the same client can refresh its anonymous antiforgery token after deactivation", login.IsSuccessStatusCode, test: accountCheck);
        await AssertActionDenied(actor, "inactive account is treated as signed out for warehouse access",
            "List", new { }, "NotLoggedIn", accountCheck);
        await AssertActionDenied(actor, "inactive account cannot update an assigned warehouse",
            "Update", deniedUpdate, "NotLoggedIn", accountCheck);
        await AssertAdminLookups(actor, HttpStatusCode.NotFound, token, accountCheck);
        await AssertGrantEndpointsDenied(actor, userId, grantId, other, "NotLoggedIn", accountCheck);
        await AssertGrantState(database, userId, grantId, assigned, token, accountCheck);
        await AssertWarehouseState(database, assigned, finalDescription, token, accountCheck);

        await DeleteRow(admin, Grants, grantId, "administrator cleans up the inactive fixture grant", accountCheck);
        await ReplaceMembership(admin, userId, [], accountCheck);
        await ReplaceRolePermissions(admin, roleId, [], accountCheck);
        await DeleteRow(admin, "Administration/Role", roleId, "administrator cleans up the fixture role", accountCheck);
        await DeleteRow(admin, "Administration/User", userId, "administrator cleans up the fixture account", accountCheck);
    }

    static async Task<RoleSnapshot> ReadRoleSnapshot(SqlConnection database, CancellationToken token)
    {
        using var sql = new SqlCommand("""
            SELECT RoleId, RoleName FROM dbo.Roles ORDER BY RoleId;
            SELECT UserRoleId, UserId, RoleId FROM dbo.UserRoles ORDER BY UserRoleId;
            SELECT RolePermissionId, RoleId, PermissionKey FROM dbo.RolePermissions ORDER BY RolePermissionId;
            """, database);
        await using var rows = await sql.ExecuteReaderAsync(token);
        List<RoleTuple> roles = [];
        while (await rows.ReadAsync(token)) roles.Add(new(rows.GetInt32(0), rows.GetString(1)));
        if (!await rows.NextResultAsync(token)) throw new FixtureFailure("Role observer is missing the user-role result.");
        List<UserRoleTuple> userRoles = [];
        while (await rows.ReadAsync(token)) userRoles.Add(new(rows.GetInt64(0), rows.GetInt32(1), rows.GetInt32(2)));
        if (!await rows.NextResultAsync(token)) throw new FixtureFailure("Role observer is missing the role-permission result.");
        List<RolePermissionTuple> rolePermissions = [];
        while (await rows.ReadAsync(token)) rolePermissions.Add(new(rows.GetInt64(0), rows.GetInt32(1), rows.GetString(2)));
        return new(roles.ToArray(), userRoles.ToArray(), rolePermissions.ToArray());
    }

    static async Task ReplaceRolePermissions(Session admin, int roleId, string[] permissions, string test)
    {
        var result = await admin.Post("Administration/RolePermission/Update", new { RoleID = roleId, Permissions = permissions });
        Check("native role permission update succeeds", result.Success, result, test);
    }

    static async Task ReplaceMembership(Session admin, int userId, int[] roles, string test)
    {
        var result = await admin.Post("Administration/UserRole/Update", new { UserID = userId, Roles = roles });
        Check("native user-role membership update succeeds", result.Success, result, test);
    }

    static async Task AssertAdminLookups(Session actor, HttpStatusCode expected, CancellationToken token, string test)
    {
        foreach (var key in new[] { "ScopeWarehouse", "ScopeUser" })
        {
            using var result = await actor.Get($"/DynJS.axd/Lookup.WarehouseSecurity.{key}.js");
            var script = await result.Content.ReadAsStringAsync(token);
            bool allowed = expected == HttpStatusCode.OK;
            Check($"same-session administration lookup {key} returns HTTP {(int)expected}",
                result.StatusCode == expected &&
                script.Contains("Lookup.WarehouseSecurity." + key, StringComparison.Ordinal) == allowed, test: test);
        }
    }

    static async Task AssertGrantEndpointsDenied(Session actor, int userId, int grantId, int other, string code, string test)
    {
        var entity = new { UserId = userId, WarehouseId = other, AllWarehouses = false };
        (string Action, object Body)[] requests =
        [
            ("List", new { }),
            ("Retrieve", new { EntityId = grantId }),
            ("Create", new { Entity = entity }),
            ("Update", new { EntityId = grantId, Entity = entity }),
            ("Delete", new { EntityId = grantId })
        ];
        foreach (var (action, body) in requests)
        {
            var result = await actor.Post(Grants + "/" + action, body);
            Check($"same session cannot call grant {action} without current authorization", result.ErrorCode == code, result, test);
        }
    }

    static async Task AssertGrantState(SqlConnection database, int userId, int grantId, int warehouse, CancellationToken token, string test)
    {
        using var sql = new SqlCommand("""
            SELECT COUNT(*) AS Total, COALESCE(SUM(CASE WHEN Id = @id AND WarehouseId = @warehouse AND AllWarehouses = 0
                THEN 1 ELSE 0 END), 0) AS Expected
            FROM dbo.UserWarehouseGrant WHERE UserId = @userId;
            """, database);
        sql.Parameters.AddWithValue("@id", grantId);
        sql.Parameters.AddWithValue("@userId", userId);
        sql.Parameters.AddWithValue("@warehouse", warehouse);
        await using var rows = await sql.ExecuteReaderAsync(token);
        Check("SQL confirms the original specific grant remains the user's only grant",
            await rows.ReadAsync(token) && rows.GetInt32(0) == 1 && rows.GetInt32(1) == 1, test: test);
    }

    static async Task AssertWarehouseState(SqlConnection database, int warehouse, string expected, CancellationToken token, string test)
    {
        using var sql = new SqlCommand("SELECT Description FROM dbo.Warehouse WHERE Id = @id;", database);
        sql.Parameters.AddWithValue("@id", warehouse);
        Check("SQL confirms the warehouse description reflects only authorized updates",
            await sql.ExecuteScalarAsync(token) as string == expected, test: test);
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

    static async Task<int> CreateGrant(Session admin, int userId, int? warehouseId, bool allWarehouses, string test = "01C-SEC-01")
    {
        var created = await admin.Post(Grants + "/Create", new { Entity = new { UserId = userId, WarehouseId = warehouseId, AllWarehouses = allWarehouses } });
        Check(allWarehouses ? "administrator creates an explicit all-warehouses grant" : "administrator creates a specific warehouse grant", created.Success, created, test);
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

    static async Task DeleteRow(Session actor, string path, int id, string label, string test = "01C-SEC-01")
    {
        var result = await actor.Post(path + "/Delete", new { EntityId = id });
        Check(label, result.Success, result, test);
    }

    static async Task AssertRows(Session actor, string label, object request, int[] expected, string test = "01C-SEC-01")
    {
        var result = await actor.Post(Warehouse + "/List", request);
        Check(label, result.Success && Rows(result).Select(row => row.GetProperty("Id").GetInt32()).Order().SequenceEqual(expected.Order()), result, test);
    }

    static async Task AssertSummary(Session actor, string label, int expected)
    {
        var result = await actor.Post(Warehouse + "/Summary", new { });
        Check(label, result.Success && result.Value.GetProperty("TotalCount").GetInt32() == expected, result);
    }

    static async Task AssertActionDenied(Session actor, string label, string operation, object body, string error, string test = "01C-SEC-01")
    {
        var result = await actor.Post(Warehouse + "/" + operation, body);
        Check(label, result.ErrorCode == error, result, test);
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

    static void Check(string label, bool condition, Reply? result = null, string test = "01C-SEC-01")
    {
        if (!condition)
            throw new FixtureFailure($"FAIL {test} {label}{(result is null ? "" : $" (HTTP {(int)result.Status}, code {result.SafeErrorCode})")}");
        Console.WriteLine($"PASS {test} {label}");
    }
}
