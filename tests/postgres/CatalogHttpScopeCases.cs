using System.Globalization;
using System.Text.Json;
using Npgsql;
using static PostgresFixture.CatalogHttpContext;

namespace PostgresFixture;

internal static class CatalogHttpScopeCases
{
    internal sealed class State(int a, int b, Actor actor, Actor target)
    {
        public int A { get; } = a;
        public int B { get; } = b;
        public Actor Actor { get; } = actor;
        public Actor Target { get; } = target;
        public int ActorGrant { get; set; }
        public Actor RoleActor { get; set; } = null!;
        public int RoleId { get; set; }
        public int RoleGrant { get; set; }
        public string[] RoleKeys { get; } = ["Warehouse:View", "Warehouse:Update", "Warehouse:Export", "Warehouse:ManageScope"];
    }
    public static async Task<State> Start(CatalogHttpContext f)
    {
        var a = await f.Create("Warehouse", f.Payload("Warehouse", "Http scope A"));
        var b = await f.Create("Warehouse", f.Payload("Warehouse", "Http scope B"));
        var actor = await f.NewActor("direct scope", OperationalPermissions);
        var target = await f.NewActor("scope administration target");
        var s = new State(a, b, actor, target);
        await f.RemoveAdminScope();
        await ReadSet(f, "scope/admin-no-grant", f.Admin, f.Database.AdminId, [], a);
        await DeniedScopeWrites(f, "scope/admin-no-grant", f.Admin, a);
        await f.EnsureAdminScope();
        await ReadSet(f, "scope/ordinary-no-grant", actor.Session, actor.Id, [], a);
        await DeniedScopeWrites(f, "scope/ordinary-no-grant", actor.Session, a);
        s.ActorGrant = await f.Grant(actor.Id, a, false);
        await ReadSet(f, "scope/specific-A", actor.Session, actor.Id, [a], a);
        await Mutation(f, "scope/specific-A", "update-visible", actor.Session, "Update", a, "specific-visible", null);
        await Mutation(f, "scope/specific-A", "update-hidden", actor.Session, "Update", b, "hidden-change", "EntityNotFound");
        await Mutation(f, "scope/specific-A", "delete-hidden", actor.Session, "Delete", b, "", "EntityNotFound");
        await Mutation(f, "scope/specific-A", "create-denied", actor.Session, "Create", 0, "Http specific cannot create", "WarehouseScopeDenied");
        await f.Delete("UserWarehouseGrant", s.ActorGrant); s.ActorGrant = await f.Grant(actor.Id, null, true);
        await ReadSet(f, "scope/all", actor.Session, actor.Id, await AllIds(f), a);
        var created = await Mutation(f, "scope/all", "create", actor.Session, "Create", 0, "Http all-scope temporary", null);
        await Mutation(f, "scope/all", "update", actor.Session, "Update", created, "all-scope-updated", null);
        await Mutation(f, "scope/all", "delete", actor.Session, "Delete", created, "", null);
        var specific = await f.Grant(actor.Id, a, false);
        await TransitionRead(f, "scope/both", "coexist", actor, await AllIds(f), [s.ActorGrant, specific]);
        await f.Delete("UserWarehouseGrant", s.ActorGrant); s.ActorGrant = specific;
        await TransitionRead(f, "scope/both", "remove-all", actor, [a], [specific]);
        var all = await f.Grant(actor.Id, null, true); await f.Delete("UserWarehouseGrant", specific); s.ActorGrant = all;
        await TransitionRead(f, "scope/both", "restore-all-remove-specific", actor, await AllIds(f), [all]);
        foreach (var action in new[] { "Retrieve", "Update", "Delete" })
            await Missing(f, "scope/all-missing", action, actor.Session, action, int.MaxValue);
        await f.Delete("UserWarehouseGrant", all); s.ActorGrant = await f.Grant(actor.Id, a, false);
        foreach (var action in new[] { "Retrieve", "Update", "Delete" })
        {
            await Missing(f, "scope/hidden-missing-equivalence", action + ".hidden", actor.Session, action, b);
            await Missing(f, "scope/hidden-missing-equivalence", action + ".missing", actor.Session, action, int.MaxValue);
        }
        await Filters(f, s);
        await SharedMaster(f);
        await FunctionalPermissions(f, s);
        await GrantPatches(f, s);
        await ManageOnly(f, s);
        await SessionQueries(f, s);
        await CatalogHttpRoleCases.Run(f, s);
        return s;
    }
    internal static async Task<int[]> AllIds(CatalogHttpContext f) => (await f.Rows("Warehouse")).Select(x => (int)x["Id"]!).ToArray();
    internal static async Task<Dictionary<string, object?>[]> Choices(CatalogHttpContext f, int[] ids)
    {
        await using var connection = await f.Database.Open(f.Token);
        await using var command = new NpgsqlCommand("SELECT \"Id\",\"Name\" FROM dbo.\"Warehouse\" WHERE \"Id\"=ANY(@ids) ORDER BY \"Name\",\"Id\"", connection);
        command.Parameters.AddWithValue("ids", ids); await using var reader = await command.ExecuteReaderAsync(f.Token);
        List<Dictionary<string, object?>> rows = []; while (await reader.ReadAsync(f.Token)) rows.Add(E(("Id", reader.GetInt32(0)), ("Name", reader.GetString(1))));
        return rows.ToArray();
    }
    internal static bool ScopeRefresh(Response response, int user, Dictionary<string, object?>[] expected) =>
        response.Result.Success && response.Result.Json.GetProperty("UserId").GetString() == user.ToString(CultureInfo.InvariantCulture) &&
        response.Result.Json.TryGetProperty("Warehouses", out var rows) && rows.ValueKind == JsonValueKind.Array && rows.GetArrayLength() == expected.Length &&
        rows.EnumerateArray().Select((row, index) => JsonMatches(row, expected[index])).All(x => x);
    internal static bool Authorization(Response response, int user, string[] expected)
    {
        if (!response.Result.Success || !response.Result.Json.TryGetProperty("UserData", out var data) || data.GetProperty("UserId").GetInt32() != user ||
            data.GetProperty("IsAdmin").GetBoolean() || data.TryGetProperty("Roles", out _) || !data.GetProperty("Permissions").EnumerateObject()
                .Where(x => x.Value.GetBoolean()).Select(x => x.Name).Order(StringComparer.Ordinal).SequenceEqual(expected.Order(StringComparer.Ordinal)) ||
            !response.Result.Json.TryGetProperty("DeniedServiceActions", out var denied)) return false;
        var routes = denied.EnumerateArray().Select(x => x.GetString()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var action in new[] { "Create", "Update", "Delete", "ListExcel" })
        {
            var needed = action == "ListExcel" ? new[] { "Warehouse:View", "Warehouse:Export" } : new[] { "Warehouse:" + action };
            if (routes.Contains("Services/MasterData/Warehouse/" + action) != needed.Any(key => !expected.Contains(key, StringComparer.Ordinal))) return false;
        }
        return true;
    }
    internal static object Cookie(Actor actor, params Response[] responses) => new
    {
        actor.Id, actor.Username, actor.Session.LoginCalls, actor.Session.AuthenticatedCookie, actor.Session.SameInitialCookie,
        requests = responses.Select(x => new { x.Result.RequestHadAuthCookie, x.Result.RequestUsedInitialCookie, x.Result.AuthCookieSet, x.Result.AuthCookieChanged, x.Result.ResponseHasAuthCookie }).ToArray()
    };
    internal static bool SameClient(Actor actor, params Response[] responses) => actor.Session.LoginCalls == 1 && actor.Session.AuthenticatedCookie &&
        responses.All(x => x.Result.RequestHadAuthCookie && x.Result.RequestUsedInitialCookie);
    internal static async Task ReadSet(CatalogHttpContext f, string child, HttpCases.Session session, int user, int[] ids, int retrieveId, bool functional = true)
    {
        var before = await f.Snapshot("Warehouse", "UserWarehouseGrant"); var expected = await Choices(f, ids);
        var list = await f.Call("Warehouse", "List", E(("Sort", new[] { "Id" })), "S/" + child + "/list", session);
        f.Check("S", child, "list", functional ? Selection(list, ids) : Error(list, "AccessDenied"), functional ? new { ids } : "400/AccessDenied", list.Observation);
        var retrieve = await f.Call("Warehouse", "Retrieve", E(("EntityId", retrieveId)), "S/" + child + "/retrieve", session);
        var retrieved = functional && ids.Contains(retrieveId) ? retrieve.Result.Success && JsonMatches(Entity(retrieve), E(("Id", retrieveId), ("Name", (await f.Stored("Warehouse", retrieveId))["Name"]))) :
            Error(retrieve, functional ? "EntityNotFound" : "AccessDenied");
        f.Check("S", child, "retrieve", retrieved, functional && ids.Contains(retrieveId) ? "200 visible identity/name" : functional ? "400/EntityNotFound" : "400/AccessDenied", retrieve.Observation);
        var summary = await f.Call("Warehouse", "Summary", E(), "S/" + child + "/summary", session);
        f.Check("S", child, "summary", functional ? summary.Result.Success && summary.Result.Json.GetProperty("TotalCount").GetInt32() == ids.Length : Error(summary, "AccessDenied"),
            functional ? new { totalCount = ids.Length } : "400/AccessDenied", summary.Observation);
        var selection = await f.Call("Warehouse", "List", E(("ColumnSelection", "Lookup"), ("Sort", new[] { "Id" })), "S/" + child + "/selection", session);
        f.Check("S", child, "selection", functional ? Selection(selection, ids) : Error(selection, "AccessDenied"), functional ? new { ids } : "400/AccessDenied", selection.Observation);
        var export = await f.Export(session, "Warehouse", E(("ExportColumns", new[] { "Name" }), ("Sort", new[] { "Name", "Id" })), "S/" + child + "/export", "en-US");
        object workbook = export.Observation;
        f.Check("S", child, "export", functional ? Workbook(export, "Name", expected.Select(x => (string?)x["Name"]).ToArray(), out workbook) : Error(export, "AccessDenied"),
            functional ? expected : "400/AccessDenied", workbook);
        var refresh = await f.Status(session); var after = await f.Snapshot("Warehouse", "UserWarehouseGrant");
        f.Check("S", child, "refresh", ScopeRefresh(refresh, user, expected) && before == after,
            new { expected, readSideEffects = false }, new { refresh.Observation, safeProjection = refresh.Result.Json, before, after });
    }
    private static async Task DeniedScopeWrites(CatalogHttpContext f, string child, HttpCases.Session session, int id)
    {
        await Mutation(f, child, "create", session, "Create", 0, "Http no-scope rejected", "WarehouseScopeDenied");
        await Mutation(f, child, "update", session, "Update", id, "must-not-change", "EntityNotFound");
        await Mutation(f, child, "delete", session, "Delete", id, "", "EntityNotFound");
    }
    internal static async Task<int> Mutation(CatalogHttpContext f, string child, string step, HttpCases.Session session, string action, int id, string text, string? error)
    {
        var before = await f.Snapshot("Warehouse", "UserWarehouseGrant"); var counters = await f.Rows("NumberSequence");
        var warehouseBefore = await f.Rows("Warehouse"); var grantsBefore = await f.Rows("UserWarehouseGrant");
        var original = action == "Update" && id != int.MaxValue ? await f.Stored("Warehouse", id) : null;
        var entity = action == "Create" ? f.Payload("Warehouse", text) : E(("Description", text));
        var response = await f.Call("Warehouse", action, ActionBody("Warehouse", action, id, entity), "S/" + child + "/" + step, session);
        var after = await f.Snapshot("Warehouse", "UserWarehouseGrant"); bool pass;
        if (error != null) pass = Error(response, error) && before == after;
        else
        {
            if (action == "Create" && response.Result.Success) id = EntityId(response);
            var warehouseAfter = await f.Rows("Warehouse");
            pass = response.Result.Success && Same(counters, await f.Rows("NumberSequence")) && Same(grantsBefore, await f.Rows("UserWarehouseGrant")) &&
                Same(warehouseBefore.Where(x => (int)x["Id"]! != id).ToArray(), warehouseAfter.Where(x => (int)x["Id"]! != id).ToArray()) && (action switch
            {
                "Create" => StoredMatches(await f.Stored("Warehouse", id), Merge(entity, ("Id", id))),
                "Update" => StoredMatches(await f.Stored("Warehouse", id), Merge(original!, ("Description", text))),
                "Delete" => (await f.Rows("Warehouse", "\"Id\"=@id", PostgresDatabase.P("id", id))).Length == 0,
                _ => false
            });
        }
        f.Check("S", child, step, pass, error == null ? new { action, id, text, countersUnchanged = true } : new { error, allRowsUnchanged = true },
            new { response.Observation, before, after });
        return id;
    }
    private static async Task Missing(CatalogHttpContext f, string child, string step, HttpCases.Session session, string action, int id)
    {
        var before = await f.Snapshot("Warehouse", "UserWarehouseGrant");
        var response = await f.Call("Warehouse", action, ActionBody("Warehouse", action, id, E(("Description", "invisible change"))), "S/" + child + "/" + step, session);
        var after = await f.Snapshot("Warehouse", "UserWarehouseGrant");
        f.Check("S", child, step, Error(response, "EntityNotFound") && before == after, "400/EntityNotFound, no disclosed entity and no mutation", new { response.Observation, before, after });
    }
    private static async Task TransitionRead(CatalogHttpContext f, string child, string step, Actor actor, int[] ids, int[] grants)
    {
        var list = await f.Call("Warehouse", "List", E(), "S/" + child + "/" + step, actor.Session); var refresh = await f.Status(actor.Session);
        var stored = await f.Rows("UserWarehouseGrant", "\"UserId\"=@user", PostgresDatabase.P("user", actor.Id));
        f.Check("S", child, step, Selection(list, ids) && ScopeRefresh(refresh, actor.Id, await Choices(f, ids)) &&
            stored.Select(x => (int)x["Id"]!).Order().SequenceEqual(grants.Order()) && SameClient(actor, list, refresh),
            new { ids, grants, noDuplicates = true }, new { list.Observation, refresh = refresh.Observation, safeProjection = refresh.Result.Json, stored, cookie = Cookie(actor, list, refresh) });
    }
    private static async Task Filters(CatalogHttpContext f, State s)
    {
        var list = await f.Call("Warehouse", "List", ById(s.B), "S/scope/filters-intersect/equality", s.Actor.Session);
        f.Check("S", "scope/filters-intersect", "equality", Selection(list, []), "Hidden Id filter cannot widen scope", list.Observation);
        foreach (var step in new[] { "criteria", "selection" })
        {
            var response = await f.Call("Warehouse", "List", E(("Criteria", Domain([s.A, s.B])), ("ColumnSelection", step == "selection" ? "Lookup" : "List")), "S/scope/filters-intersect/" + step, s.Actor.Session);
            f.Check("S", "scope/filters-intersect", step, Selection(response, [s.A]), new { ids = new[] { s.A } }, response.Observation);
        }
        var export = await f.Export(s.Actor.Session, "Warehouse", E(("Criteria", Domain([s.A, s.B])), ("ExportColumns", new[] { "Name" })), "S/scope/filters-intersect/export", "en-US");
        f.Check("S", "scope/filters-intersect", "export", Workbook(export, "Name", ["Http scope A"], out var actual), "Only A exported", actual);
    }
    private static async Task SharedMaster(CatalogHttpContext f)
    {
        var actor = await f.NewActor("shared master without scope", "MasterData:Read");
        var list = await f.Call("Product", "List", ById(f.Ids["Product"]), "S/scope/shared-master/list", actor.Session);
        f.Check("S", "scope/shared-master", "list", Selection(list, [f.Ids["Product"]]), "Shared Product is independently permitted", list.Observation);
        var retrieve = await f.Call("Product", "Retrieve", E(("EntityId", f.Ids["Product"])), "S/scope/shared-master/retrieve", actor.Session);
        f.Check("S", "scope/shared-master", "retrieve", retrieve.Result.Success && JsonMatches(Entity(retrieve), E(("Id", f.Ids["Product"]), ("Name", f.Expected["Product"]["Name"]))), f.Ids["Product"], retrieve.Observation);
        var lookup = await f.Dynamic(actor.Session, "Lookup.MasterData.Product", false, "S/scope/shared-master/lookup");
        f.Check("S", "scope/shared-master", "lookup", CatalogHttpNameCases.LookupItems(lookup, false).Count(x => x.GetProperty("Id").GetInt32() == f.Ids["Product"]) == 1,
            "Shared lookup retains its authorized identity", lookup.Observation);
        var warehouse = await f.Call("Warehouse", "List", E(), "S/scope/shared-master/warehouse-denied", actor.Session);
        f.Check("S", "scope/shared-master", "warehouse-denied", Error(warehouse, "AccessDenied") && (await f.Rows("UserWarehouseGrant", "\"UserId\"=@id", PostgresDatabase.P("id", actor.Id))).Length == 0,
            "MasterData:Read confers no warehouse operational access", warehouse.Observation);
    }
    private static async Task FunctionalPermissions(CatalogHttpContext f, State s)
    {
        await f.Delete("UserWarehouseGrant", s.ActorGrant); s.ActorGrant = await f.Grant(s.Actor.Id, null, true);
        foreach (var action in new[] { "Create", "Update", "Delete" })
        {
            var child = "write/" + action.ToLowerInvariant() + "-permission";
            int target = action == "Delete" ? await f.Create("Warehouse", f.Payload("Warehouse", "Http delete-permission target")) : s.A;
            await f.Permissions(s.Actor, OperationalPermissions.Where(x => x != "Warehouse:" + action).ToArray());
            await Mutation(f, child, "denied", s.Actor.Session, action, target, action == "Create" ? "Http create-permission target" : "permission-restored", "AccessDenied");
            await f.Permissions(s.Actor, OperationalPermissions);
            var id = await Mutation(f, child, "restored", s.Actor.Session, action, target, action == "Create" ? "Http create-permission target" : "permission-restored", null);
            if (action == "Create") await f.Delete("Warehouse", id);
        }
        await f.Permissions(s.Actor, OperationalPermissions.Where(x => x != "Warehouse:View").ToArray());
        await ReadSet(f, "read/view-permission", s.Actor.Session, s.Actor.Id, [], s.A, functional: false);
        await f.Permissions(s.Actor, OperationalPermissions.Where(x => x != "Warehouse:Export").ToArray());
        await f.Delete("UserWarehouseGrant", s.ActorGrant); s.ActorGrant = await f.Grant(s.Actor.Id, s.A, false);
        var denied = await f.Export(s.Actor.Session, "Warehouse", E(("ExportColumns", new[] { "Name" })), "S/export/view-without-export/denied", "en-US");
        f.Check("S", "export/view-without-export", "denied", Error(denied, "AccessDenied"), "View alone does not authorize export", denied.Observation);
        await f.Permissions(s.Actor, OperationalPermissions);
        var permitted = await f.Export(s.Actor.Session, "Warehouse", E(("ExportColumns", new[] { "Name" })), "S/export/view-without-export/restored", "en-US");
        f.Check("S", "export/view-without-export", "restored", Workbook(permitted, "Name", ["Http scope A"], out var workbook), "View and Export return A", workbook);
        var before = await f.Snapshot("Warehouse", "UserWarehouseGrant");
        var referenced = await f.Call("Warehouse", "Delete", E(("EntityId", s.A)), "S/write/referenced-delete", s.Actor.Session);
        f.Check("S", "write/referenced-delete", "denied", Error(referenced, "RelatedRecordExist"), "Native dependency error while specific grant remains", referenced.Observation);
        var after = await f.Snapshot("Warehouse", "UserWarehouseGrant"); f.Check("S", "write/referenced-delete", "unchanged", before == after, "Warehouse/grant/counters intact", new { before, after });
        await f.Delete("UserWarehouseGrant", s.ActorGrant); s.ActorGrant = 0;
        foreach (var step in new[] { "unfiltered", "hidden-filter" })
        {
            var body = E(("ExportColumns", new[] { "Name" })); if (step == "hidden-filter") body["EqualityFilter"] = E(("Id", s.B));
            var response = await f.Export(s.Actor.Session, "Warehouse", body, "S/export/empty-scope/" + step, "en-US");
            f.Check("S", "export/empty-scope", step, Workbook(response, "Name", [], out var actual), "Header-only workbook, no hidden data", actual);
        }
        s.ActorGrant = await f.Grant(s.Actor.Id, s.A, false);
    }
    private static async Task GrantPatches(CatalogHttpContext f, State s)
    {
        foreach (var (label, entity, all) in new (string, Dictionary<string, object?>, bool)[]
        {
            ("patch-retain-specific", E(("AllWarehouses", false)), false),
            ("patch-specific-to-all", E(("WarehouseId", null), ("AllWarehouses", true)), true),
            ("patch-retain-all", E(("AllWarehouses", true)), true),
            ("patch-all-to-specific", E(("WarehouseId", s.A), ("AllWarehouses", false)), false)
        })
        {
            var child = "grant/" + label; var before = await f.Stored("UserWarehouseGrant", s.ActorGrant); var counters = await f.Rows("NumberSequence");
            var response = await f.Call("UserWarehouseGrant", "Update", E(("EntityId", s.ActorGrant), ("Entity", entity)), "S/" + child + "/update");
            f.Check("S", child, "update", response.Result.Success, "200 native partial grant update", response.Observation);
            var stored = await f.Stored("UserWarehouseGrant", s.ActorGrant); var expected = Merge(before, ("WarehouseId", all ? null : s.A), ("AllWarehouses", all));
            f.Check("S", child, "storage", StoredMatches(stored, expected) && Same(counters, await f.Rows("NumberSequence")), expected, stored);
            await TransitionRead(f, child, "read-refresh", s.Actor, all ? await AllIds(f) : [s.A], [s.ActorGrant]);
        }
        foreach (var (label, entity) in new[]
        {
            ("invalid-all-with-id", E(("UserId", s.Actor.Id), ("WarehouseId", s.A), ("AllWarehouses", true))),
            ("invalid-specific-with-null", E(("UserId", s.Actor.Id), ("WarehouseId", null), ("AllWarehouses", false)))
        }) foreach (var action in new[] { "Create", "Update" })
        {
            var before = await f.Snapshot("UserWarehouseGrant", "Warehouse");
            var response = await f.Call("UserWarehouseGrant", action, ActionBody("UserWarehouseGrant", action, s.ActorGrant, entity), "S/grant/" + label + "/" + action);
            var after = await f.Snapshot("UserWarehouseGrant", "Warehouse");
            f.Check("S", "grant/" + label, action.ToLowerInvariant(), Error(response, "InvalidWarehouseGrantScope", "WarehouseId") && before == after,
                "400/InvalidWarehouseGrantScope(WarehouseId), unchanged", new { response.Observation, before, after });
        }
        foreach (var all in new[] { false, true })
        {
            if (all) { await f.Delete("UserWarehouseGrant", s.ActorGrant); s.ActorGrant = await f.Grant(s.Actor.Id, null, true); }
            var child = all ? "grant/duplicate-all" : "grant/duplicate-specific"; var before = await f.Snapshot("UserWarehouseGrant", "Warehouse");
            var response = await f.Call("UserWarehouseGrant", "Create", E(("Entity", E(("UserId", s.Actor.Id), ("WarehouseId", all ? null : s.A), ("AllWarehouses", all)))), "S/" + child);
            f.Check("S", child, "error", Error(response, "UniqueViolation"), "400/UniqueViolation, Arguments absent", response.Observation);
            var after = await f.Snapshot("UserWarehouseGrant", "Warehouse"); f.Check("S", child, "unchanged", before == after, "Exactly the original one grant remains", new { before, after });
        }
        await f.Delete("UserWarehouseGrant", s.ActorGrant); s.ActorGrant = await f.Grant(s.Actor.Id, s.A, false);
    }
    internal static async Task<(bool Passed, object Actual)> GrantCrud(CatalogHttpContext f, Actor manager, State s, string child)
    {
        var before = await f.Rows("UserWarehouseGrant"); var counters = await f.Rows("NumberSequence"); List<object> actual = [];
        var create = await f.Call("UserWarehouseGrant", "Create", E(("Entity", E(("UserId", s.Target.Id), ("WarehouseId", s.B), ("AllWarehouses", false)))), "S/" + child + "/grant-create", manager.Session);
        if (!create.Result.Success) return (false, create.Observation);
        var id = EntityId(create); f.Grants.Add(id); actual.Add(create.Observation);
        var retrieve = await f.Call("UserWarehouseGrant", "Retrieve", E(("EntityId", id)), "S/" + child + "/grant-retrieve", manager.Session);
        var list = await f.Call("UserWarehouseGrant", "List", ById(id), "S/" + child + "/grant-list", manager.Session);
        var expected = E(("Id", id), ("UserId", s.Target.Id), ("WarehouseId", s.B), ("AllWarehouses", false));
        bool pass = StoredMatches(await f.Stored("UserWarehouseGrant", id), expected) && retrieve.Result.Success && JsonMatches(Entity(retrieve), expected) && Selection(list, [id]);
        var update = await f.Call("UserWarehouseGrant", "Update", E(("EntityId", id), ("Entity", E(("WarehouseId", null), ("AllWarehouses", true)))), "S/" + child + "/grant-update", manager.Session);
        pass &= update.Result.Success && StoredMatches(await f.Stored("UserWarehouseGrant", id), Merge(expected, ("WarehouseId", null), ("AllWarehouses", true)));
        var delete = await f.Call("UserWarehouseGrant", "Delete", E(("EntityId", id)), "S/" + child + "/grant-delete", manager.Session);
        var after = await f.Rows("UserWarehouseGrant"); pass &= delete.Result.Success && Same(before, after) && Same(counters, await f.Rows("NumberSequence"));
        if (delete.Result.Success) f.Grants.Remove(id);
        actual.AddRange([retrieve.Observation, list.Observation, update.Observation, delete.Observation, new { before, after, counters }]);
        return (pass, actual);
    }
    internal static async Task<(bool Passed, object Actual)> ManageLookup(CatalogHttpContext f, Actor actor, State s, bool script, bool allowed, string label)
    {
        List<object> values = []; bool passed = true;
        foreach (var name in new[] { "Lookup.WarehouseSecurity.ScopeWarehouse", "Lookup.WarehouseSecurity.ScopeUser" })
        {
            var response = await f.Dynamic(actor.Session, name, script, label + "/" + name);
            bool good;
            if (!allowed) good = response.Result.Status == 403 && response.Result.EntityBytes.Length == 0 && response.Result.Capability == null && response.Result.Cache == "private, no-store";
            else
            {
                var items = CatalogHttpNameCases.LookupItems(response, script);
                if (name.EndsWith("ScopeWarehouse", StringComparison.Ordinal))
                {
                    var expected = await f.Rows("Warehouse");
                    good = items.Length == expected.Length && expected.All(row => items.Count(item => JsonMatches(item, E(("Id", row["Id"]), ("Name", row["Name"])))) == 1);
                }
                else
                {
                    var expected = await f.Rows("Users");
                    good = items.Length == expected.Length && expected.All(row => items.Count(item => JsonMatches(item, E(("UserId", row["UserId"]), ("Username", row["Username"])))) == 1);
                }
            }
            passed &= good; values.Add(new { name, good, response.Observation });
        }
        return (passed, values);
    }
    private static async Task ManageOnly(CatalogHttpContext f, State s)
    {
        var actor = await f.NewActor("scope management only", "Warehouse:ManageScope");
        var crud = await GrantCrud(f, actor, s, "manage/only-manage-scope");
        f.Check("S", "manage/only-manage-scope", "grant-crud", crud.Passed, "Five native grant actions persist exact changes", crud.Actual);
        foreach (var script in new[] { false, true })
        {
            var lookup = await ManageLookup(f, actor, s, script, true, "S/manage/only-manage-scope");
            f.Check("S", "manage/only-manage-scope", script ? "lookup-script" : "lookup-json", lookup.Passed, "Both declared administrative lookups, exact current identities/names", lookup.Actual);
        }
        var before = await f.Snapshot("Warehouse", "UserWarehouseGrant");
        var list = await f.Call("Warehouse", "List", E(), "S/manage/only-manage-scope/list", actor.Session);
        var write = await f.Call("Warehouse", "Update", E(("EntityId", s.A), ("Entity", E(("Description", "cannot manage operationally")))), "S/manage/only-manage-scope/update", actor.Session);
        var after = await f.Snapshot("Warehouse", "UserWarehouseGrant");
        f.Check("S", "manage/only-manage-scope", "warehouse-denied", Error(list, "AccessDenied") && Error(write, "AccessDenied") && before == after,
            "ManageScope does not confer View/Update or scope", new { list.Observation, write = write.Observation, before, after });
    }
    private static async Task SessionQueries(CatalogHttpContext f, State s)
    {
        foreach (var value in new[] { "absent", "false", "FALSE", "true", "TrUe" })
        {
            var query = value == "absent" ? "" : "?refreshWarehouseScope=" + value;
            var response = await f.Status(s.Actor.Session, query); var expected = value is "true" or "TrUe";
            var good = expected ? ScopeRefresh(response, s.Actor.Id, await Choices(f, [s.A])) : response.Result.Success && !response.Result.Json.TryGetProperty("Warehouses", out _);
            f.Check("S", "session/query-effects", value, good && SameClient(s.Actor, response), new { query, warehousePayload = expected },
                new { response.Observation, safeProjection = response.Result.Json, cookie = Cookie(s.Actor, response) });
        }
    }
    public static async Task Finish(CatalogHttpContext f, State s) => await CatalogHttpRoleCases.Finish(f, s);
}
