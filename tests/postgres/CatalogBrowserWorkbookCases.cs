using System.Globalization;
using System.Text.Json;
using static PostgresFixture.CatalogWorkbookOracle;

namespace PostgresFixture;

internal static partial class CatalogBrowserCases
{
    private static async Task RunWorkbooks(PostgresDatabase database, Receipt receipt, ApplicationArtifact artifact,
        string report, string script, string playwright, Uri address, string chrome, CancellationToken token)
    {
        var home = Path.Combine(report, "browser-workbook");
        Directory.CreateDirectory(home);
        var (actors, grids, specific) = await PrepareWorkbooks(database, address, home, token);
        await RunBrowser(receipt, artifact, report, home, script, playwright, address, database.Password,
            _ => throw new InvalidOperationException("Workbook driver cannot supply expected SQL values."),
            token, "browser-master-grid-excel", actors);

        var directory = Path.Combine(home, "master-grid-excel");
        var path = Path.Combine(directory, "browser.json");
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;
        Require(Text(root, "status") == "passed" && Text(root, "chrome") == chrome && Text(root, "node") == "v24.23.0" &&
            Text(root, "playwright") == "1.65.1" && root.GetProperty("browserClosed").GetBoolean(),
            "Native workbook runtime or completion mismatch");
        var checks = root.GetProperty("checks").EnumerateArray().Select(x => x.GetString()).ToArray();
        var observed = root.GetProperty("observations").EnumerateArray().ToArray();
        Require(checks.Length == 46 && observed.Length == 46 && checks.Distinct().Count() == 46, "Incomplete workbook observations");
        var indexPath = Path.Combine(home, "workbooks.jsonl");
        using var index = new StreamWriter(new FileStream(indexPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
        var files = new HashSet<string>(StringComparer.Ordinal);
        var exact = new List<string>();
        var spelling = new List<string>();
        var scope = new List<string>();
        var shared = new List<string>();
        int pos = 0;
        foreach (var actor in actors)
        foreach (var culture in BookCultures)
        foreach (var action in actor.Grids)
        {
            var observation = observed[pos];
            string title = (actor.Role == "admin" ? "" : actor.Role + " ") + culture + " " + action.Path;
            string account = actor.Id.ToString(CultureInfo.InvariantCulture);
            var grid = grids[action.Path];
            bool warehouse = action.Path == "MasterData/Warehouse";
            bool hidden = warehouse && actor.Role == "no-view";
            string page = hidden ? "MasterData/Product" : action.Path;
            Require(checks[pos++] == title && Text(observation, "role") == actor.Role &&
                observation.GetProperty("account").GetInt32() == actor.Id && Text(observation, "accountHeader") == account &&
                observation.GetProperty("sameLogin").GetBoolean() && Text(observation, "culture") == culture &&
                Text(observation, "path") == action.Path && Text(observation, "pagePath") == "/" + page &&
                Text(observation, "listRoute") == "/Services/" + page + "/List" && observation.GetProperty("listStatus").GetInt32() == 200,
                "Native account, culture, route or List mismatch " + title);
            int[] expectedIds = warehouse ? actor.Role switch
            {
                "empty" => [], "specific" => [specific], "admin" => grid.Rows.Keys.Where(x => x != specific).ToArray(),
                "no-view" => grids[page].InitialIds, _ => grid.InitialIds
            } : grid.Rows.Keys.ToArray();
            int[] initialIds = warehouse && actor.Role != "admin" ? expectedIds : grid.InitialIds;
            bool IdsEqual(string field, int[] ids) => observation.GetProperty(field).EnumerateArray()
                .Select(x => x.GetInt32()).Order().SequenceEqual(ids.Order());
            Require(IdsEqual("initialIds", initialIds) && IdsEqual("ids", expectedIds), "Incorrect initial or filtered grid IDs " + title);
            if (warehouse)
            {
                Require(observation.GetProperty("warehouseLinks").GetInt32() == (hidden ? 0 : 1), "Warehouse sidebar mismatch " + title);
                if (!hidden)
                {
                    var actual = observation.GetProperty("warehouseRows").EnumerateArray()
                        .Select(r => (int.Parse(r[0].GetString()!, CultureInfo.InvariantCulture), r[1].GetString())).OrderBy(x => x.Item1);
                    Require(actual.SequenceEqual(expectedIds.Order().Select(id => (id, (string?)grid.Rows[id][0]))),
                        "Visible Warehouse rows differ from SQL " + title);
                }
                if (actor.Role != "admin") scope.Add(title);
            }
            if (warehouse && actor.Role is "no-export" or "no-view")
            {
                var denial = observation.GetProperty("denial");
                Require(!observation.TryGetProperty("file", out _) &&
                    Text(observation, "absent") == (hidden ? "Warehouse navigation" : "Export button") &&
                    Text(denial, "route") == "/Services/MasterData/Warehouse/ListExcel" &&
                    denial.GetProperty("status").GetInt32() == 400 && Text(denial, "code") == "AccessDenied",
                    "Missing UI and exact bound Warehouse denial required " + title);
                Write(new { title, observation });
                continue;
            }

            string file = (actor.Role == "admin" ? "" : actor.Role + "-") + culture + "-" + action.Path.Replace('/', '-') + ".xlsx";
            var equality = observation.GetProperty("equality").EnumerateObject().ToArray();
            Require(Text(observation, "method") == "POST" && Text(observation, "route") == "/Services/" + action.Path + "/ListExcel" &&
                Text(observation, "exportAccount") == account && observation.GetProperty("skip").GetInt32() == 0 &&
                observation.GetProperty("take").GetInt32() == 0 && Text(observation, "search") == action.Search &&
                (action.ParentField == null ? equality.Length == 0 : equality.Length == 1 &&
                    equality[0].Name == action.ParentField && equality[0].Value.ToString() == action.ParentId!.Value.ToString(CultureInfo.InvariantCulture)) &&
                observation.GetProperty("columns").EnumerateArray().Select(x => x.GetString()).SequenceEqual(grid.Columns) &&
                Text(observation, "file") == file && files.Add(file), "Actual toolbar request/filter/columns mismatch " + title);
            string download = Path.Combine(directory, file);
            ArtifactPreflight.PlainFile(download);
            var bytes = File.ReadAllBytes(download);
            Require(bytes.Length > 0 && bytes.Length == observation.GetProperty("byteCount").GetInt32() &&
                Receipt.Hash(download) == Text(observation, "sha256"), "Downloaded file identity mismatch " + title);
            var sheet = Read(bytes).SingleSheet;
            VerifySheet(title, sheet, grid, culture, expectedIds);
            Write(new { title, observation, expectedIds, sheet });
            if (actor.Role == "no-export") shared.Add(title);
            if (actor.Role != "admin") continue;
            if (action.Column is "UnitPriceDisplay" or "PercentageText" or "FactorText") exact.Add(title);
            if (action.Path is "MasterData/Product" or "MasterData/Warehouse" || action.Search == "PG02 Lookup") spelling.Add(title);
        }
        var disk = Directory.EnumerateFiles(home, "*.xlsx", SearchOption.AllDirectories).ToArray();
        Require(pos == observed.Length && files.Count == 42 && disk.Length == files.Count &&
            disk.All(x => Path.GetDirectoryName(x) == directory && files.Contains(Path.GetFileName(x))), "Extra or missing workbook files");
        var facts = new
        {
            browserReceipt = Path.GetRelativePath(report, path), sha256 = Receipt.Hash(path), chrome,
            sqlPath = "browser-workbook/sql.json", sqlSha256 = Receipt.Hash(Path.Combine(home, "sql.json")),
            setupPath = "browser-workbook/setup.json", setupSha256 = Receipt.Hash(Path.Combine(home, "setup.json")),
            indexPath = Path.GetRelativePath(report, indexPath), indexSha256 = Receipt.Hash(indexPath),
            checks = pos, downloads = files.Count, exact, spelling, scope, shared
        };
        receipt.Facts["browserWorkbook"] = facts;
        receipt.Check("PG02-11", "workbook-independent-rows", grids.Count == 16 && files.Count == 42 && shared.Count == 4,
            "Both cultures, every fixed column, typed row, search, parent filter and original download digest", facts);
        receipt.Check("PG02-11", "workbook-exact-decimals", exact.Count == 6,
            "Product, Factor and Tax in both cultures match exact typed SQL as invariant text", facts);
        receipt.Check("PG02-11", "workbook-warehouse-scope", scope.Count == 10 && shared.Count == 4,
            "Empty, specific, all, missing Export and missing View, plus shared Product and Tax controls", facts);
        receipt.Check("PG02-11", "workbook-name-spelling", spelling.Count == 16,
            "Both cultures retain exact localized headers, six accent pairs and literal formula-looking text", facts);

        void Write(object value) => index.WriteLine(JsonSerializer.Serialize(value, new JsonSerializerOptions(Receipt.Json) { WriteIndented = false }));
    }

    private static void VerifySheet(string title, Sheet sheet, ExcelGrid grid, string culture, int[] ids)
    {
        string[] headers = culture == "vi-VN" ? grid.Vietnamese : grid.English;
        Require(sheet.Rows.SequenceEqual(Enumerable.Range(1, ids.Length + 1)) && sheet.Cells.All(c => c.Column <= headers.Length),
            "Incorrect worksheet bounds " + title);
        void Match(int row, int column, object? value)
        {
            var cell = sheet.At(row, column);
            bool equal = value switch
            {
                null => cell == null || cell.Kind == CellKind.Blank || cell is { Kind: CellKind.Text, Text.Length: 0 },
                bool b => cell is { Kind: CellKind.Boolean } && cell.Text == (b ? "1" : "0"),
                int n => cell is { Kind: CellKind.Number } && cell.Decimal == n,
                string s => cell is { Kind: CellKind.Text } && cell.Text == s,
                _ => false
            };
            Require(equal, $"{title} R{row}C{column} expected {value} ({value?.GetType().Name}), got {cell?.Kind} {cell?.Text}");
        }
        for (int i = 0; i < headers.Length; i++) Match(1, i + 1, headers[i]);
        var remaining = ids.ToHashSet();
        for (int row = 2; row <= ids.Length + 1; row++)
        {
            decimal id = sheet.At(row, 1)?.Decimal ?? throw new InvalidDataException("Missing worksheet ID " + title);
            Require(id == decimal.Truncate(id) && remaining.Remove(checked((int)id)), "Unexpected or duplicate worksheet ID " + title);
            object?[] values = grid.Rows[(int)id];
            for (int i = 0; i < values.Length; i++) Match(row, i + 2, values[i]);
        }
        Require(remaining.Count == 0, "Missing SQL identities " + title);
    }

    private static void CheckBrowserHealth(Receipt receipt, string report)
    {
        // Count every event after all four browsers close. Attribution is a separate decision.
        var paths = new[] { "browser-decimal/exact-decimal-browser.json", "browser-lookup/accent-lookup-browser.json",
            "browser-scope/warehouse-scope-browser.json", "browser-workbook/master-grid-excel/browser.json" };
        var drivers = paths.Select(path =>
        {
            var file = Path.Combine(report, path);
            using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
            var root = doc.RootElement;
            Require(root.GetProperty("browserClosed").GetBoolean() && Text(root, "status") == "passed", "Unfinished browser driver " + path);
            JsonElement[] Events(string property) => root.GetProperty(property).EnumerateArray().Select(e => e.Clone()).ToArray();
            return new { path, sha256 = Receipt.Hash(file), pageErrors = Events("pageErrors"),
                consoleErrors = Events("consoleErrors"), consoleWarnings = Events("consoleWarnings") };
        }).ToArray();
        int pageErrors = drivers.Sum(x => x.pageErrors.Length);
        int consoleErrors = drivers.Sum(x => x.consoleErrors.Length);
        var result = CatalogConsoleContract.Assess(receipt, report, consoleErrors,
            drivers.Single(x => x.path == "browser-scope/warehouse-scope-browser.json").sha256);
        var health = new { drivers, pageErrors, consoleErrors, accounting = result.Evidence };
        receipt.Facts["browserHealth"] = health;
        receipt.Check("PG02-11", "zero-page-errors", pageErrors == 0, "Zero page errors across all native journeys", health);
        receipt.Check("PG02-11", "console-error-accounting", result.Passed,
            "PG02-11-B requires zero JavaScript errors and exact network attribution for every console error", health);
    }
}
