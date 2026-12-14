using System.Globalization;
using System.Text.Json;
using Npgsql;
using static PostgresFixture.CatalogHttpContext;

namespace PostgresFixture;

// The HTTP wire is deliberately independent of the component fixture's Criteria
// constructors. There is no client-selectable Equals/StartsWith search mode.
internal static class CatalogHttpNameCases
{
    public static async Task Run(CatalogHttpContext f, CatalogHttpScopeCases.State scope)
    {
        foreach (var table in CatalogContract.NamedTables)
        {
            await Saves(f, table);
            await Lookup(f, table);
            await FilterExportPage(f, table);
        }
        await Nonunique(f);
        await Pairs(f);
        await Operators(f);
        await Rejections(f);
        await Literals(f);
        await Searches(f);
        await ScopedNames(f, scope);
        f.Book.Complete("N");
    }

    private static async Task Saves(CatalogHttpContext f, string table)
    {
        var child = "save/" + table;
        var name = "Http " + table + " EA";
        var equivalent = "http " + table + " ea";
        var first = await f.Create(table, f.Payload(table, name));
        var other = await f.Create(table, f.Payload(table, "Http " + table + " other"));
        foreach (var (step, action, id) in new[] { ("create-equivalent-rejected", "Create", first), ("update-to-other-rejected", "Update", other) })
        {
            var before = await f.Snapshot(table);
            var response = await f.Call(table, action, ActionBody(table, action, id, f.Payload(table, equivalent)), "N/" + child + "/" + step);
            var after = await f.Snapshot(table);
            f.Check("N", child, step, Error(response, "UniqueViolation", "Name") && before == after,
                "400/UniqueViolation(Name); both original rows and counters unchanged", new { response.Observation, before, after });
        }
        async Task Display(string step, string submitted, string expected)
        {
            var before = await f.Stored(table, first); var counters = await f.Rows("NumberSequence");
            var response = await f.Call(table, "Update", E(("EntityId", first), ("Entity", E(("Name", submitted)))), "N/" + child + "/" + step);
            var retrieve = await f.Call(table, "Retrieve", E(("EntityId", first)), "N/" + child + "/" + step + "/retrieve");
            var list = await f.Call(table, "List", ById(first), "N/" + child + "/" + step + "/list");
            var stored = await f.Stored(table, first);
            f.Check("N", child, step, response.Result.Success && retrieve.Result.Success && JsonMatches(Entity(retrieve), E(("Id", first), ("Name", expected))) &&
                Selection(list, [first]) && JsonMatches(Entities(list).Single(), E(("Name", expected))) && StoredMatches(stored, Merge(before, ("Name", expected))) &&
                (string)(await f.Stored(table, other))["Name"]! == "Http " + table + " other" && Same(counters, await f.Rows("NumberSequence")),
                new { first, submitted, storedName = expected, otherUnchanged = true }, new { response.Observation, retrieve = retrieve.Observation, list = list.Observation, stored });
        }
        await Display("self-case-edit", equivalent, equivalent);
        await f.Update(table, first, E(("Name", "Http " + table + " ắ")));
        await Display("self-nfc-edit", "Http " + table + " a\u0306\u0301", "Http " + table + " a\u0306\u0301");
        await Display("unchanged-self-edit", "Http " + table + " a\u0306\u0301", "Http " + table + " a\u0306\u0301");
        await Display("display-trim-preserved", " \tHttp " + table + " displayed\u3000", "Http " + table + " displayed");
        await f.Delete(table, other); await f.Delete(table, first);
    }

