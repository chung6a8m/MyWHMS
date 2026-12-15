using System.Text.Json;

namespace PostgresFixture;

internal static partial class CatalogBrowserCases
{
    private const string ScopeUsername = "pg02browserscope";
    private const string ScopeOriginal = "PG02 browser scope original";
    private static readonly string[] ScopeWarehouseNames = ["PG02 Browser Scope A", "PG02 Browser Scope B"];
    private static readonly string[] ScopePermissions =
    [
        "MasterData:Read", "Warehouse:View", "Warehouse:Create", "Warehouse:Update", "Warehouse:Delete", "Warehouse:Export"
    ];
    // Fixed vector independent of browser input. A specific grant remains on A
    // when all scope is added, so B can be genuinely deleted without an FK.
    private sealed record ScopeProbe(string Key, int Warehouses, bool Specific, bool All, int Visible,
        string? MissingPermission = null, bool Active = true, string? SaveKind = null);
    private static readonly ScopeProbe[] ScopeProbes =
    [
        new("admin-empty", 2, false, false, 0),
        new("actor-empty", 2, false, false, 0),
        new("actor-specific", 2, true, false, 1),
        new("actor-revoked-save", 2, false, false, 0, SaveKind: "revoked"),
        new("actor-revoked-grid", 2, false, false, 0),
        new("actor-restored", 2, true, false, 1),
        new("actor-all", 2, true, true, 2),
        new("actor-deleted-save", 1, true, true, 1, SaveKind: "deleted"),
        new("actor-deleted-grid", 1, true, true, 1),
        new("actor-no-export", 1, true, true, 1, MissingPermission: "Warehouse:Export"),
        new("actor-no-view", 1, true, true, 0, MissingPermission: "Warehouse:View"),
        new("actor-permissions-restored", 1, true, true, 1),
        new("actor-inactive-save", 1, true, true, 0, Active: false, SaveKind: "inactive"),
        new("actor-reactivated-old-cookie", 1, true, true, 1)
    ];

