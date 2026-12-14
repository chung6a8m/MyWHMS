using System.Globalization;
using System.Text.Json;
using Npgsql;

namespace PostgresFixture;

internal sealed class CatalogHttpContext : IDisposable
{
    internal sealed record Actor(int Id, string Username, HttpCases.Session Session);
    internal sealed record ExportDescriptor(string Table, string Column, string SqlField, string English, string Vietnamese);
    internal sealed record Response(HttpCases.Result Result, CatalogHttpEvidence.Body? Original)
    {
        public object Observation => new { response = Result.Observation, Original };
    }
    public static readonly string[] OperationalPermissions = ["Warehouse:View", "Warehouse:Create", "Warehouse:Update", "Warehouse:Delete", "Warehouse:Export"];
    public static readonly string[] CreateOrder = ["Warehouse", "UnitMeasure", "ProductGroup", "CustomerGroup", "CustomerCategory", "VendorGroup", "VendorCategory",
        "Tax", "Product", "ProductUnitConversion", "Customer", "Vendor", "CustomerContact", "VendorContact", "UserWarehouseGrant"];
    public static readonly ExportDescriptor[] Exports =
    [
        new("CompanySettings", "Name", "Name", "Name", "Tên công ty"),
        new("NumberSequence", "SequenceKey", "SequenceKey", "Sequence Key", "Khóa dãy số"),
        new("Tax", "PercentageText", "Percentage", "Percentage", "Thuế suất (%)"),
        new("Warehouse", "Name", "Name", "Name", "Tên kho"), new("UnitMeasure", "Name", "Name", "Name", "Tên đơn vị tính"),
        new("ProductGroup", "Name", "Name", "Name", "Tên nhóm sản phẩm"),
        new("Product", "UnitPriceDisplay", "UnitPrice", "Unit Price", "Đơn giá"),
        new("ProductUnitConversion", "FactorText", "Factor", "Factor", "Hệ số quy đổi"),
        new("CustomerGroup", "Name", "Name", "Name", "Tên nhóm khách hàng"), new("CustomerCategory", "Name", "Name", "Name", "Tên phân loại khách hàng"),
        new("Customer", "Name", "Name", "Name", "Tên khách hàng"), new("CustomerContact", "Name", "Name", "Name", "Tên người liên hệ"),
        new("VendorGroup", "Name", "Name", "Name", "Tên nhóm nhà cung cấp"), new("VendorCategory", "Name", "Name", "Name", "Tên phân loại nhà cung cấp"),
        new("Vendor", "Name", "Name", "Name", "Tên nhà cung cấp"), new("VendorContact", "Name", "Name", "Name", "Tên người liên hệ")
    ];
    public readonly PostgresDatabase Database;
    public readonly Receipt Receipt;
    public readonly CatalogHttpCaseBook Book;
    public readonly CatalogHttpEvidence Evidence;
    public readonly CancellationToken Token;
    public readonly HttpCases.Session Admin;
    public readonly List<object> Transports = [];
    public readonly Dictionary<string, int> Ids = new(StringComparer.Ordinal);
    public readonly Dictionary<string, int> Excluded = new(StringComparer.Ordinal);
    public readonly Dictionary<string, Dictionary<string, object?>> Expected = new(StringComparer.Ordinal);
    public readonly List<Actor> Actors = [];
    public readonly List<int> Grants = [];
    private readonly Uri address;
    private int actorNumber;
    public int AdminGrant { get; private set; }
    public int AlternateUnit { get; set; }
    public Dictionary<string, object?> OriginalCompany { get; set; } = [];

