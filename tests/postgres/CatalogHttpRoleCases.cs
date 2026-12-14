using static PostgresFixture.CatalogHttpContext;
using static PostgresFixture.CatalogHttpScopeCases;

namespace PostgresFixture;

// Same-client lifecycle observations stay separate from native setup, role
// bindings, refresh and the separately labeled post-signout fresh login.
internal static class CatalogHttpRoleCases
{
    private sealed record UserBinding(long UserRoleId, int UserId, int RoleId);
    private sealed record RoleBinding(long RolePermissionId, int RoleId, string PermissionKey);
    private sealed record Bindings(UserBinding[] UserRoles, RoleBinding[] RolePermissions);
    private static async Task<Bindings> BindingRows(CatalogHttpContext f) => new(
        (await f.Rows("UserRoles")).Select(x => new UserBinding((long)x["UserRoleId"]!, (int)x["UserId"]!, (int)x["RoleId"]!)).ToArray(),
        (await f.Rows("RolePermissions")).Select(x => new RoleBinding((long)x["RolePermissionId"]!, (int)x["RoleId"]!, (string)x["PermissionKey"]!)).ToArray());
    private static bool RoleKeys(Bindings rows, State s, string[] keys) => rows.RolePermissions.Where(x => x.RoleId == s.RoleId)
        .Select(x => x.PermissionKey).Order(StringComparer.Ordinal).SequenceEqual(keys.Order(StringComparer.Ordinal));
    private static bool Membership(Bindings rows, State s, bool exists) => rows.UserRoles.Where(x => x.UserId == s.RoleActor.Id).Select(x => x.RoleId)
        .SequenceEqual(exists ? [s.RoleId] : []);
    private static bool OtherBindings(Bindings before, Bindings after, State s) =>
        Same(before.UserRoles.Where(x => x.UserId != s.RoleActor.Id).ToArray(), after.UserRoles.Where(x => x.UserId != s.RoleActor.Id).ToArray()) &&
        Same(before.RolePermissions.Where(x => x.RoleId != s.RoleId).ToArray(), after.RolePermissions.Where(x => x.RoleId != s.RoleId).ToArray());
    private static Task<Response> SetRoleKeys(CatalogHttpContext f, State s, string[] keys) =>
        f.Service(f.Admin, "Administration/RolePermission/Update", new { RoleID = s.RoleId, Permissions = keys }, "setup/native-role-permission-transition");
    private static Task<Response> SetMembership(CatalogHttpContext f, State s, bool assigned) =>
        f.Service(f.Admin, "Administration/UserRole/Update", new { UserID = s.RoleActor.Id, Roles = assigned ? new[] { s.RoleId } : [] }, "setup/native-membership-transition");
    public static async Task Run(CatalogHttpContext f, State s)
    {
        s.RoleActor = await f.NewActor("role scope");
        var created = await f.Service(f.Admin, "Administration/Role/Create", E(("Entity", E(("RoleName", "Http scope role")))), "S/role/native-setup/create-role");
        s.RoleId = EntityId(created); s.RoleGrant = await f.Grant(s.RoleActor.Id, s.A, false);
        var users = await f.Rows("Users", "\"UserId\"=@id", PostgresDatabase.P("id", s.RoleActor.Id));
        var roles = await f.Rows("Roles", "\"RoleId\"=@id", PostgresDatabase.P("id", s.RoleId));
        var initialGrant = await f.Stored("UserWarehouseGrant", s.RoleGrant);
        f.Check("S", "role/native-setup", "native-writes", created.Result.Success && users.Length == 1 &&
            StoredMatches(users[0], E(("Username", s.RoleActor.Username), ("IsActive", (short)1), ("Source", "site"))) && roles.Length == 1 &&
            StoredMatches(roles[0], E(("RoleId", s.RoleId), ("RoleName", "Http scope role"))) &&
            StoredMatches(initialGrant, E(("Id", s.RoleGrant), ("UserId", s.RoleActor.Id), ("WarehouseId", s.A), ("AllWarehouses", false))),
            "Native user/role/specific grant writes, one actor login", new { created.Observation, users, roles, initialGrant, cookie = Cookie(s.RoleActor) });
        var denial = await f.Call("Warehouse", "List", E(), "S/role/native-setup/initial-denial", s.RoleActor.Session);
        f.Check("S", "role/native-setup", "initial-denial", Error(denial, "AccessDenied") && SameClient(s.RoleActor, denial), "Scope alone cannot supply functional permission", denial.Observation);
        var permissions = await SetRoleKeys(f, s, s.RoleKeys); var membership = await SetMembership(f, s, true);
        f.Check("S", "role/native-setup", "native-assignment", permissions.Result.Success && membership.Result.Success,
            new { permissions = s.RoleKeys, roles = new[] { s.RoleId } }, new { permissions = permissions.Observation, membership = membership.Observation });
        var bindings = await BindingRows(f);
        f.Check("S", "role/native-setup", "storage", RoleKeys(bindings, s, s.RoleKeys) && Membership(bindings, s, true) &&
            (await f.Rows("UserPermissions", "\"UserId\"=@id", PostgresDatabase.P("id", s.RoleActor.Id))).Length == 0,
            "Exact role permission keys and one membership; no direct permission shortcut", bindings);
        await ManageTransitions(f, s);
        var warmRead = await RoleRead(f, s, "role/warm-read");
        await RoleWrite(f, s, "role/warm-write", "role-before-rename");
        var before = await BindingRows(f); var roleBefore = await f.Rows("Roles"); var grantBefore = await f.Rows("UserWarehouseGrant");
        f.Check("S", "role/bindings-before", "tuples", RoleKeys(before, s, s.RoleKeys) && Membership(before, s, true) &&
            before.UserRoles.Where(x => x.UserId == s.RoleActor.Id).All(x => x.UserRoleId > 0) &&
            before.RolePermissions.Where(x => x.RoleId == s.RoleId).All(x => x.RolePermissionId > 0) && SameClient(s.RoleActor, warmRead),
            "Sorted exact UserRoleId/UserId/RoleId and RolePermissionId/RoleId/PermissionKey tuples after warm native requests", before);
        var renamed = await f.Service(f.Admin, "Administration/Role/Update", E(("EntityId", s.RoleId), ("Entity", E(("RoleName", "Http scope role renamed")))), "S/role/native-rename/update");
        f.Check("S", "role/native-rename", "update", renamed.Result.Success, "200 native rename", renamed.Observation);
        var retrieve = await f.Service(f.Admin, "Administration/Role/Retrieve", E(("EntityId", s.RoleId)), "S/role/native-rename/retrieve");
        f.Check("S", "role/native-rename", "retrieve", retrieve.Result.Success && JsonMatches(Entity(retrieve), E(("RoleId", s.RoleId), ("RoleName", "Http scope role renamed"))),
            new { roleId = s.RoleId, roleName = "Http scope role renamed" }, retrieve.Observation);
        f.Check("S", "role/native-rename", "cookie", SameClient(s.RoleActor) && s.RoleActor.Session.SameInitialCookie,
            "Original role actor has not logged in or refreshed; admin performed rename", Cookie(s.RoleActor));
        var after = await BindingRows(f); var roleAfter = await f.Rows("Roles");
        f.Check("S", "role/bindings-after", "tuples", Same(before, after) && Same(grantBefore, await f.Rows("UserWarehouseGrant")) &&
            Same(roleBefore.Select(x => (int)x["RoleId"]! == s.RoleId ? Merge(x, ("RoleName", "Http scope role renamed")) : x).ToArray(), roleAfter),
            "All binding tuples including original IDs unchanged; only the intended RoleName changes", new { before, after, roleBefore, roleAfter });
        // Deliberately no SessionStatus, relogin, direct grant mutation or cache
        // reset between rename and the immediate requests that expose the defect.
        await RoleRead(f, s, "role/renamed-read");
        await RoleWrite(f, s, "role/renamed-write", "role-after-rename");
        var refresh = await f.Status(s.RoleActor.Session);
        f.Check("S", "role/renamed-refresh", "authorization", Authorization(refresh, s.RoleActor.Id, s.RoleKeys),
            new { permissions = s.RoleKeys, isAdmin = false, noRolesArray = true }, new { refresh.Observation, safeProjection = refresh.Result.Json });
        f.Check("S", "role/renamed-refresh", "scope", ScopeRefresh(refresh, s.RoleActor.Id, await Choices(f, [s.A])), "Separate real refresh returns exactly A", new { refresh.Observation, safeProjection = refresh.Result.Json });
        f.Check("S", "role/renamed-refresh", "cookie", SameClient(s.RoleActor, refresh), "Original actor client and initial request cookie", Cookie(s.RoleActor, refresh));
        var referencedBefore = await BindingRows(f); var rolesBefore = await f.Rows("Roles");
        var deleted = await f.Service(f.Admin, "Administration/Role/Delete", E(("EntityId", s.RoleId)), "S/role/referenced-delete");
        f.Check("S", "role/referenced-delete", "error", Error(deleted, "RelatedRecordExist"), "Native RelatedRecordExist is required while dependencies remain", deleted.Observation);
        var referencedAfter = await BindingRows(f);
        f.Check("S", "role/referenced-delete", "bindings", Same(referencedBefore, referencedAfter) && Same(rolesBefore, await f.Rows("Roles")),
            "Role and complete binding tuples preserved on referenced deletion", new { referencedBefore, referencedAfter });
        foreach (var kind in new[] { "role-permission", "membership" }) foreach (var enabled in new[] { false, true }) await Transition(f, s, kind, enabled);
        foreach (var enabled in new[] { false, true }) await DirectPermission(f, s, enabled);
        await GrantTransitions(f, s);
        await AccountTransitions(f, s);
    }
    private static async Task<Response> RoleRead(CatalogHttpContext f, State s, string child)
    {
        var list = await f.Call("Warehouse", "List", E(), "S/" + child + "/list", s.RoleActor.Session);
        f.Check("S", child, "list", Selection(list, [s.A]), "200 and exactly A with role-derived permission", list.Observation);
        var retrieve = await f.Call("Warehouse", "Retrieve", E(("EntityId", s.A)), "S/" + child + "/retrieve", s.RoleActor.Session);
        f.Check("S", child, "retrieve", retrieve.Result.Success && JsonMatches(Entity(retrieve), E(("Id", s.A), ("Name", "Http scope A"))), new { id = s.A, name = "Http scope A" }, retrieve.Observation);
        f.Check("S", child, "cookie", SameClient(s.RoleActor, list, retrieve), "Same client, first login and initial request cookie; renewal disposition retained", Cookie(s.RoleActor, list, retrieve));
        return list;
    }
    private static async Task RoleWrite(CatalogHttpContext f, State s, string child, string description)
    {
        var before = await f.Rows("Warehouse"); var counters = await f.Rows("NumberSequence");
        var response = await f.Call("Warehouse", "Update", E(("EntityId", s.A), ("Entity", E(("Description", description)))), "S/" + child, s.RoleActor.Session);
        f.Check("S", child, "response", response.Result.Success, "200 committed role-authorized update", response.Observation);
        var after = await f.Rows("Warehouse");
        f.Check("S", child, "storage", Same(before.Select(x => (int)x["Id"]! == s.A ? Merge(x, ("Description", description)) : x).ToArray(), after) && Same(counters, await f.Rows("NumberSequence")),
            new { id = s.A, description, allOtherRowsUnchanged = true }, new { before, after });
        f.Check("S", child, "cookie", SameClient(s.RoleActor, response), "Same initial cookie; actual committed write warms role authorization", Cookie(s.RoleActor, response));
    }
    private static async Task ManageTransitions(CatalogHttpContext f, State s)
    {
        var before = await BindingRows(f); var grants = await f.Rows("UserWarehouseGrant"); var keys = s.RoleKeys.Where(x => x != "Warehouse:ManageScope").ToArray();
        var revoked = await SetRoleKeys(f, s, keys); if (!revoked.Result.Success) throw new InvalidOperationException("Native ManageScope role revocation failed.");
        List<object> denies = []; bool pass = true; var dataBefore = await f.Snapshot("UserWarehouseGrant", "Warehouse");
        foreach (var action in new[] { "Create", "Retrieve", "List", "Update", "Delete" })
        {
            var response = await f.Call("UserWarehouseGrant", action, ActionBody("UserWarehouseGrant", action, s.RoleGrant,
                E(("UserId", s.Target.Id), ("WarehouseId", s.B), ("AllWarehouses", false))), "S/manage/revoke/grant-" + action, s.RoleActor.Session);
            var good = Error(response, "AccessDenied"); pass &= good; denies.Add(new { action, good, response.Observation });
        }
        f.Check("S", "manage/revoke", "grant-denied", pass && dataBefore == await f.Snapshot("UserWarehouseGrant", "Warehouse"), "All five grant actions deny without mutation", denies);
        foreach (var script in new[] { false, true })
        {
            var lookup = await ManageLookup(f, s.RoleActor, s, script, false, "S/manage/revoke");
            f.Check("S", "manage/revoke", script ? "lookup-script-denied" : "lookup-json-denied", lookup.Passed, "Native 403, exactly empty body, private/no-store, no capability header", lookup.Actual);
        }
        var read = await f.Call("Warehouse", "List", E(), "S/manage/revoke/warehouse-read", s.RoleActor.Session);
        f.Check("S", "manage/revoke", "warehouse-read", Selection(read, [s.A]), "Operational View remains functional", read.Observation);
        await Mutation(f, "manage/revoke", "warehouse-write", s.RoleActor.Session, "Update", s.A, "manage-revoked-operational-write", null);
        var refresh = await f.Status(s.RoleActor.Session);
        f.Check("S", "manage/revoke", "refresh", Authorization(refresh, s.RoleActor.Id, keys) && ScopeRefresh(refresh, s.RoleActor.Id, await Choices(f, [s.A])) && SameClient(s.RoleActor, read, refresh),
            new { permissions = keys, ids = new[] { s.A } }, new { refresh.Observation, safeProjection = refresh.Result.Json, cookie = Cookie(s.RoleActor, read, refresh) });
        var after = await BindingRows(f);
        f.Check("S", "manage/revoke", "bindings", Same(before.UserRoles, after.UserRoles) && OtherBindings(before, after, s) && RoleKeys(after, s, keys) && Same(grants, await f.Rows("UserWarehouseGrant")),
            "Only the ManageScope role-permission binding removed; membership and grants unchanged", new { before, after, grants });
        before = after; var restored = await SetRoleKeys(f, s, s.RoleKeys); if (!restored.Result.Success) throw new InvalidOperationException("Native ManageScope role restoration failed.");
        var crud = await GrantCrud(f, s.RoleActor, s, "manage/restore");
        f.Check("S", "manage/restore", "grant-crud", crud.Passed, "Five grant endpoints resume on original client", crud.Actual);
        foreach (var script in new[] { false, true })
        {
            var lookup = await ManageLookup(f, s.RoleActor, s, script, true, "S/manage/restore");
            f.Check("S", "manage/restore", script ? "lookup-script" : "lookup-json", lookup.Passed, "Exact administrative lookup identities accessible again", lookup.Actual);
        }
        refresh = await f.Status(s.RoleActor.Session);
        f.Check("S", "manage/restore", "refresh", Authorization(refresh, s.RoleActor.Id, s.RoleKeys) && ScopeRefresh(refresh, s.RoleActor.Id, await Choices(f, [s.A])) && SameClient(s.RoleActor, refresh),
            new { permissions = s.RoleKeys, ids = new[] { s.A } }, new { refresh.Observation, safeProjection = refresh.Result.Json });
        after = await BindingRows(f);
        f.Check("S", "manage/restore", "bindings", Same(before.UserRoles, after.UserRoles) && OtherBindings(before, after, s) && RoleKeys(after, s, s.RoleKeys) && Same(grants, await f.Rows("UserWarehouseGrant")),
            "Restored key with native identity; membership/grants unchanged", new { before, after, grants });
    }
    private static async Task Transition(CatalogHttpContext f, State s, string kind, bool enabled)
    {
        var child = kind + (enabled ? "/restore" : "/revoke"); var before = await BindingRows(f); var grants = await f.Rows("UserWarehouseGrant");
        var changed = kind == "membership" ? await SetMembership(f, s, enabled) : await SetRoleKeys(f, s, enabled ? s.RoleKeys : []);
        if (!changed.Result.Success) throw new InvalidOperationException("Native role lifecycle mutation failed: " + child);
        var read = await f.Call("Warehouse", "List", E(), "S/" + child + "/read", s.RoleActor.Session);
        f.Check("S", child, "read", enabled ? Selection(read, [s.A]) : Error(read, "AccessDenied"), enabled ? "200/A" : "400/AccessDenied", read.Observation);
        await Mutation(f, child, "write", s.RoleActor.Session, "Update", s.A, child, enabled ? null : "AccessDenied");
        var refresh = await f.Status(s.RoleActor.Session);
        f.Check("S", child, "refresh", Authorization(refresh, s.RoleActor.Id, enabled ? s.RoleKeys : []) && ScopeRefresh(refresh, s.RoleActor.Id, await Choices(f, enabled ? [s.A] : [])),
            new { permissions = enabled ? s.RoleKeys : [], warehouseIds = enabled ? new[] { s.A } : [] }, new { refresh.Observation, safeProjection = refresh.Result.Json });
        var after = await BindingRows(f);
        var exact = OtherBindings(before, after, s) && Same(grants, await f.Rows("UserWarehouseGrant")) && (kind == "membership"
            ? Same(before.RolePermissions, after.RolePermissions) && Membership(after, s, enabled)
            : Same(before.UserRoles, after.UserRoles) && RoleKeys(after, s, enabled ? s.RoleKeys : []));
        f.Check("S", child, "bindings", exact, "Exact intended membership/permission transition, other binding tuples and grants unchanged", new { before, after, grants });
        f.Check("S", child, "cookie", SameClient(s.RoleActor, read, refresh), "Next-request role semantics on same authenticated client", Cookie(s.RoleActor, read, refresh));
    }
    private static async Task DirectPermission(CatalogHttpContext f, State s, bool enabled)
    {
        var child = "direct-permission/" + (enabled ? "restore" : "revoke"); var before = await f.Rows("UserPermissions"); var roleBindings = await BindingRows(f);
        var expected = enabled ? OperationalPermissions : OperationalPermissions.Where(x => x != "Warehouse:Update").ToArray();
        await f.Permissions(s.Actor, expected);
        var read = await f.Call("Warehouse", "List", E(), "S/" + child + "/read", s.Actor.Session);
        f.Check("S", child, "read", Selection(read, [s.A]), "View remains, scope exactly A", read.Observation);
        await Mutation(f, child, "write", s.Actor.Session, "Update", s.A, child, enabled ? null : "AccessDenied");
        var refresh = await f.Status(s.Actor.Session);
        f.Check("S", child, "refresh", Authorization(refresh, s.Actor.Id, expected) && ScopeRefresh(refresh, s.Actor.Id, await Choices(f, [s.A])),
            new { permissions = expected, ids = new[] { s.A } }, new { refresh.Observation, safeProjection = refresh.Result.Json });
        var after = await f.Rows("UserPermissions");
        f.Check("S", child, "bindings", Same(before.Where(x => (int)x["UserId"]! != s.Actor.Id).ToArray(), after.Where(x => (int)x["UserId"]! != s.Actor.Id).ToArray()) &&
            Same(roleBindings, await BindingRows(f)) && after.Where(x => (int)x["UserId"]! == s.Actor.Id).All(x => (bool)x["Granted"]!) &&
            after.Where(x => (int)x["UserId"]! == s.Actor.Id).Select(x => (string)x["PermissionKey"]!).Order(StringComparer.Ordinal).SequenceEqual(expected.Order(StringComparer.Ordinal)),
            "Exact direct permission vector; unrelated user tuples and all role bindings unchanged", new { before, after, roleBindings });
        f.Check("S", child, "cookie", SameClient(s.Actor, read, refresh), "Original direct-permission actor client and cookie", Cookie(s.Actor, read, refresh));
    }
    private static async Task GrantTransitions(CatalogHttpContext f, State s)
    {
        var bindings = await BindingRows(f); var grants = await f.Rows("UserWarehouseGrant");
        var removedId = s.RoleGrant; await f.Delete("UserWarehouseGrant", removedId); s.RoleGrant = 0;
        await ReadSet(f, "grant/revoke", s.RoleActor.Session, s.RoleActor.Id, [], s.A);
        await Mutation(f, "grant/revoke", "write", s.RoleActor.Session, "Update", s.A, "no grant write", "EntityNotFound");
        var after = await f.Rows("UserWarehouseGrant");
        f.Check("S", "grant/revoke", "bindings", Same(bindings, await BindingRows(f)) && Same(grants.Where(x => (int)x["Id"]! != removedId).ToArray(), after),
            "Only the scope grant removed; functional permission tuples untouched", new { bindings, grants, after });
        f.Check("S", "grant/revoke", "cookie", SameClient(s.RoleActor) && s.RoleActor.Session.SameInitialCookie, "Still original authenticated client despite empty scope", Cookie(s.RoleActor));
        s.RoleGrant = await f.Grant(s.RoleActor.Id, s.A, false);
        var read = await f.Call("Warehouse", "List", E(), "S/grant/restore/read", s.RoleActor.Session);
        f.Check("S", "grant/restore", "read", Selection(read, [s.A]), "Next native read sees restored A grant", read.Observation);
        await Mutation(f, "grant/restore", "write", s.RoleActor.Session, "Update", s.A, "scope-restored", null);
        var refresh = await f.Status(s.RoleActor.Session);
        f.Check("S", "grant/restore", "refresh", Authorization(refresh, s.RoleActor.Id, s.RoleKeys) && ScopeRefresh(refresh, s.RoleActor.Id, await Choices(f, [s.A])),
            "Original permissions plus restored A scope", new { refresh.Observation, safeProjection = refresh.Result.Json });
        var restored = await f.Rows("UserWarehouseGrant");
        f.Check("S", "grant/restore", "bindings", Same(bindings, await BindingRows(f)) && s.RoleGrant != removedId &&
            Same(after, restored.Where(x => (int)x["Id"]! != s.RoleGrant).ToArray()) && StoredMatches(await f.Stored("UserWarehouseGrant", s.RoleGrant), E(("UserId", s.RoleActor.Id), ("WarehouseId", s.A), ("AllWarehouses", false))),
            "New exact specific grant, unchanged functional tuples", new { s.RoleGrant, removedId, bindings, restored });
        f.Check("S", "grant/restore", "cookie", SameClient(s.RoleActor, read, refresh), "Same client; no relogin to observe restored scope", Cookie(s.RoleActor, read, refresh));
    }
    private static async Task AccountTransitions(CatalogHttpContext f, State s)
    {
        var bindings = await BindingRows(f); var business = await f.Snapshot("Warehouse", "UserWarehouseGrant");
        var inactive = await f.Service(f.Admin, "Administration/User/Update", E(("EntityId", s.RoleActor.Id), ("Entity", E(("IsActive", 0)))), "S/account/deactivate/native-update");
        if (!inactive.Result.Success) throw new InvalidOperationException("Native account deactivation failed.");
        var denied = await f.Call("Warehouse", "Update", E(("EntityId", s.A), ("Entity", E(("Description", "inactive cannot write")))), "S/account/deactivate/next-request", s.RoleActor.Session);
        f.Check("S", "account/deactivate", "error", Error(denied, "NotLoggedIn", status: 401) && denied.Result.SessionError == "AccountInactive" && denied.Result.Cache == "no-store",
            "401/NotLoggedIn, AccountInactive header, no-store on pre-existing session request", denied.Observation);
        var user = (await f.Rows("Users", "\"UserId\"=@id", PostgresDatabase.P("id", s.RoleActor.Id))).Single();
        f.Check("S", "account/deactivate", "storage", Convert.ToInt32(user["IsActive"]) == 0 && business == await f.Snapshot("Warehouse", "UserWarehouseGrant") && Same(bindings, await BindingRows(f)),
            "Inactive account, unchanged Warehouses/grants/binding tuples/counters", new { user, bindings, business });
        f.Check("S", "account/deactivate", "cookie", denied.Result.RequestUsedInitialCookie && denied.Result.RequestHadAuthCookie && denied.Result.AuthCookieSet &&
            denied.Result.AuthCookieChanged && !denied.Result.ResponseHasAuthCookie && !s.RoleActor.Session.AuthenticatedCookie && s.RoleActor.Session.LoginCalls == 1,
            "Native signout expires the previously authenticated cookie", Cookie(s.RoleActor, denied));
        var again = await f.Call("Warehouse", "List", E(), "S/account/after-signout/service", s.RoleActor.Session);
        f.Check("S", "account/after-signout", "service", Error(again, "NotLoggedIn", status: 401) && again.Result.SessionError == "NotLoggedIn", "Subsequent signed-out request is anonymous", again.Observation);
        var status = await f.Status(s.RoleActor.Session, "");
        f.Check("S", "account/after-signout", "status", status.Result.Success && status.Result.Json.GetProperty("UserId").GetString() == "" &&
            !status.Result.Json.TryGetProperty("UserData", out _) && !status.Result.Json.TryGetProperty("Warehouses", out _), "Passive status reveals no authenticated/cross-account payload",
            new { status.Observation, safeProjection = status.Result.Json });
        f.Check("S", "account/after-signout", "cookie", !s.RoleActor.Session.AuthenticatedCookie && !again.Result.RequestHadAuthCookie && !status.Result.RequestHadAuthCookie && s.RoleActor.Session.LoginCalls == 1,
            "Same client stays signed out without replacement login", Cookie(s.RoleActor, again, status));
        var active = await f.Service(f.Admin, "Administration/User/Update", E(("EntityId", s.RoleActor.Id), ("Entity", E(("IsActive", 1)))), "S/account/reactivate/native-update");
        if (!active.Result.Success) throw new InvalidOperationException("Native account reactivation failed.");
        var stillOut = await f.Call("Warehouse", "List", E(), "S/account/reactivate/same-client", s.RoleActor.Session);
        f.Check("S", "account/reactivate", "same-client", Error(stillOut, "NotLoggedIn", status: 401) && !stillOut.Result.RequestHadAuthCookie && !s.RoleActor.Session.AuthenticatedCookie && s.RoleActor.Session.LoginCalls == 1,
            "Reactivation cannot revive an already signed-out cookie", new { stillOut.Observation, cookie = Cookie(s.RoleActor, stillOut) });
        using var fresh = f.NewSession(); var login = await fresh.Login(s.RoleActor.Username, f.Database.Password, s.RoleActor.Id, f.Token);
        var freshRead = await f.Call("Warehouse", "List", E(), "S/account/reactivate/fresh-login-control", fresh);
        f.Check("S", "account/reactivate", "fresh-login", login.Success && fresh.AuthenticatedCookie && fresh.LoginCalls == 1 && Selection(freshRead, [s.A]) && freshRead.Result.RequestUsedInitialCookie,
            "Separately labeled new native login restores access; this is a new authentication context", new { client = "fresh-login-control", login = login.Observation, freshRead.Observation, originalClientStillSignedOut = !s.RoleActor.Session.AuthenticatedCookie });
        user = (await f.Rows("Users", "\"UserId\"=@id", PostgresDatabase.P("id", s.RoleActor.Id))).Single();
        f.Check("S", "account/reactivate", "storage", Convert.ToInt32(user["IsActive"]) == 1 && business == await f.Snapshot("Warehouse", "UserWarehouseGrant") && Same(bindings, await BindingRows(f)),
            "Only active status restored; no scope/binding/business mutation", new { user, bindings, business });
    }
    public static async Task Finish(CatalogHttpContext f, State s)
    {
        const string child = "cleanup/native-role-dependencies";
        await f.Delete("UserWarehouseGrant", s.RoleGrant); s.RoleGrant = 0;
        await f.Delete("UserWarehouseGrant", s.ActorGrant); s.ActorGrant = 0;
        var grants = await f.Rows("UserWarehouseGrant");
        f.Check("S", child, "grant", grants.All(x => (int)x["UserId"]! != s.RoleActor.Id && (x["WarehouseId"] == null || (int)x["WarehouseId"]! != s.A)),
            "Owned role and direct-actor specific grants cleared natively before dependent deletes", grants);
        var membership = await SetMembership(f, s, false); var afterMembership = await BindingRows(f);
        f.Check("S", child, "membership", membership.Result.Success && Membership(afterMembership, s, false), "Native UserRole.Update empty vector removes role membership", new { membership.Observation, afterMembership });
        var permissions = await SetRoleKeys(f, s, []); var afterPermissions = await BindingRows(f);
        f.Check("S", child, "permissions", permissions.Result.Success && RoleKeys(afterPermissions, s, []), "Native RolePermission.Update empty vector clears role permissions", new { permissions.Observation, afterPermissions });
        var role = await f.Service(f.Admin, "Administration/Role/Delete", E(("EntityId", s.RoleId)), "S/" + child + "/role");
        f.Check("S", child, "role", role.Result.Success && (await f.Rows("Roles", "\"RoleId\"=@id", PostgresDatabase.P("id", s.RoleId))).Length == 0,
            "Native Role.Delete succeeds after actual dependencies are absent", role.Observation);
        var user = await f.Service(f.Admin, "Administration/User/Delete", E(("EntityId", s.RoleActor.Id)), "S/" + child + "/user");
        f.Check("S", child, "user", user.Result.Success && (await f.Rows("Users", "\"UserId\"=@id", PostgresDatabase.P("id", s.RoleActor.Id))).Length == 0 &&
            (await f.Rows("UserPermissions", "\"UserId\"=@id", PostgresDatabase.P("id", s.RoleActor.Id))).Length == 0,
            "Native User.Delete hard-deletes this dependency-cleared fixture identity", user.Observation);
        await f.Delete("Warehouse", s.A); await f.Delete("Warehouse", s.B);
        var warehouses = await f.Rows("Warehouse");
        f.Check("S", child, "warehouses", warehouses.All(x => (int)x["Id"]! != s.A && (int)x["Id"]! != s.B), "Dependency-cleared native deletes remove both scope warehouses", warehouses);
        f.Book.Complete("S");
    }
}
