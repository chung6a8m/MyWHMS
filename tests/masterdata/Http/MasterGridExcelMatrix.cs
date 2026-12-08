using System.Globalization;
using System.IO.Compression;
using System.Xml.Linq;
using Microsoft.Data.SqlClient;

internal static class MasterGridExcelMatrix
{
    private const string Prefix = "06A workbook ";
    private const string ExcludedName = Prefix + "excluded";
    private const string FormulaText = "=1+1";

    internal static async Task Run(Session admin, Session viewer, int adminId, int viewerId, string database,
        Uri address, string password, CancellationToken token)
    {
        var grids = new List<Grid>();
        grids.Add(new("Settings/CompanySettings", 1, "Name", "Name", "Name", "Tên công ty"));
        grids.Add(new("Settings/NumberSequence", 0, "SequenceKey", "SequenceKey", "Sequence Key", "Khóa dãy số", Search: "Product"));
        await AddNamed("Settings/Tax", "Tên thuế", new { Name = Prefix + "Tax", PercentageText = "99.999999" },
            "PercentageText", "Percentage", "Percentage", "Thuế suất (%)");
        await AddNamed("MasterData/Warehouse", "Tên kho");
        int units = await AddNamed("MasterData/UnitMeasure", "Tên đơn vị tính");
        int alternate = await Create("MasterData/UnitMeasure", new { Name = Prefix + "alternate" });
        int productGroup = await AddNamed("MasterData/ProductGroup", "Tên nhóm sản phẩm");
        int product = await AddNamed("MasterData/Product", "Tên sản phẩm", new
        {
            Name = Prefix + "Product", Description = FormulaText, BaseUnitMeasureId = units, ProductGroupId = productGroup,
            UnitPriceText = "9999999999999.123456"
        }, "UnitPriceDisplay", "UnitPrice", "Unit Price", "Đơn giá");
        string conversionPath = "MasterData/ProductUnitConversion";
        int conversion = await Create(conversionPath, new { ProductId = product, UnitMeasureId = alternate, FactorText = "9999999999.123456789" });
        grids.Add(new(conversionPath, conversion, "FactorText", "Factor", "Factor", "Hệ số quy đổi"));

        foreach (bool purchasing in new[] { false, true })
        {
            string party = purchasing ? "Vendor" : "Customer";
            string partyLabel = purchasing ? "nhà cung cấp" : "khách hàng";
            int group = await AddNamed($"MasterData/{party}Group", $"Tên nhóm {partyLabel}");
            int category = await AddNamed($"MasterData/{party}Category", $"Tên phân loại {partyLabel}");
            Dictionary<string, object> PartyFields(string name) => new()
            {
                ["Name"] = name, [$"{party}GroupId"] = group, [$"{party}CategoryId"] = category,
                ["Street"] = "Fixture Street", ["City"] = "Fixture City", ["State"] = "Fixture State", ["ZipCode"] = "00123",
                ["PhoneNumber"] = "0123456789", ["EmailAddress"] = "party@example.test"
            };
            int main = await AddNamed($"MasterData/{party}", $"Tên {partyLabel}", PartyFields(Prefix + party));
            int excluded = await Create($"MasterData/{party}", PartyFields(ExcludedName));
            string parentField = party + "Id";
            string contactPath = $"MasterData/{party}Contact";
            Dictionary<string, object> ContactFields(string name, int parent) => new()
            {
                ["Name"] = name, [parentField] = parent, ["JobTitle"] = "Fixture Role",
                ["PhoneNumber"] = "0123456789", ["EmailAddress"] = "contact@example.test"
            };
            int contact = await Create(contactPath, ContactFields(Prefix + party + "Contact", main));
            await Create(contactPath, ContactFields(ExcludedName, excluded));
            grids.Add(new(contactPath, contact, "Name", "Name", "Name", "Tên người liên hệ",
                ParentField: parentField, ParentId: main, ParentName: Prefix + party));
        }

        await ReplacePermissions();
        using var anonymous = new Session(address, token);
        using var login = await anonymous.Get("/Account/Login");
        Check(login.IsSuccessStatusCode, "native login issues an anonymous antiforgery token");
        await using var sql = new SqlConnection(database);
        await sql.OpenAsync(token);
        var expected = new Dictionary<Grid, string>();
        foreach (var grid in grids)
        {
            string table = grid.Path[(grid.Path.IndexOf('/') + 1)..];
            string filter = grid.ParentField ?? (grid.Id == 0 ? "SequenceKey" : "Id");
            object key = filter == "SequenceKey" ? grid.Search! : grid.ParentId ?? grid.Id;
            using var command = new SqlCommand($"SELECT [{grid.SqlField}] FROM dbo.[{table}] WHERE [{filter}] = @filter;", sql);
            command.Parameters.AddWithValue("@filter", key);
            await using (var rows = await command.ExecuteReaderAsync(token))
            {
                Check(await rows.ReadAsync(token), $"{grid.Path} has its expected SQL row");
                expected[grid] = Convert.ToString(rows.GetValue(0), CultureInfo.InvariantCulture)!;
                Check(!await rows.ReadAsync(token), $"{grid.Path} SQL filter excludes other rows");
            }

            var filterData = new Dictionary<string, object> { [filter] = key };
            var request = new { EqualityFilter = filterData, ExportColumns = new[] { grid.Column } };
            string action = grid.Path + "/ListExcel";
            Check((await anonymous.Post(action, request)).ErrorCode == "NotLoggedIn", $"{grid.Path} blocks anonymous Excel requests");
            Check((await viewer.Post(action, request)).ErrorCode == "AccessDenied", $"{grid.Path} requires native read permission");
            foreach (string culture in new[] { "en-US", "vi-VN" })
            {
                admin.SetCulture(culture);
                using var response = await admin.PostResponse(action, request);
                Check(response.IsSuccessStatusCode && response.Content.Headers.ContentType?.MediaType ==
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet" &&
                    response.Content.Headers.ContentDisposition?.DispositionType == "attachment", $"{grid.Path} returns its {culture} workbook");
                using var stream = new MemoryStream(await response.Content.ReadAsByteArrayAsync(token));
                var book = Cells.Read(stream);
                Check(book.Rows == 2 && book.Matches(grid, culture, expected[grid]), $"{grid.Path} {culture} workbook matches SQL and localized columns");
            }
        }

        await ReplacePermissions("MasterData:Read", "Settings:Read", "Warehouse:View");
        Check((await viewer.Post("MasterData/Warehouse/ListExcel", new { })).ErrorCode == "AccessDenied",
            "warehouse View alone cannot download Excel");
        using (var productFile = await viewer.PostResponse("MasterData/Product/ListExcel", new { ExportColumns = new[] { "Name" } }))
            Check(productFile.IsSuccessStatusCode, "Master Data Read allows Excel without warehouse Export permission");
        using (var taxFile = await viewer.PostResponse("Settings/Tax/ListExcel", new { ExportColumns = new[] { "Name" } }))
            Check(taxFile.IsSuccessStatusCode, "Settings Read allows Excel without warehouse Export permission");
        await ReplacePermissions();
        Check((await viewer.Post("MasterData/Product/ListExcel", new { })).ErrorCode == "AccessDenied" &&
            (await viewer.Post("Settings/Tax/ListExcel", new { })).ErrorCode == "AccessDenied", "same session loses both Excel reads after permission revocation");

        const string browserScript = "MYWHMS_MASTER_XLSX_BROWSER_SCRIPT";
        if (Environment.GetEnvironmentVariable(browserScript) is not null)
        {
            await ExactDecimalBrowser.Run(address, password, token, browserScript, adminId, grids);
            string report = Path.Combine(Environment.GetEnvironmentVariable("MYWHMS_BROWSER_REPORT")!, "master-grid-excel");
            foreach (string culture in new[] { "en-US", "vi-VN" })
            foreach (var grid in grids)
            {
                using var stream = File.OpenRead(Path.Combine(report, $"{culture}-{grid.Path.Replace('/', '-')}.xlsx"));
                var book = Cells.Read(stream);
                Check(book.Matches(grid, culture, expected[grid]) &&
                    (grid.ParentId is null || book.Rows == 2 && !book.Contains(ExcludedName)),
                    $"{grid.Path} normal {culture} toolbar workbook matches persisted values and active filter");
                if (grid.Path == "MasterData/Product")
                    Check(book.Contains(FormulaText), $"{culture} Excel preserves formula-looking product text as literal data");
            }
        }

        async Task<int> AddNamed(string path, string caption, object? entity = null, string column = "Name", string sqlField = "Name",
            string? english = null, string? vietnamese = null)
        {
            string name = Prefix + path[(path.IndexOf('/') + 1)..];
            int id = await Create(path, entity ?? new { Name = name });
            grids.Add(new(path, id, column, sqlField, english ?? "Name", vietnamese ?? caption, Search: name));
            return id;
        }

        async Task<int> Create(string path, object entity)
        {
            var reply = await admin.Post(path + "/Create", new { Entity = entity });
            Check(reply.Success, $"{path} creates its fixture (HTTP {(int)reply.Status}, {reply.SafeErrorCode})");
            return reply.Value.GetProperty("EntityId").GetInt32();
        }

        async Task ReplacePermissions(params string[] permissions)
        {
            var reply = await admin.Post("Administration/UserPermission/Update", new
            {
                UserId = viewerId, Permissions = permissions.Select(key => new { PermissionKey = key, Granted = true }).ToArray()
            });
            Check(reply.Success, "replace fixture viewer permissions");
        }
    }