    private static async Task RunWarehouseScope(PostgresDatabase database, Receipt receipt,
        ApplicationArtifact artifact, string report, string script, string playwright, Uri address,
        string chrome, CancellationToken token)
    {
        var browserReport = Path.Combine(report, "browser-scope");
        Directory.CreateDirectory(browserReport);
        var sqlPath = Path.Combine(browserReport, "sql-scope-observations.jsonl");
        using var sqlEvidence = new StreamWriter(new FileStream(sqlPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
        var observations = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        int[]? originalIds = null;
        int? originalActor = null;
        await RunBrowser(receipt, artifact, report, browserReport, script, playwright, address, database.Password,
            async request =>
            {
                Require(observations.Count < ScopeProbes.Length, "Unexpected scope observation");
                var probe = ScopeProbes[observations.Count];
                Require(Text(request, "check") == probe.Key, "Unexpected or out-of-order scope observation");
                await using var connection = await database.Open(token);

                // Fixed names, typed identities and persisted descriptions are
                // read from independent SQL, never accepted from the driver.
                var warehouses = await PostgresDatabase.Row(connection, """
                    SELECT COALESCE(array_agg("Id" ORDER BY "Name" COLLATE "C"), ARRAY[]::integer[]),
                        COALESCE(array_agg("Name"::text ORDER BY "Name" COLLATE "C"), ARRAY[]::text[]),
                        COALESCE(array_agg("Description"::text ORDER BY "Name" COLLATE "C"), ARRAY[]::text[])
                    FROM dbo."Warehouse"
                    """, token);
                var ids = (int[])warehouses[0]!;
                var names = (string[])warehouses[1]!;
                var descriptions = (string[])warehouses[2]!;
                Require(ids.Length == probe.Warehouses && ids.Distinct().Count() == ids.Length &&
                    names.SequenceEqual(ScopeWarehouseNames.Take(probe.Warehouses)) &&
                    descriptions.SequenceEqual(Enumerable.Repeat(ScopeOriginal, probe.Warehouses)),
                    "Unexpected or changed persisted warehouse rows");
                originalIds ??= ids;
                Require(originalIds.Length == 2 && ids.SequenceEqual(originalIds.Take(probe.Warehouses)),
                    "Warehouse identity changed during scope journey");

                var user = await PostgresDatabase.Row(connection, """
                    SELECT "UserId", "IsActive" FROM dbo."Users" WHERE "Username"=@username
                    """, token, PostgresDatabase.P("username", ScopeUsername));
                var actorId = (int)user[0]!;
                originalActor ??= actorId;
                Require(actorId == originalActor && actorId != database.AdminId &&
                    Convert.ToInt32(user[1]) == (probe.Active ? 1 : 0), "Actor identity or active state mismatch");

                var permissionKeys = ScopePermissions.Where(x => x != probe.MissingPermission).Order(StringComparer.Ordinal).ToArray();
                var permissions = await PostgresDatabase.Row(connection, """
                    SELECT COALESCE(array_agg("PermissionKey"::text ORDER BY "PermissionKey" COLLATE "C")
                        FILTER (WHERE "Granted" IS TRUE), ARRAY[]::text[]), count(*)
                    FROM dbo."UserPermissions" WHERE "UserId"=@user
                    """, token, PostgresDatabase.P("user", actorId));
                Require(((string[])permissions[0]!).SequenceEqual(permissionKeys) &&
                    (long)permissions[1]! == permissionKeys.Length, "Native permission replacement differs from fixed vector");

                var grants = await PostgresDatabase.Row(connection, """
                    SELECT COALESCE(array_agg("WarehouseId" ORDER BY "WarehouseId")
                        FILTER (WHERE NOT "AllWarehouses"), ARRAY[]::integer[]),
                        count(*) FILTER (WHERE "AllWarehouses" AND "WarehouseId" IS NULL), count(*)
                    FROM dbo."UserWarehouseGrant" WHERE "UserId"=@user
                    """, token, PostgresDatabase.P("user", actorId));
                var specific = (int[])grants[0]!;
                var all = (long)grants[1]!;
                Require(specific.SequenceEqual(probe.Specific ? new[] { originalIds[0] } : Array.Empty<int>()) &&
                    all == (probe.All ? 1 : 0) &&
                    (long)grants[2]! == (probe.Specific ? 1 : 0) + (probe.All ? 1 : 0),
                    "Persisted grant vector differs from fixed transition");
                var adminGrants = await PostgresDatabase.Row(connection, """
                    SELECT count(*) FILTER (WHERE "AllWarehouses" AND "WarehouseId" IS NULL), count(*)
                    FROM dbo."UserWarehouseGrant" WHERE "UserId"=@user
                    """, token, PostgresDatabase.P("user", database.AdminId));
                var isAdmin = probe.Key == "admin-empty";
                Require((long)adminGrants[0]! == (isAdmin ? 0 : 1) &&
                    (long)adminGrants[1]! == (isAdmin ? 0 : 1), "Unexpected privileged actor scope");
                int currentActor = isAdmin ? database.AdminId : actorId;
                Require(request.GetProperty("actorId").GetInt32() == currentActor &&
                    Text(request, "actor") == (isAdmin ? "admin" : "ordinary") &&
                    Text(request, "username") == (isAdmin ? "admin" : ScopeUsername) &&
                    request.GetProperty("loginCalls").GetInt32() == 1, "Native actor/login identity mismatch");

                var expectedIds = ids.Take(probe.Visible).ToArray();
                var expectedNames = names.Take(probe.Visible).ToArray();
                if (probe.SaveKind is { } kind)
                {
                    var save = request.GetProperty("staleSave");
                    var edit = save.GetProperty("edit");
                    int target = kind == "deleted" ? originalIds[1] : originalIds[0];
                    string targetName = ScopeWarehouseNames[kind == "deleted" ? 1 : 0];
                    string unsaved = kind switch
                    {
                        "revoked" => "PG02 stale revoke must not persist",
                        "deleted" => "PG02 stale deletion must not persist",
                        _ => "PG02 stale inactive must not persist"
                    };
                    Require(Text(save, "kind") == kind && Text(save, "action") == "native-save-and-close-click" &&
                        edit.GetProperty("id").GetInt32() == target && Text(edit, "name") == targetName &&
                        Text(edit, "unsaved") == unsaved && Text(edit, "original") == ScopeOriginal &&
                        save.GetProperty("cookieBeforeInitial").GetBoolean(),
                        "Stale native dialog/edit identity differs");
                    var network = save.GetProperty("network");
                    if (kind != "inactive" || network.ValueKind != JsonValueKind.Null)
                    {
                        Require(save.GetProperty("requestCount").GetInt32() == 1 &&
                            Text(network, "route") == "/Services/MasterData/Warehouse/Update" &&
                            network.GetProperty("postedId").GetInt32() == target &&
                            Text(network, "postedDescription") == unsaved &&
                            Text(network, "accountHeader") == currentActor.ToString(System.Globalization.CultureInfo.InvariantCulture) &&
                            network.GetProperty("sameInitialRequestCookie").GetBoolean() &&
                            network.GetProperty("status").GetInt32() == (kind == "inactive" ? 401 : 400) &&
                            Text(network, "code") == (kind == "inactive" ? "NotLoggedIn" : "EntityNotFound") &&
                            Text(network, "sessionError") == (kind == "inactive" ? "AccountInactive" : null),
                            "Native stale Update does not match the exact expected denial");
                    }
                    else Require(save.GetProperty("requestCount").GetInt32() == 0,
                        "Predispatch lock must not be relabeled as a server Update");
                    if (kind == "inactive")
                    {
                        var modal = save.GetProperty("lock");
                        Require(modal.GetProperty("isolated").GetBoolean() &&
                            !string.IsNullOrWhiteSpace(Text(modal, "title")) && !string.IsNullOrWhiteSpace(Text(modal, "detail")) &&
                            !request.GetProperty("cookiePresent").GetBoolean() && !save.GetProperty("cookieAfterPresent").GetBoolean(),
                            "Account deactivation must end the original session with a visible native lock");
                    }
                    else Require(!string.IsNullOrWhiteSpace(Text(save, "visibleError")) &&
                        request.GetProperty("sameInitialCookie").GetBoolean() && save.GetProperty("cookieAfterPresent").GetBoolean(),
                        "Native missing-row denial must render its error and retain actor context");
                }
                else if (probe.Key == "actor-reactivated-old-cookie")
                {
                    var old = request.GetProperty("oldSession");
                    Require(old.GetProperty("status").GetInt32() == 200 && Text(old, "userId") == "" &&
                        !old.GetProperty("hasAuthCookie").GetBoolean() &&
                        !request.GetProperty("cookiePresent").GetBoolean() && !request.GetProperty("sameInitialCookie").GetBoolean() &&
                        old.GetProperty("lock").GetProperty("isolated").GetBoolean(), "Old login revived after account reactivation");
                }
                else
                {
                    Require(request.GetProperty("sameInitialCookie").GetBoolean() && request.GetProperty("cookiePresent").GetBoolean(),
                        "Original actor cookie is not present");
                    var nav = request.GetProperty("navigation");
                    Require(nav.GetProperty("warehouse").GetBoolean() == (probe.MissingPermission != "Warehouse:View") &&
                        nav.GetProperty("product").GetBoolean() && nav.GetProperty("unported").GetArrayLength() == 0,
                        "Actual sidebar admission differs");
                    var status = request.GetProperty("scopeStatus");
                    Require(status.GetProperty("status").GetInt32() == 200 && !status.GetProperty("accountInactive").GetBoolean() &&
                        Text(status, "userId") == currentActor.ToString(System.Globalization.CultureInfo.InvariantCulture) &&
                        MatchesRows(status.GetProperty("rows"), expectedIds, expectedNames), "Bound server scope differs from independent SQL");
                    var data = request.GetProperty("userData");
                    Require(data.GetProperty("userId").GetInt32() == currentActor &&
                        Text(data, "username") == (isAdmin ? "admin" : ScopeUsername) &&
                        !data.GetProperty("isAdmin").GetBoolean(),
                        "Restricted PostgreSQL UserData must carry explicit capabilities, not unconditional admin");
                    var visiblePermissions = data.GetProperty("permissions").EnumerateArray().Select(x => x.GetString()!).ToArray();
                    Require(isAdmin ? ScopePermissions.All(visiblePermissions.Contains) : visiblePermissions.SequenceEqual(permissionKeys),
                        "Bound UserData differs from the actor's persisted authorization");
                    if (probe.Key is "admin-empty" or "actor-empty")
                    {
                        Require(data.GetProperty("nativeRequests").EnumerateArray().Any(x =>
                            x.GetProperty("status").GetInt32() == 200 &&
                            x.TryGetProperty("data", out var actual) && actual.ValueKind == JsonValueKind.Object &&
                            Text(x, "path") == "/DynamicData/RemoteData.UserData" &&
                            Text(x, "accountHeader") == currentActor.ToString(System.Globalization.CultureInfo.InvariantCulture) &&
                            actual.GetProperty("userId").GetInt32() == currentActor &&
                            Text(actual, "username") == Text(data, "username") &&
                            !actual.GetProperty("isAdmin").GetBoolean() &&
                            actual.GetProperty("permissions").EnumerateArray().Select(v => v.GetString()).SequenceEqual(visiblePermissions)),
                            "Actual page bootstrap UserData must match the bound authorization projection");
                    }
                    if (probe.MissingPermission == "Warehouse:View")
                    {
                        Require(Text(request, "pagePath") == "/MasterData/Product", "View removal must be observed on real permitted page");
                    }
                    else
                    {
                        var grid = request.GetProperty("grid");
                        Require(Text(request, "pagePath") == "/MasterData/Warehouse" &&
                            Text(request, "method") == (probe.Key is "admin-empty" or "actor-empty" or "actor-revoked-grid" or
                                "actor-deleted-grid" or "actor-permissions-restored" ? "navigate" : "reload") &&
                            grid.GetProperty("status").GetInt32() == 200 && Text(grid, "route") == "/Services/MasterData/Warehouse/List" &&
                            MatchesRows(grid.GetProperty("rows"), expectedIds, expectedNames) &&
                            MatchesRows(grid.GetProperty("renderedRows"), expectedIds, expectedNames) &&
                            grid.GetProperty("renderedNames").EnumerateArray().Select(x => x.GetString()).Order(StringComparer.Ordinal)
                                .SequenceEqual(expectedNames.Order(StringComparer.Ordinal)) &&
                            grid.GetProperty("exportVisible").GetBoolean() == (probe.MissingPermission != "Warehouse:Export") &&
                            Text(grid, "accountHeader") == currentActor.ToString(System.Globalization.CultureInfo.InvariantCulture) &&
                            grid.GetProperty("sameInitialRequestCookie").GetBoolean(),
                            "Actual grid List, rendered rows, toolbar or cookie differ");
                    }
                }
                var observation = request.Clone();
                observations.Add(probe.Key, observation);
                sqlEvidence.WriteLine(JsonSerializer.Serialize(new
                {
                    browser = observation,
                    sql = new { actorId, isActive = probe.Active, adminId = database.AdminId,
                        warehouseIds = ids, warehouseNames = names, descriptions, specific, all,
                        adminAll = (long)adminGrants[0]!, permissionKeys, expectedIds, expectedNames }
                }, new JsonSerializerOptions(Receipt.Json) { WriteIndented = false }));
            }, token, label: "browser-warehouse-scope");

        var path = Path.Combine(browserReport, "warehouse-scope-browser.json");
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var root = document.RootElement;
        Require(Text(root, "status") == "passed" && Text(root, "chrome") == chrome &&
            Text(root, "playwright") == "1.65.1" && root.GetProperty("browserClosed").GetBoolean() &&
            observations.Count == ScopeProbes.Length, "Incomplete native scope or independent SQL evidence");
        var checks = root.GetProperty("checks").EnumerateArray().ToArray();
        Require(checks.Length == ScopeProbes.Length &&
            checks.Select(x => Text(x, "check")).SequenceEqual(ScopeProbes.Select(x => x.Key)) &&
            checks.All(x => Text(x, "status") == "passed" &&
                JsonElement.DeepEquals(x.GetProperty("observation"), observations[Text(x, "check")!])),
            "Native scope receipt and SQL observations differ");
        var pageErrors = root.GetProperty("pageErrors").GetArrayLength();
        var consoleErrors = root.GetProperty("consoleErrors").GetArrayLength();
        receipt.Facts["browserScope"] = new
        {
            browserReceipt = Path.GetRelativePath(report, path), sha256 = Receipt.Hash(path),
            sqlObservations = Path.GetRelativePath(report, sqlPath), sqlSha256 = Receipt.Hash(sqlPath),
            expectedCount = ScopeProbes.Length, actualCount = observations.Count,
            chrome, playwright = Text(root, "playwright"), pageErrors, consoleErrors,
            wholeSuiteHealthQualified = false
        };
        foreach (var (parent, keys) in new (string, string[])[]
        {
            ("scope-bootstrap", ["admin-empty", "actor-empty"]),
            ("scope-existing-cookie-revalidation", ["actor-specific", "actor-revoked-save", "actor-revoked-grid",
                "actor-restored", "actor-all", "actor-deleted-save", "actor-deleted-grid", "actor-inactive-save", "actor-reactivated-old-cookie"]),
            ("scope-navigation", ["admin-empty", "actor-empty", "actor-no-export", "actor-no-view", "actor-permissions-restored"])
        })
            receipt.Check("PG02-11", parent, keys.All(observations.ContainsKey),
                "Actual native browser action and independently verified persisted scope, actor/session and row state",
                new { observations = keys.Select(key => observations[key]).ToArray(), browserReceiptSha256 = Receipt.Hash(path),
                    sqlSha256 = Receipt.Hash(sqlPath), pageErrors, consoleErrors });
        receipt.Save();
    }

    private static string? Text(JsonElement value, string property) => value.GetProperty(property).GetString();
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }
    private static bool MatchesRows(JsonElement rows, int[] ids, string[] names) =>
        rows.ValueKind == JsonValueKind.Array && rows.GetArrayLength() == ids.Length &&
        rows.EnumerateArray().Select(x => (Id: x.GetProperty("id").GetInt32(), Name: Text(x, "name")))
            .OrderBy(x => x.Id).SequenceEqual(ids.Zip(names, (id, name) => (Id: id, Name: (string?)name)).OrderBy(x => x.Id));
}