    public CatalogHttpContext(Uri address, PostgresDatabase database, Receipt receipt, string report, CancellationToken token)
    {
        this.address = address; Database = database; Receipt = receipt; Token = token;
        Book = new(receipt, report); Evidence = new(report); Admin = new(address, Transports, safeAuthEvidence: true);
        receipt.Facts["catalogHttpTransport"] = Transports;
        receipt.Facts["catalogHttpBusinessBodies"] = new { index = "http-business-index.json", directory = "http-business", originals = "secret-free business entity bytes only" };
    }
    public static Dictionary<string, object?> E(params (string Key, object? Value)[] items) => items.ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal);
    public static Dictionary<string, object?> Merge(IReadOnlyDictionary<string, object?> original, params (string Key, object? Value)[] patch)
    {
        var copy = original.ToDictionary(x => x.Key, x => x.Value, StringComparer.Ordinal);
        foreach (var (key, value) in patch) copy[key] = value;
        return copy;
    }
    public static string Module(string table) => table switch
    {
        "CompanySettings" or "NumberSequence" or "Tax" => "Settings/" + table,
        "UserWarehouseGrant" => "WarehouseSecurity/" + table,
        _ when CatalogContract.CatalogTableNames.Contains(table, StringComparer.Ordinal) => "MasterData/" + table,
        _ => throw new ArgumentOutOfRangeException(nameof(table))
    };
    public static string KeyField(string table) => "Id";
    public int Key(string table) => table == "CompanySettings" ? 1 : Ids[table];
    public async Task<Response> Service(HttpCases.Session session, string route, object body, string observation)
    {
        var result = await session.Service(route, body, Token);
        return new(result, route == "Administration/User/Create" ? null : Evidence.Capture("POST", "/Services/" + route, observation, result));
    }
    public Task<Response> Call(string table, string action, object body, string observation, HttpCases.Session? session = null) =>
        Service(session ?? Admin, Module(table) + "/" + action, body, observation);
    public HttpCases.Session NewSession() => new(address, Transports, safeAuthEvidence: true);
    public static object ActionBody(string table, string action, object id, Dictionary<string, object?> entity) => action switch
    {
        "Create" => E(("Entity", entity)), "Update" => E(("EntityId", id), ("Entity", entity)),
        "Retrieve" or "Delete" => E(("EntityId", id)),
        "List" or "ListExcel" => ById(id, KeyField(table)), "Summary" => E(),
        _ => throw new ArgumentOutOfRangeException(nameof(action))
    };
    public async Task<Response> Dynamic(HttpCases.Session session, string name, bool script, string observation)
    {
        var route = script ? "/DynJS.axd/" + name + ".js" : "/DynamicData/" + name;
        var result = await session.Send("GET", route, Token);
        return new(result, Evidence.Capture("GET", route, observation, result));
    }
    public async Task<Response> Status(HttpCases.Session session, string query = "?refreshAuthorization=true&refreshWarehouseScope=true") =>
        new(await session.Send("GET", "/Account/SessionStatus" + query, Token), null);
    public void Check(string group, string child, string step, bool passed, object? expected, object? actual) => Book.Check(group, child, step, passed, expected, actual);
    public static bool PrivateNoStore(string? cache)
    {
        var directives = cache?.Split(',', StringSplitOptions.TrimEntries);
        return directives is { Length: 2 } &&
            ((string.Equals(directives[0], "private", StringComparison.OrdinalIgnoreCase) && string.Equals(directives[1], "no-store", StringComparison.OrdinalIgnoreCase)) ||
             (string.Equals(directives[0], "no-store", StringComparison.OrdinalIgnoreCase) && string.Equals(directives[1], "private", StringComparison.OrdinalIgnoreCase)));
    }
    public static bool Error(Response response, string code, string? arguments = null, int status = 400)
    {
        var value = response.Result;
        return value.Status == status && value.Json.ValueKind == JsonValueKind.Object &&
            value.Json.TryGetProperty("Error", out var error) && error.ValueKind == JsonValueKind.Object && value.Code == code &&
            (arguments == null ? !error.TryGetProperty("Arguments", out _) : error.TryGetProperty("Arguments", out var field) && field.GetString() == arguments) &&
            !error.TryGetProperty("Details", out _) &&
            (code != "EntityNotFound" || EntityNotFoundEnvelope(value.Json));
    }
    // The native missing-entity envelope must not carry a success payload or
    // other top-level data. Equal status/code alone cannot prove concealment.
    private static bool EntityNotFoundEnvelope(JsonElement json) =>
        json.ValueKind == JsonValueKind.Object &&
        json.EnumerateObject().Count() == 1 &&
        json.TryGetProperty("Error", out var error) && error.ValueKind == JsonValueKind.Object &&
        error.EnumerateObject().All(property => property.Name is "Code" or "Message") &&
        error.EnumerateObject().Select(property => property.Name).Distinct(StringComparer.Ordinal).Count() == error.EnumerateObject().Count();

    internal static bool EntityNotFoundDisclosureGuards()
    {
        static bool Accept(string body)
        {
            using var document = JsonDocument.Parse(body);
            return Error(new Response(new HttpCases.Result(400, body, document.RootElement,
                "application/json", null, null, null, null, false), null), "EntityNotFound");
        }

        return Accept("""{"Error":{"Code":"EntityNotFound","Message":"Not found"}}""") &&
            !Accept("""{"Error":{"Code":"EntityNotFound","Message":"Not found"},"Entity":{"Id":42,"Name":"Hidden"}}""") &&
            !Accept("""{"Error":{"Code":"EntityNotFound"},"Entities":[{"Id":42}]}""") &&
            !Accept("""{"Error":{"Code":"EntityNotFound"},"EntityId":42}""") &&
            !Accept("""{"Error":{"Code":"EntityNotFound","Payload":{"Id":42}}}""") &&
            !Accept("""{"Error":{"Code":"EntityNotFound"},"Error":{"Code":"EntityNotFound"}}""");
    }
    public static int EntityId(Response response) => response.Result.Success && response.Result.Json.TryGetProperty("EntityId", out var id) && id.ValueKind == JsonValueKind.Number
        ? id.GetInt32() : throw new InvalidOperationException("Expected a successful native numeric EntityId.");
    public static JsonElement Entity(Response response) => response.Result.Json.GetProperty("Entity");
    public static JsonElement[] Entities(Response response) => response.Result.Success && response.Result.Json.TryGetProperty("Entities", out var entities) && entities.ValueKind == JsonValueKind.Array
        ? entities.EnumerateArray().Select(x => x.Clone()).ToArray() : [];
    public static int[] EntityIds(Response response) => Entities(response).Select(x => x.GetProperty("Id").GetInt32()).ToArray();
    public static bool Selection(Response response, IEnumerable<int> expected, bool ordered = false)
    {
        if (!response.Result.Success || !response.Result.Json.TryGetProperty("Entities", out _) || !response.Result.Json.TryGetProperty("TotalCount", out var count)) return false;
        var actual = EntityIds(response); var wanted = expected.ToArray();
        return count.GetInt32() == wanted.Length && (ordered ? actual.SequenceEqual(wanted) : actual.Order().SequenceEqual(wanted.Order()));
    }
    public static object Field(string field) => new object[] { field };
    public static object Eq(string field, object? value) => new object?[] { Field(field), "=", value };
    public static object In(string field, IEnumerable<object?> values, bool not = false) => new object?[] { Field(field), not ? "not in" : "in", new object[] { values.ToArray() } };
    public static object Domain(IEnumerable<int> ids) => In("Id", ids.Cast<object?>());
    public static object And(object left, object right) => new object[] { left, "and", right };
    public static object ById(object id, string field = "Id") => E(("EqualityFilter", E((field, id))));
    public static bool JsonMatches(JsonElement entity, IReadOnlyDictionary<string, object?> expected) => entity.ValueKind == JsonValueKind.Object && expected.All(pair =>
    {
        if (!entity.TryGetProperty(pair.Key, out var value)) return pair.Value == null;
        if (pair.Value == null) return false; // Native row serialization omits null members.
        return pair.Value switch
        {
            string text => value.ValueKind == JsonValueKind.String && value.GetString() == text,
            bool boolean => value.ValueKind is JsonValueKind.True or JsonValueKind.False && value.GetBoolean() == boolean,
            byte or short or int or long or decimal => value.ValueKind == JsonValueKind.Number && value.GetDecimal() == Convert.ToDecimal(pair.Value, CultureInfo.InvariantCulture),
            _ => throw new InvalidOperationException("Undeclared native value comparison: " + pair.Key)
        };
    });
    public static bool StoredMatches(IReadOnlyDictionary<string, object?> actual, IReadOnlyDictionary<string, object?> expected) =>
        expected.All(pair => actual.TryGetValue(pair.Key, out var value) && EqualValue(value, pair.Value));
    private static bool EqualValue(object? actual, object? expected) => actual == null || expected == null ? actual == expected :
        actual is byte or short or int or long or decimal && expected is byte or short or int or long or decimal
            ? Convert.ToDecimal(actual, CultureInfo.InvariantCulture) == Convert.ToDecimal(expected, CultureInfo.InvariantCulture) : Equals(actual, expected);
    public static bool Same(object? left, object? right) => JsonSerializer.Serialize(left, Receipt.Json) == JsonSerializer.Serialize(right, Receipt.Json);

    public async Task<Dictionary<string, object?>[]> Rows(string table, string? filter = null, params NpgsqlParameter[] parameters)
    {
        string[] columns; string order;
        var contract = CatalogContract.Tables.SingleOrDefault(x => x.Name == table);
        if (contract == null) throw new InvalidOperationException("Undeclared observer table: " + table);
        columns = table == "Users" ? ["UserId", "Username", "DisplayName", "Source", "IsActive"] : contract.Columns.Select(x => x.Name).ToArray();
        order = contract.PrimaryKey ?? "Version";
        await using var connection = await Database.Open(Token);
        await using var command = new NpgsqlCommand("SELECT " + string.Join(',', columns.Select(x => "\"" + x + "\"")) + " FROM dbo.\"" + table + "\"" +
            (filter == null ? "" : " WHERE " + filter) + " ORDER BY \"" + order + "\"", connection);
        command.Parameters.AddRange(parameters);
        await using var reader = await command.ExecuteReaderAsync(Token);
        List<Dictionary<string, object?>> rows = [];
        while (await reader.ReadAsync(Token))
        {
            Dictionary<string, object?> row = new(StringComparer.Ordinal);
            for (int i = 0; i < columns.Length; i++) row[columns[i]] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            rows.Add(row);
        }
        return rows.ToArray();
    }
    public async Task<Dictionary<string, object?>> Stored(string table, object id) =>
        (await Rows(table, "\"" + KeyField(table) + "\"=@id", PostgresDatabase.P("id", id))).Single();
    public async Task<Dictionary<string, object?>> CounterBySequenceKey(string sequenceKey) =>
        (await Rows("NumberSequence", "\"SequenceKey\"=@key", PostgresDatabase.P("key", sequenceKey))).Single();
    public async Task<string> Snapshot(params string[] tables)
    {
        Dictionary<string, object?> snapshot = new(StringComparer.Ordinal);
        foreach (var table in tables.Append("NumberSequence").Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)) snapshot[table] = await Rows(table);
        return JsonSerializer.Serialize(snapshot, Receipt.Json);
    }
    public async Task Execute(string sql, params NpgsqlParameter[] parameters)
    {
        await using var connection = await Database.Open(Token);
        await PostgresDatabase.Execute(connection, sql, Token, parameters);
    }
    public async Task<int[]> SqlIds(string table, string predicate, params NpgsqlParameter[] parameters) =>
        (await Rows(table, predicate, parameters)).Select(x => Convert.ToInt32(x["Id"], CultureInfo.InvariantCulture)).ToArray();
    public async Task<int> Create(string table, Dictionary<string, object?> entity, string label = "setup", HttpCases.Session? session = null)
    {
        var response = await Call(table, "Create", E(("Entity", entity)), label, session);
        var id = EntityId(response);
        var expected = StorageValues(entity);
        if (!StoredMatches(await Stored(table, id), expected)) throw new InvalidOperationException("Native setup row does not match declared input: " + table);
        return id;
    }
    public async Task Update(string table, object id, Dictionary<string, object?> entity, string label = "setup", HttpCases.Session? session = null)
    {
        var response = await Call(table, "Update", E(("EntityId", id), ("Entity", entity)), label, session);
        if (!response.Result.Success || !StoredMatches(await Stored(table, id), StorageValues(entity)))
            throw new InvalidOperationException("Native setup update failed: " + table + "/" + response.Result.Code);
    }
    public async Task Delete(string table, object id, string label = "cleanup", HttpCases.Session? session = null)
    {
        var response = await Call(table, "Delete", E(("EntityId", id)), label, session);
        if (!response.Result.Success || (await Rows(table, "\"" + KeyField(table) + "\"=@id", PostgresDatabase.P("id", id))).Length != 0)
            throw new InvalidOperationException("Native dependency-cleared delete failed: " + table + "/" + response.Result.Code);
        if (table == "UserWarehouseGrant") Grants.Remove(Convert.ToInt32(id, CultureInfo.InvariantCulture));
    }
    public static Dictionary<string, object?> StorageValues(IReadOnlyDictionary<string, object?> entity)
    {
        Dictionary<string, object?> values = new(StringComparer.Ordinal);
        foreach (var (field, value) in entity)
            if (field is "UnitPriceText" or "FactorText" or "PercentageText")
                values[field[..^4]] = value == null ? null : decimal.Parse((string)value, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            else values[field] = value;
        return values;
    }
    public Dictionary<string, object?> Payload(string table, string? name = null)
    {
        var value = E(("Name", name ?? "Http " + table + " one"), ("Description", "initial"));
        if (table == "Product") foreach (var pair in E(("Physical", true), ("UnitPriceText", "9999999999999.123456"),
            ("BaseUnitMeasureId", Ids["UnitMeasure"]), ("ProductGroupId", Ids["ProductGroup"]))) value[pair.Key] = pair.Value;
        else if (table == "ProductUnitConversion") return E(("ProductId", Ids["Product"]), ("UnitMeasureId", AlternateUnit), ("FactorText", "9999999999.123456789"));
        else if (table is "Customer" or "Vendor") foreach (var pair in E(("Street", "Fixture Street"), ("City", "Fixture City"), ("State", "Fixture State"),
            ("ZipCode", "00123"), ("PhoneNumber", "0123456789"), ("EmailAddress", "party@example.test"),
            (table + "GroupId", Ids[table + "Group"]), (table + "CategoryId", Ids[table + "Category"]))) value[pair.Key] = pair.Value;
        else if (table is "CustomerContact" or "VendorContact") foreach (var pair in E(("JobTitle", "Fixture Role"), ("PhoneNumber", "0123456789"),
            ("EmailAddress", "contact@example.test"), (table[..^7] + "Id", Ids[table[..^7]]))) value[pair.Key] = pair.Value;
        else if (table == "Tax") value["PercentageText"] = "7.125001";
        else if (table == "UserWarehouseGrant") return E(("UserId", Database.OrdinaryId), ("WarehouseId", Ids["Warehouse"]), ("AllWarehouses", false));
        return value;
    }
    public async Task<Actor> NewActor(string label, params string[] permissions)
    {
        var username = "pg02http" + (++actorNumber).ToString("D3", CultureInfo.InvariantCulture);
        var created = await Service(Admin, "Administration/User/Create", new { Entity = new
        {
            Username = username, DisplayName = "PG02 " + label, Email = username + "@example.invalid", Password = Database.Password, PasswordConfirm = Database.Password
        } }, "setup/user-identity");
        var id = EntityId(created);
        var session = new HttpCases.Session(address, Transports, safeAuthEvidence: true);
        var actor = new Actor(id, username, session); Actors.Add(actor);
        await Permissions(actor, permissions);
        var login = await session.Login(username, Database.Password, id, Token);
        if (!login.Success || !session.AuthenticatedCookie) throw new InvalidOperationException("Native synthetic actor login failed.");
        return actor;
    }
    public async Task Permissions(Actor actor, params string[] keys)
    {
        var response = await Service(Admin, "Administration/UserPermission/Update", new
        {
            UserID = actor.Id, Permissions = keys.Select(key => new { PermissionKey = key, Granted = true }).ToArray()
        }, "setup/native-permission-transition");
        if (!response.Result.Success) throw new InvalidOperationException("Native permission replacement failed.");
        var stored = await Rows("UserPermissions", "\"UserId\"=@user", PostgresDatabase.P("user", actor.Id));
        if (!stored.Select(x => (string)x["PermissionKey"]!).Order(StringComparer.Ordinal).SequenceEqual(keys.Order(StringComparer.Ordinal)) ||
            stored.Any(x => !Equals(x["Granted"], true))) throw new InvalidOperationException("Native permission replacement did not persist the exact vector.");
    }
    public async Task<int> Grant(int user, int? warehouse, bool all)
    {
        var id = await Create("UserWarehouseGrant", E(("UserId", user), ("WarehouseId", warehouse), ("AllWarehouses", all)), "setup/native-scope-grant");
        Grants.Add(id); return id;
    }
    public async Task EnsureAdminScope()
    {
        if (AdminGrant == 0) AdminGrant = await Grant(Database.AdminId, null, true);
    }
    public async Task RemoveAdminScope()
    {
        if (AdminGrant != 0) { await Delete("UserWarehouseGrant", AdminGrant); AdminGrant = 0; }
    }
    public async Task<Response> Export(HttpCases.Session session, string table, object request, string label, string culture)
    {
        var prior = session.Culture;
        try { session.Culture = culture; return await Call(table, "ListExcel", request, label, session); }
        finally { session.Culture = prior; }
    }
    public static bool Workbook(Response response, string caption, string?[] expected, out object actual)
    {
        actual = response.Observation;
        if (!response.Result.Success || response.Result.ContentType != "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" ||
            response.Result.ContentDisposition?.StartsWith("attachment", StringComparison.OrdinalIgnoreCase) != true) return false;
        var workbook = CatalogWorkbookOracle.Read(response.Result.EntityBytes); var sheet = workbook.SingleSheet;
        var header = sheet.At(1, 1);
        var cells = Enumerable.Range(2, expected.Length).Select(row => sheet.At(row, 1)).ToArray();
        actual = new { response = response.Observation, worksheet = sheet };
        return header is { Kind: CatalogWorkbookOracle.CellKind.Text } && header.Text == caption &&
            sheet.Cells.All(x => x.Column == 1) && sheet.Rows.SequenceEqual(Enumerable.Range(1, expected.Length + 1)) &&
            cells.Select((cell, i) => expected[i] == null ? cell == null || cell.Kind == CatalogWorkbookOracle.CellKind.Blank || cell is { Kind: CatalogWorkbookOracle.CellKind.Text, Text.Length: 0 } :
                cell is { Kind: CatalogWorkbookOracle.CellKind.Text } && cell.Text == expected[i]).All(x => x);
    }
    public async Task<(bool Passed, object Actual)> ExportOne(string table, object id, string culture, HttpCases.Session? session = null,
        ExportDescriptor? descriptor = null, string? label = null)
    {
        var grid = descriptor ?? Exports.Single(x => x.Table == table);
        var stored = await Stored(table, id); var value = stored[grid.SqlField];
        var expected = value switch
        {
            decimal number => number.ToString(grid.SqlField == "Factor" ? "F9" : "F6", CultureInfo.InvariantCulture),
            null => null,
            _ => Convert.ToString(value, CultureInfo.InvariantCulture)
        };
        var response = await Export(session ?? Admin, table, E(("EqualityFilter", E((KeyField(table), id))), ("ExportColumns", new[] { grid.Column })),
            label ?? "C/crud/" + table + "/export." + culture, culture);
        var passed = Workbook(response, culture == "vi-VN" ? grid.Vietnamese : grid.English, [expected], out var actual);
        return (passed, new { stored, expected, actual });
    }
    public void Dispose()
    {
        Admin.Dispose(); foreach (var actor in Actors) actor.Session.Dispose();
    }
}