    private static void Check(bool passed, string detail)
    {
        if (!passed)
            throw new FixtureFailure("FAIL 06A-MASTER-XLSX-01 " + detail);
        Console.WriteLine("PASS 06A-MASTER-XLSX-01 " + detail);
    }

    private sealed record Grid(string Path, int Id, string Column, string SqlField, string English, string Vietnamese,
        string? Search = null, string? ParentField = null, int? ParentId = null, string? ParentName = null);

    private sealed record Cell(string Column, string Value, bool Text);

    private sealed class Cells(Cell[][] cells)
    {
        internal int Rows => cells.Length;

        internal bool Contains(string value) => cells.Skip(1).Any(row => row.Any(cell => cell.Text && cell.Value == value));

        internal bool Matches(Grid grid, string culture, string expected)
        {
            string caption = culture == "vi-VN" ? grid.Vietnamese : grid.English;
            var column = cells[0].SingleOrDefault(cell => cell.Value == caption)?.Column;
            return column is not null && cells.Skip(1).Any(row => row.Any(cell => cell.Column == column && cell.Value == expected && cell.Text));
        }

        internal static Cells Read(Stream stream)
        {
            using var archive = new ZipArchive(stream);
            XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            using var sharedStream = archive.GetEntry("xl/sharedStrings.xml")?.Open();
            var shared = sharedStream is null ? [] : XDocument.Load(sharedStream).Descendants(ns + "si").Select(element => element.Value).ToArray();
            using var sheetStream = archive.GetEntry("xl/worksheets/sheet1.xml")!.Open();
            var sheet = XDocument.Load(sheetStream);
            Check(!sheet.Descendants(ns + "f").Any() && !archive.Entries.Any(entry => entry.FullName.StartsWith("xl/externalLinks/", StringComparison.Ordinal)),
                "workbook contains data cells without formulas or external links");
            return new(sheet.Descendants(ns + "row").Select(row => row.Elements(ns + "c").Select(cell =>
            {
                var column = string.Concat(cell.Attribute("r")!.Value.TakeWhile(char.IsAsciiLetterUpper));
                var value = cell.Element(ns + "v")?.Value ?? "";
                return (string?)cell.Attribute("t") switch
                {
                    "s" => new Cell(column, shared[int.Parse(value, CultureInfo.InvariantCulture)], true),
                    "inlineStr" => new Cell(column, cell.Element(ns + "is")?.Value ?? "", true),
                    _ => new Cell(column, value, false)
                };
            }).ToArray()).ToArray());
        }
    }
}
