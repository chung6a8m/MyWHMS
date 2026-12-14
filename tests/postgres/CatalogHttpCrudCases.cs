using System.Globalization;
using System.Text.Json;
using static PostgresFixture.CatalogHttpContext;

namespace PostgresFixture;

internal static class CatalogHttpCrudCases
{
    public static async Task Start(CatalogHttpContext f)
    {
        f.OriginalCompany = await f.Stored("CompanySettings", 1);
        if (!StoredMatches(f.OriginalCompany, CatalogContract.CompanySeed)) throw new InvalidOperationException("HTTP requires the independent pristine company seed.");
        await f.EnsureAdminScope();
        foreach (var table in CreateOrder)
        {
            if (table == "ProductUnitConversion") f.AlternateUnit = await f.Create("UnitMeasure", E(("Name", "Http alternate unit"), ("Description", "alternate")));
            var child = "crud/" + table; var input = f.Payload(table);
            var before = await f.Rows(table); var counters = await f.Rows("NumberSequence");
            var response = await f.Call(table, "Create", E(("Entity", input)), "C/" + child + "/create");
            f.Check("C", child, "create.response", response.Result.Success, "200 native SaveResponse", response.Observation);
            var id = EntityId(response); f.Ids[table] = id;
            var stored = await f.Stored(table, id); var after = await f.Rows(table);
            f.Check("C", child, "create.identity", id > 0 && after.Length == before.Length + 1 &&
                Same(after.Where(x => Convert.ToInt32(x["Id"], CultureInfo.InvariantCulture) != id).ToArray(), before),
                "One new numeric identity; every prior row unchanged", new { id, before, after, response.Original });
            var expected = Merge(input, ("Id", id));
            if (CatalogContract.NumberedTables.Contains(table, StringComparer.Ordinal))
            {
                var sequence = counters.Single(x => (string)x["SequenceKey"]! == table);
                expected["Number"] = (string)sequence["Prefix"]! + "-" + (Convert.ToInt32(sequence["LastValue"], CultureInfo.InvariantCulture) + 1).ToString("D6", CultureInfo.InvariantCulture);
            }
            f.Expected[table] = expected;
            f.Check("C", child, "create.storage", StoredMatches(stored, StorageValues(expected)) && CounterDelta(counters, await f.Rows("NumberSequence"),
                CatalogContract.NumberedTables.Contains(table, StringComparer.Ordinal) ? table : null, 1),
                new { expected = StorageValues(expected), exactSingleNamespaceAllocation = true }, new { stored, countersBefore = counters, countersAfter = await f.Rows("NumberSequence") });
        }
        // Excluded rows make each filter observable instead of relying on a one-row table.
        foreach (var table in CreateOrder.Where(x => x != "UserWarehouseGrant"))
        {
            var input = f.Payload(table, "Http " + table + " excluded");
            if (table == "ProductUnitConversion") input["ProductId"] = f.Excluded["Product"];
            if (table is "CustomerContact" or "VendorContact") input[table[..^7] + "Id"] = f.Excluded[table[..^7]];
            f.Excluded[table] = await f.Create(table, input, "setup/excluded/" + table);
        }
        foreach (var table in CreateOrder)
        {
            var child = "crud/" + table; var id = f.Ids[table]; var expected = NativeExpected(f, table);
            var retrieve = await Retrieve(f, table, id, expected.Keys);
            f.Check("C", child, "retrieve.entity", retrieve.Result.Success && JsonMatches(Entity(retrieve), expected) && HiddenDecimalsAbsent(table, Entity(retrieve)), expected, new { retrieve.Observation, entity = retrieve.Result.Json });
            var list = await List(f, table, id, expected.Keys);
            f.Check("C", child, "list.selection", Selection(list, [id]) && JsonMatches(Entities(list).Single(), expected) && HiddenDecimalsAbsent(table, Entities(list).Single()), expected, new { list.Observation, rows = list.Result.Json });
            var old = await f.Stored(table, id);
            var patch = table switch
            {
                "ProductUnitConversion" => E(("FactorText", "2.125000001")),
                "UserWarehouseGrant" => E(("WarehouseId", f.Excluded["Warehouse"])),
                _ => E(("Description", "updated"))
            };
            var update = await f.Call(table, "Update", E(("EntityId", id), ("Entity", patch)), "C/" + child + "/update");
            var stored = await f.Stored(table, id); var wanted = Merge(old);
            foreach (var pair in StorageValues(patch)) wanted[pair.Key] = pair.Value;
            foreach (var pair in patch) f.Expected[table][pair.Key] = pair.Value;
            f.Check("C", child, "update.storage", update.Result.Success && Same(wanted, stored), wanted, new { update.Observation, stored });
            f.Check("C", child, "update.unassigned-preserved", old.Where(x => !StorageValues(patch).ContainsKey(x.Key)).All(x => StoredMatches(stored, E((x.Key, x.Value)))),
                "All unassigned fields, including Number, remain exact", new { before = old, after = stored });
            if (table != "UserWarehouseGrant") foreach (var culture in new[] { "en-US", "vi-VN" })
            {
                var export = await f.ExportOne(table, id, culture);
                f.Check("C", child, "export." + culture, export.Passed, "One independently filtered literal-text row with localized caption", export.Actual);
            }
            if (table == "Warehouse")
            {
                var summary = await f.Call(table, "Summary", E(), "C/" + child + "/summary");
                var count = (await f.Rows("Warehouse")).Length;
                f.Check("C", child, "summary", summary.Result.Success && summary.Result.Json.GetProperty("TotalCount").GetInt32() == count,
                    count, new { summary.Observation, summary.Result.Json });
            }
            if (table == "Product")
            {
                await f.Update(table, id, E(("Description", "=1+1")));
                var exported = await f.ExportOne(table, id, "en-US", descriptor: new(table, "Description", "Description", "Description", "Mô tả"));
                f.Check("C", child, "export.literal-description", exported.Passed, "=1+1 is an actual text cell, never a formula", exported.Actual);
                await f.Update(table, id, E(("Description", "updated")));
            }
        }
        await Settings(f);
        await Joins(f);
        await Permissions(f);
        await NullableContacts(f);
        await Boundaries(f);
    }
    public static Dictionary<string, object?> NativeExpected(CatalogHttpContext f, string table)
    {
        var expected = Merge(f.Expected[table]);
        if (table == "Product")
        {
            expected["BaseUnitMeasureName"] = f.Expected["UnitMeasure"]["Name"];
            expected["ProductGroupName"] = f.Expected["ProductGroup"]["Name"];
        }
        else if (table == "ProductUnitConversion")
        {
            expected["ProductNumber"] = f.Expected["Product"]["Number"];
            expected["UnitMeasureName"] = "Http alternate unit";
        }
        else if (table is "Customer" or "Vendor")
        {
            expected[table + "GroupName"] = f.Expected[table + "Group"]["Name"];
            expected[table + "CategoryName"] = f.Expected[table + "Category"]["Name"];
        }
        else if (table is "CustomerContact" or "VendorContact") expected[table[..^7] + "Number"] = f.Expected[table[..^7]]["Number"];
        return expected;
    }
    public static bool HiddenDecimalsAbsent(string table, JsonElement entity) => table switch
    {
        "Product" => !entity.TryGetProperty("UnitPrice", out _),
        "ProductUnitConversion" => !entity.TryGetProperty("Factor", out _),
        "Tax" => !entity.TryGetProperty("Percentage", out _),
        _ => true
    };
    public static Task<Response> Retrieve(CatalogHttpContext f, string table, object id, IEnumerable<string>? columns = null, HttpCases.Session? actor = null) =>
        f.Call(table, "Retrieve", E(("EntityId", id), ("IncludeColumns", columns?.ToArray() ?? [])), "retrieve/" + table, actor);
    public static Task<Response> List(CatalogHttpContext f, string table, object id, IEnumerable<string>? columns = null, HttpCases.Session? actor = null) =>
        f.Call(table, "List", E(("EqualityFilter", E((KeyField(table), id))), ("IncludeColumns", columns?.ToArray() ?? [])), "list/" + table, actor);
    public static bool CounterDelta(Dictionary<string, object?>[] before, Dictionary<string, object?>[] after, string? key, int delta)
    {
        if (before.Length != 5 || after.Length != 5) return false;
        return before.Zip(after).All(pair =>
        {
            var expected = Merge(pair.First);
            if ((string)pair.First["SequenceKey"]! == key) expected["LastValue"] = Convert.ToInt32(pair.First["LastValue"], CultureInfo.InvariantCulture) + delta;
            return Same(expected, pair.Second);
        });
    }
    private static async Task Settings(CatalogHttpContext f)
    {
        const string child = "crud/CompanySettings";
        var retrieve = await Retrieve(f, "CompanySettings", 1, CatalogContract.CompanySeed.Keys);
        f.Check("C", child, "retrieve.entity", retrieve.Result.Success && JsonMatches(Entity(retrieve), CatalogContract.CompanySeed), CatalogContract.CompanySeed, new { retrieve.Observation, retrieve.Result.Json });
        var list = await List(f, "CompanySettings", 1, CatalogContract.CompanySeed.Keys);
        f.Check("C", child, "list.selection", Selection(list, [1]) && JsonMatches(Entities(list).Single(), CatalogContract.CompanySeed), CatalogContract.CompanySeed, new { list.Observation, list.Result.Json });
        var patch = E(("Name", "Http Company one"), ("Description", "updated"), ("DisplayDecimals", (short)6));
        var updated = await f.Call("CompanySettings", "Update", E(("EntityId", 1), ("Entity", patch)), "C/" + child + "/update");
        var stored = await f.Stored("CompanySettings", 1); var expected = Merge(f.OriginalCompany);
        foreach (var pair in patch) expected[pair.Key] = pair.Value;
        f.Check("C", child, "update.storage", updated.Result.Success && Same(stored, expected) && (await f.Rows("CompanySettings")).Length == 1, expected, new { updated.Observation, stored });
        f.Check("C", child, "update.unassigned-preserved", f.OriginalCompany.Where(x => !patch.ContainsKey(x.Key)).All(x => StoredMatches(stored, E((x.Key, x.Value)))),
            "Unassigned singleton fields unchanged", new { original = f.OriginalCompany, stored });
        foreach (var culture in new[] { "en-US", "vi-VN" })
        {
            var export = await f.ExportOne("CompanySettings", 1, culture);
            f.Check("C", child, "export." + culture, export.Passed, "One settings Name with the native caption", export.Actual);
        }
        foreach (var action in new[] { "Retrieve", "Update" })
        {
            var before = await f.Snapshot("CompanySettings");
            var response = await f.Call("CompanySettings", action, ActionBody("CompanySettings", action, int.MaxValue, E(("Description", "unreachable"))), "C/" + child + "/missing." + action);
            var after = await f.Snapshot("CompanySettings");
            f.Check("C", child, "missing." + action.ToLowerInvariant(), Error(response, "EntityNotFound") && before == after, "400/EntityNotFound with unchanged singleton/counters", new { response.Observation, before, after });
        }
        var beforeCounters = await f.Snapshot("NumberSequence");
        var counterRows = await f.Rows("NumberSequence");
        var expectedProduct = counterRows.Single(x => (string)x["SequenceKey"]! == "Product");
        var sequenceId = (int)expectedProduct["Id"]!; f.Ids["NumberSequence"] = sequenceId;
        var one = await Retrieve(f, "NumberSequence", sequenceId, ["SequenceKey", "Prefix", "LastValue"]);
        f.Check("C", "crud/NumberSequence", "retrieve.entity", one.Result.Success && JsonMatches(Entity(one), expectedProduct), expectedProduct, new { one.Observation, one.Result.Json });
        var all = await f.Call("NumberSequence", "List", E(("IncludeColumns", new[] { "SequenceKey", "Prefix", "LastValue" })), "C/crud/NumberSequence/list");
        f.Check("C", "crud/NumberSequence", "list.selection", all.Result.Success && Entities(all).Length == 5 && all.Result.Json.GetProperty("TotalCount").GetInt32() == 5 &&
            counterRows.All(row => Entities(all).Count(entity => JsonMatches(entity, row)) == 1), counterRows, new { all.Observation, all.Result.Json });
        foreach (var culture in new[] { "en-US", "vi-VN" })
        {
            var export = await f.ExportOne("NumberSequence", sequenceId, culture);
            f.Check("C", "crud/NumberSequence", "export." + culture, export.Passed, "Only the Product sequence key, native caption", export.Actual);
        }
        var missingSequence = await f.Call("NumberSequence", "Retrieve", E(("EntityId", int.MaxValue)), "C/crud/NumberSequence/missing-retrieve");
        var afterCounters = await f.Snapshot("NumberSequence");
        f.Check("C", "crud/NumberSequence", "unchanged", Error(missingSequence, "EntityNotFound") && beforeCounters == afterCounters,
            "Read/export and missing numeric-Id Retrieve leave all five counters unchanged", new { missingSequence.Observation, beforeCounters, afterCounters });
    }
    private static async Task Joins(CatalogHttpContext f)
    {
        foreach (var table in new[] { "Product", "ProductUnitConversion", "Customer", "Vendor", "CustomerContact", "VendorContact" })
        {
            var child = "joins/" + table; var expected = NativeExpected(f, table);
            var retrieve = await Retrieve(f, table, f.Ids[table], expected.Keys);
            var list = await List(f, table, f.Ids[table], expected.Keys);
            f.Check("C", child, "retrieve", retrieve.Result.Success && JsonMatches(Entity(retrieve), expected), expected, new { retrieve.Observation, retrieve.Result.Json });
            f.Check("C", child, "list", Selection(list, [f.Ids[table]]) && JsonMatches(Entities(list).Single(), expected), expected, new { list.Observation, list.Result.Json });
            var stored = await f.Stored(table, f.Ids[table]);
            var parents = table switch
            {
                "Product" => new[] { "UnitMeasure", "ProductGroup" }, "ProductUnitConversion" => ["Product", "UnitMeasure"],
                "Customer" => ["CustomerGroup", "CustomerCategory"], "Vendor" => ["VendorGroup", "VendorCategory"],
                "CustomerContact" => ["Customer"], _ => ["Vendor"]
            };
            var proof = new Dictionary<string, object?>(); bool pass = StoredMatches(stored, StorageValues(f.Expected[table]));
            foreach (var parent in parents)
            {
                var id = table == "ProductUnitConversion" && parent == "UnitMeasure" ? f.AlternateUnit : f.Ids[parent];
                var row = await f.Stored(parent, id); proof[parent] = row;
                pass &= StoredMatches(row, table == "ProductUnitConversion" && parent == "UnitMeasure" ? E(("Name", "Http alternate unit")) : StorageValues(f.Expected[parent]));
            }
            f.Check("C", child, "sql", pass, "Independent parent identities and literal names/numbers agree with each FK", new { stored, parents = proof });
        }
    }
    private static async Task Permissions(CatalogHttpContext f)
    {
        var actor = await f.NewActor("catalog permissions");
        await f.Grant(actor.Id, null, true);
        foreach (var table in CatalogContract.CatalogTableNames)
        {
            var child = "permission/" + table;
            await f.Permissions(actor);
            if (table == "UserWarehouseGrant")
            {
                foreach (var action in new[] { "Create", "Retrieve", "List", "Update", "Delete" })
                {
                    var before = await f.Snapshot(table);
                    var denied = await f.Call(table, action, ActionBody(table, action, f.Ids[table], f.Payload(table)), "C/" + child + "/denied." + action, actor.Session);
                    f.Check("C", child, "denied." + action, Error(denied, "AccessDenied") && before == await f.Snapshot(table), "400/AccessDenied; no durable effect", denied.Observation);
                }
                await f.Permissions(actor, "Warehouse:ManageScope");
                var input = E(("UserId", f.Database.OrdinaryId), ("WarehouseId", f.Ids["Warehouse"]), ("AllWarehouses", false));
                var create = await f.Call(table, "Create", E(("Entity", input)), "C/" + child + "/allowed.Create", actor.Session);
                f.Check("C", child, "allowed.Create", create.Result.Success, "Native ManageScope Create", create.Observation);
                var id = EntityId(create);
                var get = await Retrieve(f, table, id, input.Keys, actor.Session);
                f.Check("C", child, "allowed.Retrieve", get.Result.Success && JsonMatches(Entity(get), input), input, new { get.Observation, get.Result.Json });
                var list = await List(f, table, id, input.Keys, actor.Session);
                f.Check("C", child, "allowed.List", Selection(list, [id]) && JsonMatches(Entities(list).Single(), input), input, new { list.Observation, list.Result.Json });
                var patch = E(("WarehouseId", null), ("AllWarehouses", true));
                var update = await f.Call(table, "Update", E(("EntityId", id), ("Entity", patch)), "C/" + child + "/allowed.Update", actor.Session);
                f.Check("C", child, "allowed.Update", update.Result.Success && StoredMatches(await f.Stored(table, id), patch), patch, update.Observation);
                var delete = await f.Call(table, "Delete", E(("EntityId", id)), "C/" + child + "/allowed.Delete", actor.Session);
                f.Check("C", child, "allowed.Delete", delete.Result.Success && (await f.Rows(table, "\"Id\"=@id", PostgresDatabase.P("id", id))).Length == 0, "Native delete; row absent", delete.Observation);
                continue;
            }
            foreach (var action in new[] { "Retrieve", "List", "ListExcel" })
            {
                var before = await f.Snapshot(table);
                var denied = await f.Call(table, action, ActionBody(table, action, f.Key(table), E()), "C/" + child + "/denied-read." + action, actor.Session);
                f.Check("C", child, "denied-read." + action, Error(denied, "AccessDenied") && before == await f.Snapshot(table), "400/AccessDenied; table/counters unchanged", denied.Observation);
            }
            var read = table is "Tax" or "CompanySettings" or "NumberSequence" ? "Settings:Read" : table == "Warehouse" ? "Warehouse:View" : "MasterData:Read";
            await f.Permissions(actor, table == "Warehouse" ? [read, "Warehouse:Export"] : [read]);
            var wanted = table is "CompanySettings" or "NumberSequence" ? await f.Stored(table, f.Key(table)) : NativeExpected(f, table);
            var admittedRetrieve = await Retrieve(f, table, f.Key(table), wanted.Keys, actor.Session);
            f.Check("C", child, "allowed-read.Retrieve", admittedRetrieve.Result.Success && JsonMatches(Entity(admittedRetrieve), wanted), wanted, new { admittedRetrieve.Observation, admittedRetrieve.Result.Json });
            var admittedList = await List(f, table, f.Key(table), wanted.Keys, actor.Session);
            f.Check("C", child, "allowed-read.List", admittedList.Result.Success && Entities(admittedList).Length == 1 &&
                admittedList.Result.Json.GetProperty("TotalCount").GetInt32() == 1 && JsonMatches(Entities(admittedList).Single(), wanted), wanted, new { admittedList.Observation, admittedList.Result.Json });
            var export = await f.ExportOne(table, f.Key(table), "en-US", actor.Session);
            f.Check("C", child, "allowed-read.ListExcel", export.Passed, "Native read permission admits exact filtered workbook", export.Actual);
            foreach (var action in table == "NumberSequence" ? Array.Empty<string>() : table == "CompanySettings" ? ["Update"] : new[] { "Create", "Update", "Delete" })
            {
                var before = await f.Snapshot(table);
                var denied = await f.Call(table, action, ActionBody(table, action, f.Key(table), table == "CompanySettings" ? E(("Description", "denied")) : f.Payload(table)), "C/" + child + "/denied-write." + action, actor.Session);
                f.Check("C", child, "denied-write." + action, Error(denied, "AccessDenied") && before == await f.Snapshot(table), "Read-only actor cannot mutate", denied.Observation);
            }
            if (table == "Warehouse") foreach (var mode in new[] { "view-without-export", "export-without-view" })
            {
                await f.Permissions(actor, mode == "view-without-export" ? "Warehouse:View" : "Warehouse:Export");
                var response = await f.Call(table, "ListExcel", ById(f.Ids[table]), "C/" + child + "/" + mode, actor.Session);
                f.Check("C", child, mode, Error(response, "AccessDenied"), "View and Export are independently required", response.Observation);
            }
        }
    }
    private static async Task NullableContacts(CatalogHttpContext f)
    {
        foreach (var party in new[] { "Customer", "Vendor" })
        {
            var table = party + "Contact"; var child = "nullable/" + table; var field = party + "Id";
            var input = Merge(f.Payload(table, "Http nullable " + table), (field, null));
            var create = await f.Call(table, "Create", E(("Entity", input)), "C/" + child + "/create-null");
            f.Check("C", child, "create-null", create.Result.Success && StoredMatches(await f.Stored(table, EntityId(create)), StorageValues(input)),
                "Nullable contact native Create with independent exact persisted null FK", create.Observation);
            var id = EntityId(create); var original = await f.Stored(table, id);
            await f.Update(table, id, E((field, f.Ids[party])));
            var attached = await Retrieve(f, table, id, [field, party + "Number"]);
            var attachedStored = await f.Stored(table, id); var expectedAttached = Merge(original, (field, f.Ids[party]));
            f.Check("C", child, "attach", attached.Result.Success && JsonMatches(Entity(attached), E((field, f.Ids[party]), (party + "Number", f.Expected[party]["Number"]))) && Same(expectedAttached, attachedStored),
                new { stored = expectedAttached, joinedParentNumber = f.Expected[party]["Number"] }, new { attached.Observation, attached.Result.Json, original, stored = attachedStored });
            await f.Update(table, id, E((field, null)));
            var cleared = await Retrieve(f, table, id, [field, party + "Number"]);
            var clearedStored = await f.Stored(table, id);
            f.Check("C", child, "clear", cleared.Result.Success && JsonMatches(Entity(cleared), E((field, null), (party + "Number", null))) && Same(original, clearedStored),
                "Explicit null clears both FK and native joined projection; complete original contact row restored", new { cleared.Observation, cleared.Result.Json, original, stored = clearedStored });
            var filtered = await f.Call(table, "List", E(("Criteria", And(Domain([id, f.Ids[table]]), new object[] { "is null", Field(field) }))), "C/" + child + "/filter");
            f.Check("C", child, "filter", Selection(filtered, [id]), new[] { id }, new { filtered.Observation, filtered.Result.Json });
            var nullExport = await f.Export(f.Admin, table, E(("EqualityFilter", E(("Id", id))), ("IncludeColumns", new[] { "Number", party + "Number" }), ("ExportColumns", new[] { "Number", party + "Number" })), "C/" + child + "/export-null", "en-US");
            var caption = party + " Number";
            f.Check("C", child, "export-null", NullableContactWorkbook(nullExport, (string)original["Number"]!, caption, out var nullBook),
                new { contactNumber = original["Number"], parentNumber = (string?)null, exactHeaderAndDataRows = true }, nullBook);
            await f.Update(table, id, E((field, f.Ids[party])));
            var linkedExport = await f.Export(f.Admin, table, E(("EqualityFilter", E(("Id", id))), ("IncludeColumns", new[] { party + "Number" }), ("ExportColumns", new[] { party + "Number" })), "C/" + child + "/export-linked", "en-US");
            f.Check("C", child, "export-linked", Workbook(linkedExport, caption, [(string)f.Expected[party]["Number"]!], out var linkedBook), "Exact native joined business Number", linkedBook);
            var parentFiltered = await f.Export(f.Admin, table, E(("EqualityFilter", E((field, f.Ids[party]))), ("Criteria", Domain([id, f.Excluded[table]])), ("ExportColumns", new[] { "Name" })), "C/" + child + "/export-parent-filter", "en-US");
            f.Check("C", child, "export-parent-filter", Workbook(parentFiltered, "Name", [(string)input["Name"]!], out var parentBook), "Different-parent excluded contact is absent", parentBook);
            await f.Delete(table, id);
        }
    }
    private static bool NullableContactWorkbook(Response response, string contactNumber, string parentCaption, out object actual)
    {
        actual = response.Observation;
        if (!response.Result.Success || response.Result.ContentType != "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" ||
            response.Result.ContentDisposition?.StartsWith("attachment", StringComparison.OrdinalIgnoreCase) != true) return false;
        var sheet = CatalogWorkbookOracle.Read(response.Result.EntityBytes).SingleSheet;
        var parentCell = sheet.At(2, 2);
        actual = new { response = response.Observation, worksheet = sheet };
        return sheet.At(1, 1) is { Kind: CatalogWorkbookOracle.CellKind.Text, Text: "Number" } &&
            sheet.At(1, 2) is { Kind: CatalogWorkbookOracle.CellKind.Text } parentHeader && parentHeader.Text == parentCaption &&
            sheet.At(2, 1) is { Kind: CatalogWorkbookOracle.CellKind.Text } identity && identity.Text == contactNumber &&
            sheet.Rows.SequenceEqual(Enumerable.Range(1, 2)) && sheet.Cells.All(x => x.Address is "A1" or "B1" or "A2" or "B2") &&
            (parentCell == null || parentCell.Kind == CatalogWorkbookOracle.CellKind.Blank || parentCell is { Kind: CatalogWorkbookOracle.CellKind.Text, Text.Length: 0 });
    }
    private static async Task Boundaries(CatalogHttpContext f)
    {
        foreach (var route in new[] { "CompanySettings.Create", "CompanySettings.Delete", "NumberSequence.Create", "NumberSequence.Update", "NumberSequence.Delete", "UserWarehouseGrant.ListExcel" })
        {
            var parts = route.Split('.'); var before = await f.Snapshot(parts[0]);
            var response = await f.Call(parts[0], parts[1], E(("EntityId", f.Key(parts[0])), ("Entity", E())), "C/boundary/" + route);
            f.Check("C", "boundary/absent-mutations", route, response.Result.Status == 404 && before == await f.Snapshot(parts[0]), "Native absent action 404, no mutation", response.Observation);
        }
        await CatalogHttpAuthCases.BusinessBoundaries(f);
    }
    public static async Task Finish(CatalogHttpContext f)
    {
        await FinishOne(f, "UserWarehouseGrant");
        foreach (var table in CreateOrder.Reverse().Where(x => x != "UserWarehouseGrant")) await f.Delete(table, f.Excluded[table]);
        foreach (var table in CreateOrder.Reverse().Where(x => x != "UserWarehouseGrant")) await FinishOne(f, table);
        await f.Delete("UnitMeasure", f.AlternateUnit);
        await f.Update("CompanySettings", 1, f.OriginalCompany.Where(x => x.Key != "Id").ToDictionary(x => x.Key, x => x.Value));
        var restored = await f.Stored("CompanySettings", 1);
        f.Check("C", "crud/CompanySettings", "restore", Same(restored, f.OriginalCompany), f.OriginalCompany, restored);
        f.Book.Complete("C");
    }
    private static async Task FinishOne(CatalogHttpContext f, string table)
    {
        var child = "crud/" + table; var id = f.Ids[table]; var counters = await f.Rows("NumberSequence");
        var response = await f.Call(table, "Delete", E(("EntityId", id)), "C/" + child + "/delete");
        var remains = await f.Rows(table, "\"Id\"=@id", PostgresDatabase.P("id", id));
        f.Check("C", child, "delete.absence", response.Result.Success && remains.Length == 0 && Same(counters, await f.Rows("NumberSequence")), "Dependency-cleared native Delete; counters do not rewind", new { response.Observation, remains });
        var after = await Retrieve(f, table, id);
        f.Check("C", child, "post-delete.retrieve", Error(after, "EntityNotFound"), "400/EntityNotFound", after.Observation);
    }
}