    internal static JsonElement[] LookupItems(Response response, bool script)
    {
        if (!response.Result.Success) return [];
        if (!script) return response.Result.Json.GetProperty("Items").EnumerateArray().Select(x => x.Clone()).ToArray();
        // Native LookupScript's final constructor arguments are two JSON values.
        // Parse only that exact wrapper's arguments, never execute JavaScript.
        const string marker = "}}))(";
        var text = response.Result.Text; var start = text.LastIndexOf(marker, StringComparison.Ordinal);
        if (start < 0 || !text.EndsWith("));", StringComparison.Ordinal)) throw new InvalidOperationException("Unexpected native lookup wrapper.");
        using var values = JsonDocument.Parse("[" + text[(start + marker.Length)..^3] + "]");
        if (values.RootElement.GetArrayLength() != 2 || values.RootElement[0].ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException("Unexpected native lookup arguments.");
        return values.RootElement[1].EnumerateArray().Select(x => x.Clone()).ToArray();
    }
    internal static bool LookupPair(JsonElement[] items, int first, string firstName, int second, string secondName)
    {
        var left = items.Where(x => x.GetProperty("Id").GetInt32() == first).ToArray();
        var right = items.Where(x => x.GetProperty("Id").GetInt32() == second).ToArray();
        return left.Length == 1 && right.Length == 1 && JsonMatches(left[0], E(("Id", first), ("Name", firstName))) &&
            JsonMatches(right[0], E(("Id", second), ("Name", secondName)));
    }
    private static async Task Lookup(CatalogHttpContext f, string table)
    {
        var child = "lookup/" + table;
        var left = await f.Create(table, f.Payload(table, "a")); var right = await f.Create(table, f.Payload(table, "á"));
        if (table is "Warehouse" or "Tax")
        {
            var response = await f.Call(table, "List", E(("Criteria", Domain([left, right])), ("ColumnSelection", "Lookup")), "N/" + child + "/payload");
            f.Check("N", child, "payload", Selection(response, [left, right]) && LookupPair(Entities(response), left, "a", right, "á"),
                new { left, right, names = new[] { "a", "á" } }, response.Observation);
        }
        else foreach (var script in new[] { false, true })
        {
            var response = await f.Dynamic(f.Admin, "Lookup.MasterData." + table, script, "N/" + child + (script ? "/script" : "/payload"));
            var items = LookupItems(response, script);
            f.Check("N", child, script ? "script" : "payload", LookupPair(items, left, "a", right, "á"),
                new { left, right, names = new[] { "a", "á" } }, new { response.Observation, items });
        }
        foreach (var (step, id, name) in new[] { ("retrieve-left", left, "a"), ("retrieve-right", right, "á") })
        {
            var response = await f.Call(table, "Retrieve", E(("EntityId", id)), "N/" + child + "/" + step);
            f.Check("N", child, step, response.Result.Success && JsonMatches(Entity(response), E(("Id", id), ("Name", name))), new { id, name }, response.Observation);
        }
        var stored = new[] { await f.Stored(table, left), await f.Stored(table, right) };
        f.Check("N", child, "storage", left != right && StoredMatches(stored[0], E(("Id", left), ("Name", "a"))) && StoredMatches(stored[1], E(("Id", right), ("Name", "á"))),
            "Distinct identities, exact stored spelling", stored);
        await f.Delete(table, right); await f.Delete(table, left);
    }
    private static ExportDescriptor NameExport(string table) => table == "Tax" ? new(table, "Name", "Name", "Name", "Tên thuế") : Exports.Single(x => x.Table == table);
    private static async Task<int[]> OrderedIds(CatalogHttpContext f, string table, int[] ids, string? comparison = null, string? value = null)
    {
        if (!CatalogContract.NamedTables.Contains(table, StringComparer.Ordinal) || comparison is not (null or ">" or ">=" or "<" or "<="))
            throw new ArgumentException("Undeclared independent plain-column ordering comparison.");
        await using var connection = await f.Database.Open(f.Token);
        await using var command = new NpgsqlCommand("SELECT \"Id\" FROM dbo.\"" + table + "\" WHERE \"Id\"=ANY(@ids)" +
            (comparison == null ? "" : " AND \"Name\" " + comparison + " @value") + " ORDER BY \"Name\",\"Id\"", connection);
        command.Parameters.AddWithValue("ids", ids); if (comparison != null) command.Parameters.AddWithValue("value", value!);
        await using var reader = await command.ExecuteReaderAsync(f.Token); List<int> result = [];
        while (await reader.ReadAsync(f.Token)) result.Add(reader.GetInt32(0));
        return result.ToArray();
    }
    private static async Task FilterExportPage(CatalogHttpContext f, string table)
    {
        var child = "filter-export-page/" + table; var names = new[] { "Http " + table + " Page a", "Http " + table + " Page á", "Http " + table + " Page z" };
        List<int> ids = []; foreach (var name in names) ids.Add(await f.Create(table, f.Payload(table, name)));
        var filter = E(("Criteria", Domain(ids)), ("EqualityFilter", E(("Name", "http " + table + " page A"))));
        var exact = await f.Call(table, "List", filter, "N/" + child + "/exact-filter");
        f.Check("N", child, "exact-filter", Selection(exact, [ids[0]]) && JsonMatches(Entities(exact).Single(), E(("Name", names[0]))), new { id = ids[0], name = names[0] }, exact.Observation);
        var descriptor = NameExport(table);
        foreach (var culture in new[] { "en-US", "vi-VN" })
        {
            var response = await f.Export(f.Admin, table, Merge(filter, ("ExportColumns", new[] { "Name" })), "N/" + child + "/export." + culture, culture);
            var passed = Workbook(response, culture == "vi-VN" ? descriptor.Vietnamese : descriptor.English, [names[0]], out var actual);
            f.Check("N", child, "export." + culture, passed, new { ids = new[] { ids[0] }, names = new[] { names[0] } }, actual);
        }
        var sqlOrder = await OrderedIds(f, table, ids.ToArray()); List<int> combined = [];
        foreach (var skip in new[] { 0, 2 })
        {
            var response = await f.Call(table, "List", E(("Criteria", Domain(ids)), ("Sort", new[] { "Name", "Id" }), ("Skip", skip), ("Take", 2)), "N/" + child + "/page-" + skip);
            var actual = EntityIds(response); var expected = sqlOrder.Skip(skip).Take(2).ToArray(); combined.AddRange(actual);
            f.Check("N", child, "page-" + skip, response.Result.Success && response.Result.Json.GetProperty("TotalCount").GetInt32() == 3 && actual.SequenceEqual(expected),
                new { totalCount = 3, expected }, new { response.Observation, actual });
        }
        f.Check("N", child, "sql-order", combined.SequenceEqual(sqlOrder) && sqlOrder.Length == 3 && sqlOrder.Distinct().Count() == 3 && sqlOrder.Order().SequenceEqual(ids.Order()),
            "Independent plain SQL ORDER BY Name,Id; all three IDs once", new { sqlOrder, combined, declared = ids });
        foreach (var id in ids) await f.Delete(table, id);
    }
    private static async Task Nonunique(CatalogHttpContext f)
    {
        var prefixes = new Dictionary<string, string> { ["Product"] = "PRD", ["Customer"] = "CST", ["Vendor"] = "VND", ["CustomerContact"] = "CC", ["VendorContact"] = "VC" };
        foreach (var table in CatalogContract.NumberedTables)
        {
            var child = "nonunique/" + table; var before = await f.Rows("NumberSequence");
            var baseline = Convert.ToInt32(before.Single(x => (string)x["SequenceKey"]! == table)["LastValue"], CultureInfo.InvariantCulture);
            var ids = new List<int>();
            foreach (var step in new[] { "create-first", "create-second" })
            {
                var response = await f.Call(table, "Create", E(("Entity", f.Payload(table, "Http nonunique name"))), "N/" + child + "/" + step);
                f.Check("N", child, step, response.Result.Success && response.Result.Json.TryGetProperty("EntityId", out var identity) && identity.ValueKind == JsonValueKind.Number,
                    "200 and native identity for a numbered, nonunique-Name entity", response.Observation);
                ids.Add(EntityId(response));
            }
            var rows = new[] { await f.Stored(table, ids[0]), await f.Stored(table, ids[1]) }; var after = await f.Rows("NumberSequence");
            var numbers = new[] { prefixes[table] + "-" + (baseline + 1).ToString("D6", CultureInfo.InvariantCulture), prefixes[table] + "-" + (baseline + 2).ToString("D6", CultureInfo.InvariantCulture) };
            f.Check("N", child, "identity-numbers", ids[0] != ids[1] && (string)rows[0]["Number"]! == numbers[0] && (string)rows[1]["Number"]! == numbers[1] &&
                CatalogHttpCrudCases.CounterDelta(before, after, table, 2),
                new { numbers, oneNamespaceAdvance = 2 }, new { ids, rows, before, after });
            f.Check("N", child, "storage", rows.All(row => (string)row["Name"]! == "Http nonunique name"), "Both independent rows keep the same display Name", rows);
            foreach (var id in ids) await f.Delete(table, id);
        }
    }
    private static async Task Pairs(CatalogHttpContext f)
    {
        foreach (var pair in CatalogContract.NameCases)
        {
            var child = "pair/" + pair.Id;
            if (pair.Id == "empty-whitespace")
            {
                var before = await f.Snapshot("UnitMeasure");
                foreach (var (step, name) in new[] { ("left-required", pair.Left), ("right-required", pair.Right) })
                {
                    var response = await f.Call("UnitMeasure", "Create", E(("Entity", f.Payload("UnitMeasure", name))), "N/" + child + "/" + step);
                    f.Check("N", child, step, Error(response, "Required", "Name"), "400/Required(Name)", response.Observation);
                }
                var after = await f.Snapshot("UnitMeasure"); f.Check("N", child, "unchanged", before == after, "No row/counter change", new { before, after });
                continue;
            }
            var left = await f.Call("UnitMeasure", "Create", E(("Entity", f.Payload("UnitMeasure", pair.Left))), "N/" + child + "/left");
            f.Check("N", child, "left", left.Result.Success, "200 initial representative", left.Observation); var first = EntityId(left);
            var beforeRight = await f.Snapshot("UnitMeasure");
            var right = await f.Call("UnitMeasure", "Create", E(("Entity", f.Payload("UnitMeasure", pair.Right))), "N/" + child + "/right");
            f.Check("N", child, "right", pair.Equal ? Error(right, "UniqueViolation", "Name") && beforeRight == await f.Snapshot("UnitMeasure") : right.Result.Success && EntityId(right) != first,
                pair.Equal ? "Equivalent key rejected unchanged" : "Accent/significant-character distinction has a separate identity", right.Observation);
            var second = pair.Equal ? first : EntityId(right); var ids = new[] { first, second }.Distinct().ToArray();
            foreach (var (step, value, wanted, equality) in new[]
            {
                ("equality-left", pair.Left, first, true), ("equality-right", pair.Right, second, true),
                ("criteria-left", pair.Left, first, false), ("criteria-right", pair.Right, second, false)
            })
            {
                var body = equality ? E(("Criteria", Domain(ids)), ("EqualityFilter", E(("Name", value)))) : E(("Criteria", And(Domain(ids), Eq("Name", value))));
                var response = await f.Call("UnitMeasure", "List", body, "N/" + child + "/" + step);
                f.Check("N", child, step, Selection(response, [wanted]), new { ids = new[] { wanted }, supplied = value }, response.Observation);
            }
            var expectedLeft = pair.Id.StartsWith("trim-", StringComparison.Ordinal) ? "EA" : pair.Left;
            var rows = new[] { await f.Stored("UnitMeasure", first), await f.Stored("UnitMeasure", second) };
            var retrieved = await f.Call("UnitMeasure", "List", E(("Criteria", Domain(ids))), "N/" + child + "/display");
            var display = Selection(retrieved, ids) && JsonMatches(Entities(retrieved).Single(x => x.GetProperty("Id").GetInt32() == first), E(("Name", expectedLeft))) &&
                (string)rows[0]["Name"]! == expectedLeft && (string)rows[1]["Name"]! == (pair.Equal ? expectedLeft : pair.Right) &&
                (pair.Equal || JsonMatches(Entities(retrieved).Single(x => x.GetProperty("Id").GetInt32() == second), E(("Name", pair.Right))));
            f.Check("N", child, "display", display, new { expectedLeft, expectedRight = pair.Equal ? expectedLeft : pair.Right }, new { rows, retrieved.Observation });
            var counters = await f.Rows("NumberSequence"); foreach (var id in ids) await f.Delete("UnitMeasure", id);
            f.Check("N", child, "cleanup", (await f.Rows("UnitMeasure")).All(x => !ids.Contains((int)x["Id"]!)) && Same(counters, await f.Rows("NumberSequence")),
                "Owned representatives absent, counters unchanged", new { ids });
        }
    }

    private static object Binary(object left, string op, object? right) => new object?[] { left, op, right };
    private static object Function(string name, object argument) => new object[] { "function", new object[] { name, argument } };
    private static async Task ObserveList(CatalogHttpContext f, string child, object body, int[] ids, string table = "UnitMeasure", bool error = false)
    {
        var before = await f.Snapshot(table);
        var response = await f.Call(table, "List", body, "N/" + child);
        f.Check("N", child, "response", error ? Error(response, "Exception", status: 500) : Selection(response, ids),
            error ? "500/Exception; native raw empty IN remains invalid SQL, component SQLSTATE is separate evidence" : new { ids }, response.Observation);
        var after = await f.Snapshot(table); f.Check("N", child, "unchanged", before == after, "Read cannot change rows or counters", new { before, after });
    }
    private static async Task Operators(CatalogHttpContext f)
    {
        var names = new[] { "Filter EA", "Filter a", "Filter á", "Filter a\u0306\u0301", "Filter Straße" };
        List<int> ids = []; foreach (var name in names) ids.Add(await f.Create("UnitMeasure", f.Payload("UnitMeasure", name)));
        var domain = Domain(ids); var ea = ids[0]; var sharp = ids[4];
        object Criteria(object criterion) => E(("Criteria", And(domain, criterion)));
        object Equality(object? value) => E(("Criteria", domain), ("EqualityFilter", E(("Name", value))));
        foreach (var (id, body, expected) in new (string, object, int[])[]
        {
            ("equality-scalar", Equality("filter ea"), [ea]), ("equality-array", Equality(new[] { "filter ea", "FILTER STRASSE" }), [ea, sharp]),
            ("eq", Criteria(Eq("Name", "filter ea")), [ea]), ("ne", Criteria(Binary(Field("Name"), "!=", "filter ea")), ids.Skip(1).ToArray()),
            ("in", Criteria(In("Name", ["filter ea", "FILTER STRASSE"])), [ea, sharp]),
            ("not-in", Criteria(In("Name", ["filter ea", "FILTER STRASSE"], true)), ids.Skip(1).Take(3).ToArray()),
            ("nested", Criteria(And(Binary(Eq("Name", "filter ea"), "or", In("Name", ["FILTER STRASSE"])), Binary(Field("Name"), "!=", "FILTER Á"))), [ea, sharp]),
            ("eq-null", Criteria(Eq("Name", null)), []), ("ne-null", Criteria(Binary(Field("Name"), "!=", null)), []),
            ("in-null-value", Criteria(In("Name", [null, "filter ea"])), [ea]), ("not-in-null-value", Criteria(In("Name", [null, "filter ea"], true)), []),
            ("is-null", Criteria(new object[] { "is null", Field("Name") }), []), ("is-not-null", Criteria(new object[] { "is not null", Field("Name") }), ids.ToArray()),
            ("equality-null", Equality(null), ids.ToArray()), ("equality-empty-string", Equality(""), ids.ToArray()), ("equality-empty-array", Equality(Array.Empty<string>()), ids.ToArray()),
            ("upper-field", Criteria(Binary(Function("UPPER", Field("Name")), "=", "FILTER EA")), [ea]),
            ("upper-value", Criteria(Binary(Field("Name"), "=", Function("UPPER", "filter ea"))), [])
        }) await ObserveList(f, "operator/" + id, body, expected);
        await ObserveList(f, "operator/raw-empty-in", Criteria(In("Name", [])), [], error: true);
        await ObserveList(f, "operator/raw-empty-not-in", Criteria(In("Name", [], true)), [], error: true);
        var before = await f.Snapshot("UnitMeasure");
        var mixed = await f.Call("UnitMeasure", "List", E(("Criteria", domain), ("EqualityFilter", E(("Name", "filter ea"), ("Id", ea.ToString(CultureInfo.InvariantCulture))))), "N/operator/native-non-equality/mixed");
        f.Check("N", "operator/native-non-equality", "mixed", Selection(mixed, [ea]), "Name exactness and native Int32 conversion compose", mixed.Observation);
        foreach (var (step, op) in new[] { ("greater", ">"), ("greater-or-equal", ">="), ("less", "<"), ("less-or-equal", "<=") })
        {
            var expected = await OrderedIds(f, "UnitMeasure", ids.ToArray(), op, "Filter EA");
            var response = await f.Call("UnitMeasure", "List", Criteria(Binary(Field("Name"), op, "Filter EA")), "N/operator/native-non-equality/" + step);
            f.Check("N", "operator/native-non-equality", step, Selection(response, expected), new { plainSqlColumnOperator = op, expected }, response.Observation);
        }
        var after = await f.Snapshot("UnitMeasure"); f.Check("N", "operator/native-non-equality", "unchanged", before == after, "No mutation", new { before, after });
        foreach (var id in ids) await f.Delete("UnitMeasure", id);
    }
    private static async Task Rejections(CatalogHttpContext f)
    {
        var upperName = Function("UPPER", Field("Name"));
        foreach (var (id, table, body, code, arguments, status) in new (string, string, object, string, string?, int)[]
        {
            ("unknown-field", "UnitMeasure", E(("Criteria", Eq("MissingName", "ea"))), "InvalidCriteriaField", "MissingName", 400),
            ("nonbare-alias", "UnitMeasure", E(("Criteria", Eq("T0.Name", "ea"))), "InvalidCriteriaField", null, 400),
            ("nonbare-sql", "UnitMeasure", E(("Criteria", Eq("Name); DROP TABLE UnitMeasure;--", "ea"))), "InvalidCriteriaField", null, 400),
            ("upper-alias", "UnitMeasure", E(("Criteria", Binary(Function("UPPER", Field("T0.Name")), "=", "EA"))), "InvalidCriteriaField", null, 400),
            ("upper-unknown", "UnitMeasure", E(("Criteria", Binary(Function("UPPER", Field("MissingName")), "=", "EA"))), "InvalidCriteriaField", "MissingName", 400),
            ("upper-sql", "UnitMeasure", E(("Criteria", Binary(Function("UPPER", Field("Name); DROP TABLE UnitMeasure;--")), "=", "EA"))), "InvalidCriteriaField", null, 400),
            ("unbound-parameter", "UnitMeasure", E(("Criteria", Binary(Field("Name"), "=", new[] { "@unbound" }))), "UnsupportedCriteriaType", null, 400),
            ("upper-nested-function", "UnitMeasure", E(("Criteria", Binary(Function("UPPER", upperName), "=", "EA"))), "UnsupportedCriteriaType", null, 400),
            ("upper-nonstring-value", "UnitMeasure", E(("Criteria", Binary(Function("UPPER", 7), "=", "EA"))), "UnsupportedCriteriaType", null, 400),
            ("tax-hidden-field", "Tax", E(("Criteria", Eq("Percentage", 7))), "CantFilterField", "Percentage", 400),
            ("tax-hidden-upper", "Tax", E(("Criteria", Binary(Function("UPPER", Field("Percentage")), "=", "7"))), "CantFilterField", "Percentage", 400),
            ("tax-hidden-equality", "Tax", E(("EqualityFilter", E(("Percentage", 7)))), "Exception", null, 500),
            ("unregistered-name-key", "UnitMeasure", E(("Criteria", Binary(Function("CatalogNameKey", Field("Name")), "=", "ea"))), "Exception", null, 500),
            ("nested-array-value", "UnitMeasure", E(("Criteria", Binary(Field("Name"), "in", new object[] { new object[] { Eq("Name", "ea") } }))), "Exception", null, 500)
        })
        {
            var before = await f.Snapshot(table); var response = await f.Call(table, "List", body, "N/reject/" + id);
            f.Check("N", "reject/" + id, "error", Error(response, code, arguments, status), new { status, code, arguments }, response.Observation);
            var after = await f.Snapshot(table); f.Check("N", "reject/" + id, "unchanged", before == after, "No schema/data/counter change", new { before, after });
        }
    }
    private static async Task Literals(CatalogHttpContext f)
    {
        foreach (var (label, name, equivalent) in new[]
        {
            ("apostrophe", "Bound O'EA", "bound o'ea"), ("percent", "Bound A%B", "bound a%b"), ("underscore", "Bound A_B", "bound a_b"),
            ("backslash", "Bound A\\B", "bound a\\b"), ("sql-looking", "Bound x'); DROP TABLE UnitMeasure;--", "bound x'); DROP TABLE UnitMeasure;--")
        })
        {
            var child = "literal/" + label; var id = await f.Create("UnitMeasure", f.Payload("UnitMeasure", name)); var before = await f.Snapshot("UnitMeasure");
            foreach (var (step, clause) in new[] { ("eq", Eq("Name", equivalent)), ("in", In("Name", [equivalent, "Absent bound item"])) })
            {
                var response = await f.Call("UnitMeasure", "List", E(("Criteria", And(Domain([id]), clause))), "N/" + child + "/" + step);
                f.Check("N", child, step, Selection(response, [id]), new { id, literal = equivalent }, response.Observation);
            }
            var retrieve = await f.Call("UnitMeasure", "Retrieve", E(("EntityId", id)), "N/" + child + "/retrieve");
            f.Check("N", child, "retrieve", retrieve.Result.Success && JsonMatches(Entity(retrieve), E(("Id", id), ("Name", name))) && (string)(await f.Stored("UnitMeasure", id))["Name"]! == name,
                new { id, name }, retrieve.Observation);
            var after = await f.Snapshot("UnitMeasure"); f.Check("N", child, "unchanged", before == after, "Exact literal read, schema/rows/counters intact", new { before, after });
            await f.Delete("UnitMeasure", id);
        }
    }
    private static async Task Searches(CatalogHttpContext f)
    {
        string[] names = ["Search A%B", "Search A_B", "Search A\\B", "Search A!B", "Search A[B", "Search AxB", "Search Alpha", "Search Álpha", "Search O'EA"];
        string[] slashNames = ["Slash \\A", "Slash \\\\A", "Slash \\%A", "Slash \\_A", "Slash \\!A", "Slash \\[A", "Slash \\\\%_!A", "Slash Tail\\", "Slash XA", "Slash %_!A", "Slash TailX", "Slash !\\A"];
        List<int> ids = []; foreach (var name in names) ids.Add(await f.Create("UnitMeasure", f.Payload("UnitMeasure", name)));
        List<int> slash = []; foreach (var name in slashNames) slash.Add(await f.Create("UnitMeasure", f.Payload("UnitMeasure", name)));
        object Contains(IEnumerable<int> domain, string text) => E(("Criteria", Domain(domain)), ("ContainsField", "Name"), ("ContainsText", text));
        object Like(IEnumerable<int> domain, string pattern, bool escape = false) => E(("Criteria", And(Domain(domain), escape
            ? new object[] { Field("Name"), "like", pattern, "!" } : Binary(Field("Name"), "like", pattern))));
        await ObserveList(f, "search/contains-accent", Contains(ids, "search al"), [ids[6]]);
        await ObserveList(f, "search/intentional-like", Like(ids, "search a%b"), ids.Take(6).ToArray());
        await ObserveList(f, "search/prefix-like", Like(ids, "search a%"), ids.Take(7).ToArray());
        await ObserveList(f, "search/escaped-like", Like(ids, "search a!%b", true), [ids[0]]);
        await ObserveList(f, "search/raw-backslash-like", Like(slash, "slash \\\\a"), [slash[0]]);
        foreach (var (label, value, index) in new[] { ("percent", "%", 0), ("underscore", "_", 1), ("backslash", "\\", 2), ("escape", "!", 3), ("bracket", "[", 4), ("apostrophe", "O'EA", 8) })
            await ObserveList(f, "contains-literal/" + label, Contains(ids, value), [ids[index]]);
        foreach (var (label, value, indices) in new (string, string, int[])[]
        {
            ("one", "\\", [0, 1, 2, 3, 4, 5, 6, 7, 11]), ("repeated", "\\\\", [1, 6]), ("percent", "\\%", [2, 6]),
            ("underscore", "\\_", [3]), ("escape", "\\!", [4]), ("bracket", "\\[", [5]), ("combined", "\\\\%_!", [6]),
            ("trailing", "tail\\", [7]), ("escape-before", "!\\", [11])
        }) await ObserveList(f, "contains-backslash/" + label, Contains(slash, value), indices.Select(i => slash[i]).ToArray());
        foreach (var id in ids.Concat(slash)) await f.Delete("UnitMeasure", id);
    }
    private static async Task ScopedNames(CatalogHttpContext f, CatalogHttpScopeCases.State scope)
    {
        var child = "scope/warehouse-exact"; var ids = new[] { scope.A, scope.B }; var actor = scope.Actor.Session;
        foreach (var (step, body, expected) in new (string, object, int[])[]
        {
            ("visible", E(("Criteria", Domain(ids)), ("EqualityFilter", E(("Name", "http scope A")))), [scope.A]),
            ("hidden", E(("Criteria", Domain(ids)), ("EqualityFilter", E(("Name", "http scope B")))), []),
            ("in", E(("Criteria", And(Domain(ids), In("Name", ["http scope A", "http scope B"])))), [scope.A]),
            ("selection", E(("Criteria", Domain(ids)), ("ColumnSelection", "Lookup")), [scope.A])
        })
        {
            var response = await f.Call("Warehouse", "List", body, "N/" + child + "/" + step, actor);
            f.Check("N", child, step, Selection(response, expected), expected, response.Observation);
        }
        var export = await f.Export(actor, "Warehouse", E(("Criteria", And(Domain(ids), In("Name", ["http scope A", "http scope B"]))), ("ExportColumns", new[] { "Name" })), "N/" + child + "/export", "en-US");
        f.Check("N", child, "export", Workbook(export, "Name", ["Http scope A"], out var workbook), "Only permitted A in exported exact-Name selection", workbook);
        var hidden = await f.Call("Warehouse", "Retrieve", E(("EntityId", scope.B)), "N/" + child + "/hidden-retrieve", actor);
        f.Check("N", child, "hidden-retrieve", Error(hidden, "EntityNotFound"), "400/EntityNotFound; Name filtering does not bypass scope", hidden.Observation);
        var before = await f.Snapshot("Warehouse", "UserWarehouseGrant");
        var duplicate = await f.Call("Warehouse", "Update", E(("EntityId", scope.A), ("Entity", E(("Name", "http scope B")))), "N/scope/warehouse-hidden-duplicate", actor);
        f.Check("N", "scope/warehouse-hidden-duplicate", "error", Error(duplicate, "UniqueViolation", "Name"), "Global uniqueness still rejects a key on hidden B", duplicate.Observation);
        var after = await f.Snapshot("Warehouse", "UserWarehouseGrant"); f.Check("N", "scope/warehouse-hidden-duplicate", "unchanged", before == after, "A/B, grants and counters unchanged", new { before, after });
    }
}
